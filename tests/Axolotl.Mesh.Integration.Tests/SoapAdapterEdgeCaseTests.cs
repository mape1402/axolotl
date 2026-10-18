using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Axolotl.Mesh;
using Axolotl.Mesh.Soap;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Axolotl.Mesh.Integration.Tests;

/// <summary>
/// Verifies SOAP adapter validation, XML generation, and transport failure behavior.
/// </summary>
[TestClass]
public sealed class SoapAdapterEdgeCaseTests
{
    /// <summary>
    /// Verifies SOAP configuration validation across protocol, endpoint, envelope, headers, namespaces, and authentication.
    /// </summary>
    [TestMethod]
    public async Task SoapAdapterValidatesEveryConfigurationCategory()
    {
        var adapter = CreateAdapter((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.AreEqual(SoapAdapterConfiguration.AdapterKind, adapter.Kind);
        Assert.IsTrue((await adapter.ValidateAsync(Compile(CreateConfiguration()), CancellationToken.None)).Succeeded);
        Assert.ThrowsException<ArgumentNullException>(() => adapter.ValidateAsync(null!, CancellationToken.None));
        Assert.ThrowsException<ArgumentNullException>(() => new SoapOperationAdapter(null!, new DefaultOperationTemplateRenderer()));
        Assert.ThrowsException<ArgumentNullException>(() => new SoapOperationAdapter(new HttpClient(), null!));

        Assert.IsFalse((await adapter.ValidateAsync(Compile(CreateConfiguration()) with { Kind = "other" }, CancellationToken.None)).Succeeded);
        Assert.IsFalse((await adapter.ValidateAsync(CreateCompiled("other", new JsonObject()), CancellationToken.None)).Succeeded);
        Assert.IsFalse((await adapter.ValidateAsync(CreateCompiled("soap", new JsonObject { ["version"] = 7 }), CancellationToken.None)).Succeeded);

        var invalid = CreateConfiguration() with
        {
            Version = "unknown",
            Endpoint = string.Empty,
            EnvelopeTemplate = null,
            ExpectedStatusCodes = [99, 600],
            RequestBodySizeLimitBytes = 0,
            ResponseBodySizeLimitBytes = -1,
            Headers = new Dictionary<string, string> { [""] = null! },
            Namespaces = new Dictionary<string, string>
            {
                [""] = string.Empty,
                ["soapenv"] = "urn:reserved"
            }
        };
        var invalidResult = await adapter.ValidateAsync(Compile(invalid), CancellationToken.None);
        Assert.IsFalse(invalidResult.Succeeded);
        Assert.IsTrue(invalidResult.Errors.Length >= 11);
        Assert.IsFalse((await adapter.ValidateAsync(Compile(CreateConfiguration() with
        {
            Auth = new SoapAuthConfiguration { Mode = (SoapAuthMode)999 }
        }), CancellationToken.None)).Succeeded);
        Assert.IsFalse((await adapter.ValidateAsync(Compile(CreateConfiguration() with { Endpoint = "not-a-uri" }), CancellationToken.None)).Succeeded);
        Assert.IsTrue((await adapter.ValidateAsync(Compile(CreateConfiguration() with { Endpoint = "${input.endpoint}" }), CancellationToken.None)).Succeeded);
        Assert.IsFalse((await adapter.ValidateAsync(Compile(CreateConfiguration() with { EnvelopeTemplate = new JsonArray() }), CancellationToken.None)).Succeeded);
        Assert.IsFalse((await adapter.ValidateAsync(Compile(CreateConfiguration() with { EnvelopeTemplate = new JsonObject() }), CancellationToken.None)).Succeeded);

        foreach (var auth in new SoapAuthConfiguration?[]
        {
            null,
            new SoapAuthConfiguration { Mode = SoapAuthMode.None },
            new SoapAuthConfiguration { Mode = SoapAuthMode.Bearer },
            new SoapAuthConfiguration { Mode = SoapAuthMode.Basic },
            new SoapAuthConfiguration { Mode = SoapAuthMode.ApiKeyHeader }
        })
        {
            var result = await adapter.ValidateAsync(Compile(CreateConfiguration() with { Auth = auth }), CancellationToken.None);
            if (auth is null || auth.Mode == SoapAuthMode.None)
            {
                Assert.IsTrue(result.Succeeded);
            }
            else
            {
                Assert.IsFalse(result.Succeeded);
            }
        }
    }

    /// <summary>
    /// Verifies SOAP envelope generation covers XML node forms, protocol headers, and authentication modes.
    /// </summary>
    [TestMethod]
    public async Task SoapAdapterBuildsEnvelopeAndAppliesProtocolAndAuthenticationRules()
    {
        CapturedSoapRequest? captured = null;
        var configuration = CreateConfiguration() with
        {
            Action = "\"urn:quoted\"",
            Headers = new Dictionary<string, string>
            {
                ["Content-Type"] = "application/custom+xml",
                ["X-Custom"] = "value",
                ["Content-Language"] = "en-US"
            },
            Auth = new SoapAuthConfiguration
            {
                Mode = SoapAuthMode.Basic,
                Username = SecretReference.Parse("${secret.vault.username}"),
                Password = SecretReference.Parse("${secret.vault.password}")
            },
            EnvelopeTemplate = new JsonObject
            {
                ["header"] = new JsonObject
                {
                    ["sample:Trace"] = "${context.correlationId}"
                },
                ["body"] = new JsonObject
                {
                    ["sample:Items"] = new JsonArray(
                        new JsonObject { ["sample:Item"] = "text" },
                        new JsonObject { ["sample:Item"] = true },
                        new JsonObject { ["sample:Item"] = 7 },
                        new JsonObject { ["sample:Item"] = 2147483648L },
                        new JsonObject { ["sample:Item"] = 1.5m },
                        new JsonObject { ["sample:Item"] = 2.5d },
                        new JsonObject { ["sample:Item"] = DateTime.UnixEpoch },
                        new JsonObject { ["sample:Empty"] = null })
                }
            }
        };

        var execution = await ExecuteAsync(configuration, async (request, cancellationToken) =>
        {
            captured = await CapturedSoapRequest.CreateAsync(request, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<response />", Encoding.UTF8, "text/xml")
            };
        }, new Dictionary<string, string>
        {
            ["${secret.vault.username}"] = "user",
            ["${secret.vault.password}"] = "password"
        });

        Assert.IsTrue(execution.Succeeded);
        Assert.IsNotNull(captured);
        Assert.AreEqual("Basic dXNlcjpwYXNzd29yZA==", captured.Headers["Authorization"]);
        Assert.AreEqual("\"urn:quoted\"", captured.Headers["SOAPAction"]);
        Assert.IsTrue(captured.ContentHeaders["Content-Type"].Contains("application/custom+xml", StringComparison.Ordinal));
        Assert.AreEqual("value", captured.Headers["X-Custom"]);
        Assert.AreEqual("en-US", captured.ContentHeaders["Content-Language"]);
        Assert.IsTrue(captured.Body.Contains("<soapenv:Header>", StringComparison.Ordinal));
        Assert.IsTrue(captured.Body.Contains(">true<", StringComparison.Ordinal));
        Assert.IsTrue(captured.Body.Contains(">2147483648<", StringComparison.Ordinal));
        Assert.IsTrue(captured.Body.Contains("1970-01-01", StringComparison.Ordinal));

        var bearer = await ExecuteAsync(CreateConfiguration() with
        {
            Auth = new SoapAuthConfiguration
            {
                Mode = SoapAuthMode.Bearer,
                Token = SecretReference.Parse("${secret.vault.token}")
            }
        }, (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)), new Dictionary<string, string>
        {
            ["${secret.vault.token}"] = "token"
        });
        Assert.IsTrue(bearer.Succeeded);

        var apiKey = await ExecuteAsync(CreateConfiguration() with
        {
            Auth = new SoapAuthConfiguration
            {
                Mode = SoapAuthMode.ApiKeyHeader,
                Token = SecretReference.Parse("${secret.vault.token}"),
                HeaderName = "X-Key"
            }
        }, (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)), new Dictionary<string, string>
        {
            ["${secret.vault.token}"] = "token"
        });
        Assert.IsTrue(apiKey.Succeeded);

        var unresolvedSecret = await ExecuteAsync(CreateConfiguration() with
        {
            Auth = new SoapAuthConfiguration
            {
                Mode = SoapAuthMode.Bearer,
                Token = SecretReference.Parse("${secret.vault.missing}")
            }
        }, (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.AreEqual(OperationErrorCode.MappingFailed, unresolvedSecret.Error?.Code);

        var soap12 = await ExecuteAsync(CreateConfiguration() with
        {
            Version = SoapProtocolVersions.Soap12,
            Action = null
        }, (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.IsTrue(soap12.Succeeded);
    }

    /// <summary>
    /// Verifies SOAP failures are normalized for templates, XML templates, limits, URI, transport, and malformed responses.
    /// </summary>
    [TestMethod]
    public async Task SoapAdapterNormalizesConstructionAndTransportFailures()
    {
        var configurationFailure = await ExecuteCompiledAsync(CreateCompiled("other", new JsonObject()), (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.AreEqual(OperationErrorCode.AdapterConfigurationInvalid, configurationFailure.Error?.Code);

        var templateFailure = await ExecuteAsync(CreateConfiguration() with { Endpoint = "${secret.vault.endpoint}" }, (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.AreEqual(OperationErrorCode.MappingFailed, templateFailure.Error?.Code);

        var endpointFailure = await ExecuteAsync(CreateConfiguration() with { Endpoint = "${input.endpoint}" }, (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)), payload: new JsonObject { ["endpoint"] = "not-a-uri" });
        Assert.AreEqual(OperationErrorCode.AdapterConfigurationInvalid, endpointFailure.Error?.Code);

        var envelopeFailure = await ExecuteAsync(CreateConfiguration() with
        {
            EnvelopeTemplate = new JsonObject { ["body"] = "not-an-object" }
        }, (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.AreEqual(OperationErrorCode.AdapterConfigurationInvalid, envelopeFailure.Error?.Code);

        var missingNamespace = await ExecuteAsync(CreateConfiguration() with
        {
            EnvelopeTemplate = new JsonObject { ["body"] = new JsonObject { ["missing:Name"] = "value" } }
        }, (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.AreEqual(OperationErrorCode.AdapterConfigurationInvalid, missingNamespace.Error?.Code);

        var invalidElement = await ExecuteAsync(CreateConfiguration() with
        {
            EnvelopeTemplate = new JsonObject { ["body"] = new JsonObject { [":name"] = "value" } }
        }, (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.AreEqual(OperationErrorCode.AdapterConfigurationInvalid, invalidElement.Error?.Code);

        var requestLimit = await ExecuteAsync(CreateConfiguration() with { RequestBodySizeLimitBytes = 1 }, (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.AreEqual(OperationErrorCode.AdapterExecutionFailed, requestLimit.Error?.Code);
        var responseLimit = await ExecuteAsync(CreateConfiguration() with { ResponseBodySizeLimitBytes = 1 }, (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("too large", Encoding.UTF8, "text/xml")
        }));
        Assert.AreEqual(OperationErrorCode.ResponseParsingFailed, responseLimit.Error?.Code);

        var formatFailure = await ExecuteAsync(CreateConfiguration() with
        {
            Headers = new Dictionary<string, string> { ["Content-Type"] = "bad content type;" }
        }, (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.AreEqual(OperationErrorCode.AdapterConfigurationInvalid, formatFailure.Error?.Code);

        var transportFailure = await ExecuteAsync(CreateConfiguration(), (_, _) => throw new HttpRequestException("offline"));
        Assert.AreEqual(OperationErrorCode.AdapterExecutionFailed, transportFailure.Error?.Code);
        Assert.IsTrue(transportFailure.Error?.Retryable ?? false);

        var invalidSoapXml = await ExecuteAsync(CreateConfiguration(), (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("<not-valid", Encoding.UTF8, "text/xml")
        }));
        Assert.AreEqual(OperationErrorCode.UnexpectedStatusCode, invalidSoapXml.Error?.Code);
    }

    /// <summary>
    /// Verifies SOAP fault parsing, default expected statuses, empty payloads, and unexpected status metadata.
    /// </summary>
    [TestMethod]
    public async Task SoapAdapterNormalizesFaultAndResponseVariations()
    {
        var soap11Fault = await ExecuteAsync(CreateConfiguration(), (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("""
                <Envelope><Body><Fault><faultcode>Server</faultcode><faultstring>Failure</faultstring></Fault></Body></Envelope>
                """, Encoding.UTF8, "text/xml")
        }));
        Assert.AreEqual(OperationErrorCode.AdapterExecutionFailed, soap11Fault.Error?.Code);
        Assert.AreEqual("Server", soap11Fault.Error?.Metadata["soap.fault.code"]);
        Assert.AreEqual("Failure", soap11Fault.Error?.Metadata["soap.fault.reason"]);
        Assert.IsTrue(soap11Fault.Error?.Retryable ?? false);

        var soap12Fault = await ExecuteAsync(CreateConfiguration(), (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("""
                <Envelope><Body><Fault><Code><Value>Client</Value></Code><Reason><Text>Bad request</Text></Reason></Fault></Body></Envelope>
                """, Encoding.UTF8, "text/xml")
        }));
        Assert.AreEqual("Client", soap12Fault.Error?.Metadata["soap.fault.code"]);
        Assert.AreEqual("Bad request", soap12Fault.Error?.Metadata["soap.fault.reason"]);
        Assert.IsFalse(soap12Fault.Error?.Retryable ?? true);

        var defaultStatus = await ExecuteAsync(CreateConfiguration() with { ExpectedStatusCodes = [] }, (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Accepted)));
        Assert.IsTrue(defaultStatus.Succeeded);
        Assert.IsNull(defaultStatus.Payload);

        var emptyResponse = await ExecuteAsync(CreateConfiguration(), (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("  ", Encoding.UTF8, "text/xml")
        }));
        Assert.IsTrue(emptyResponse.Succeeded);
        Assert.IsNull(emptyResponse.Payload);

        var unexpected = await ExecuteAsync(CreateConfiguration(), (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)));
        Assert.AreEqual(OperationErrorCode.UnexpectedStatusCode, unexpected.Error?.Code);
        Assert.IsFalse(unexpected.Error?.Retryable ?? true);
        Assert.IsFalse(unexpected.Error?.Metadata.ContainsKey("soap.response.body") ?? true);
    }

    /// <summary>
    /// Verifies SOAP XML boundary forms, SOAP 1.2 action formatting, and incomplete faults.
    /// </summary>
    [TestMethod]
    public async Task SoapAdapterHandlesXmlBoundaryFormsAndIncompleteFaults()
    {
        var missingBody = await ExecuteAsync(CreateConfiguration() with
        {
            EnvelopeTemplate = new JsonObject()
        }, (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.AreEqual(OperationErrorCode.AdapterConfigurationInvalid, missingBody.Error?.Code);

        var nullBody = await ExecuteAsync(CreateConfiguration() with
        {
            EnvelopeTemplate = new JsonObject { ["body"] = null }
        }, (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.AreEqual(OperationErrorCode.AdapterConfigurationInvalid, nullBody.Error?.Code);

        var arrayBody = await ExecuteAsync(CreateConfiguration() with
        {
            EnvelopeTemplate = new JsonObject { ["body"] = new JsonArray("value") }
        }, (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.AreEqual(OperationErrorCode.AdapterConfigurationInvalid, arrayBody.Error?.Code);

        var emptyName = await ExecuteAsync(CreateConfiguration() with
        {
            EnvelopeTemplate = new JsonObject { ["body"] = new JsonObject { [""] = "value" } }
        }, (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.AreEqual(OperationErrorCode.AdapterConfigurationInvalid, emptyName.Error?.Code);

        var emptyLocalName = await ExecuteAsync(CreateConfiguration() with
        {
            EnvelopeTemplate = new JsonObject { ["body"] = new JsonObject { ["sample:"] = "value" } }
        }, (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.AreEqual(OperationErrorCode.AdapterConfigurationInvalid, emptyLocalName.Error?.Code);

        var malformedXmlName = await ExecuteAsync(CreateConfiguration() with
        {
            EnvelopeTemplate = new JsonObject { ["body"] = new JsonObject { ["invalid name"] = "value" } }
        }, (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.AreEqual(OperationErrorCode.AdapterConfigurationInvalid, malformedXmlName.Error?.Code);

        CapturedSoapRequest? captured = null;
        var soap12 = await ExecuteAsync(CreateConfiguration() with
        {
            Version = SoapProtocolVersions.Soap12,
            Action = "urn:soap12",
            EnvelopeTemplate = new JsonObject
            {
                ["body"] = new JsonObject
                {
                    ["Plain"] = "text",
                    ["False"] = false,
                    ["Small"] = 7,
                    ["Decimal"] = 1.5m,
                    ["Double"] = JsonNode.Parse("1e300")
                }
            }
        }, async (request, cancellationToken) =>
        {
            captured = await CapturedSoapRequest.CreateAsync(request, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        Assert.IsTrue(soap12.Succeeded);
        Assert.IsTrue(captured?.ContentHeaders["Content-Type"].Contains("action=\"urn:soap12\"", StringComparison.Ordinal) ?? false);
        Assert.IsFalse(captured?.Headers.ContainsKey("SOAPAction") ?? true);
        Assert.IsTrue(captured?.Body.Contains(">false<", StringComparison.Ordinal) ?? false);

        var incompleteFault = await ExecuteAsync(CreateConfiguration(), (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("<Envelope><Body><Fault /></Body></Envelope>", Encoding.UTF8, "text/xml")
        }));
        Assert.AreEqual(OperationErrorCode.AdapterExecutionFailed, incompleteFault.Error?.Code);
        Assert.IsFalse(incompleteFault.Error?.Metadata.ContainsKey("soap.fault.code") ?? true);
        Assert.AreEqual("SOAP fault returned by adapter.", incompleteFault.Error?.Metadata["soap.fault.reason"]);

        var responseWithHeader = await ExecuteAsync(CreateConfiguration(), (_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<response />", Encoding.UTF8, "text/xml")
            };
            response.Headers.Add("X-Server", "test-server");
            return Task.FromResult(response);
        });
        Assert.IsTrue(responseWithHeader.Succeeded);
        Assert.AreEqual("test-server", responseWithHeader.Diagnostics
            .Single(diagnostic => diagnostic.Name == "soap.response")
            .Metadata["soap.response.header.X-Server"]);
    }

    private static SoapOperationAdapter CreateAdapter(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> response)
    {
        return new SoapOperationAdapter(new HttpClient(new DelegateSoapMessageHandler(response)), new DefaultOperationTemplateRenderer());
    }

    private static Task<AdapterExecutionResult> ExecuteAsync(
        SoapAdapterConfiguration configuration,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> response,
        IReadOnlyDictionary<string, string>? secrets = null,
        JsonNode? payload = null)
    {
        return ExecuteCompiledAsync(Compile(configuration), response, secrets, payload);
    }

    private static async Task<AdapterExecutionResult> ExecuteCompiledAsync(
        CompiledOperation operation,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> response,
        IReadOnlyDictionary<string, string>? secrets = null,
        JsonNode? payload = null)
    {
        var adapter = CreateAdapter(response);
        return await adapter.ExecuteAsync(new AdapterExecutionRequest
        {
            Operation = operation,
            Context = new OperationExecutionContext { CorrelationId = "corr" },
            Payload = payload,
            ResolvedSecrets = secrets is null
                ? new Dictionary<string, string>()
                : new Dictionary<string, string>(secrets, StringComparer.Ordinal)
        }, CancellationToken.None);
    }

    private static SoapAdapterConfiguration CreateConfiguration()
    {
        return new SoapAdapterConfiguration
        {
            Version = SoapProtocolVersions.Soap11,
            Endpoint = "https://soap.example/service",
            Action = "urn:operation",
            Namespaces = new Dictionary<string, string> { ["sample"] = "urn:sample" },
            EnvelopeTemplate = new JsonObject
            {
                ["body"] = new JsonObject { ["sample:Operation"] = new JsonObject { ["sample:Value"] = "value" } }
            },
            ExpectedStatusCodes = [200]
        };
    }

    private static CompiledOperation Compile(SoapAdapterConfiguration configuration)
    {
        return CreateCompiled(SoapAdapterConfiguration.AdapterKind, configuration.ToAdapterConfiguration().Settings);
    }

    private static CompiledOperation CreateCompiled(string adapterKind, JsonObject settings)
    {
        return new CompiledOperation
        {
            OperationKey = "soap.coverage",
            Version = "1.0.0",
            Kind = SoapAdapterConfiguration.AdapterKind,
            AdapterConfiguration = new AdapterConfiguration
            {
                Kind = adapterKind,
                Settings = settings
            },
            ExecutionPolicy = new ExecutionPolicy(),
            RedactionPolicy = new RedactionPolicy(),
            Checksum = "test"
        };
    }

    private sealed class DelegateSoapMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> response;

        public DelegateSoapMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> response)
        {
            this.response = response;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return response(request, cancellationToken);
        }
    }

    private sealed record CapturedSoapRequest(
        IReadOnlyDictionary<string, string> Headers,
        IReadOnlyDictionary<string, string> ContentHeaders,
        string Body)
    {
        public static async Task<CapturedSoapRequest> CreateAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var headers = request.Headers.ToDictionary(header => header.Key, header => string.Join(",", header.Value));
            var contentHeaders = request.Content!.Headers.ToDictionary(header => header.Key, header => string.Join(",", header.Value));
            var body = await request.Content.ReadAsStringAsync(cancellationToken);
            return new CapturedSoapRequest(headers, contentHeaders, body);
        }
    }
}
