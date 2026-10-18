using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Axolotl.Mesh;
using Axolotl.Mesh.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Axolotl.Mesh.Integration.Tests;

/// <summary>
/// Verifies HTTP adapter validation and transport failure behavior.
/// </summary>
[TestClass]
public sealed class HttpAdapterEdgeCaseTests
{
    /// <summary>
    /// Verifies configuration validation accepts valid forms and rejects every invalid category.
    /// </summary>
    [TestMethod]
    public async Task HttpAdapterValidatesKindsSerializedSettingsAndConfigurationCategories()
    {
        var adapter = CreateAdapter((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        var valid = await adapter.ValidateAsync(Compile(CreateConfiguration()), CancellationToken.None);
        Assert.IsTrue(valid.Succeeded);
        Assert.AreEqual(HttpAdapterConfiguration.AdapterKind, adapter.Kind);
        Assert.ThrowsException<ArgumentNullException>(() => adapter.ValidateAsync(null!, CancellationToken.None));
        Assert.ThrowsException<ArgumentNullException>(() => new HttpOperationAdapter(null!, new DefaultOperationTemplateRenderer()));
        Assert.ThrowsException<ArgumentNullException>(() => new HttpOperationAdapter(new HttpClient(), null!));

        var wrongKind = await adapter.ValidateAsync(Compile(CreateConfiguration()) with { Kind = "other" }, CancellationToken.None);
        Assert.IsFalse(wrongKind.Succeeded);

        var wrongConfigurationKind = await adapter.ValidateAsync(Compile(CreateConfiguration()) with
        {
            AdapterConfiguration = new AdapterConfiguration
            {
                Kind = "other",
                Settings = new JsonObject()
            }
        }, CancellationToken.None);
        Assert.IsFalse(wrongConfigurationKind.Succeeded);

        var unreadable = await adapter.ValidateAsync(CreateCompiled("http", new JsonObject { ["method"] = 7 }), CancellationToken.None);
        Assert.IsFalse(unreadable.Succeeded);

        var invalid = CreateConfiguration() with
        {
            Method = string.Empty,
            BaseUrl = string.Empty,
            Path = string.Empty,
            ExpectedStatusCodes = [99, 600],
            RequestBodySizeLimitBytes = 0,
            ResponseBodySizeLimitBytes = -1,
            Query = new Dictionary<string, string> { [""] = null! },
            Headers = new Dictionary<string, string> { [""] = null! }
        };
        var invalidResult = await adapter.ValidateAsync(Compile(invalid), CancellationToken.None);
        Assert.IsFalse(invalidResult.Succeeded);
        Assert.IsTrue(invalidResult.Errors.Length >= 10);

        var invalidToken = await adapter.ValidateAsync(Compile(CreateConfiguration() with { Method = "POST /bad" }), CancellationToken.None);
        Assert.IsFalse(invalidToken.Succeeded);
        var invalidBase = await adapter.ValidateAsync(Compile(CreateConfiguration() with { BaseUrl = "not-a-uri" }), CancellationToken.None);
        Assert.IsFalse(invalidBase.Succeeded);
        var invalidPath = await adapter.ValidateAsync(Compile(CreateConfiguration() with { Path = "https://absolute.example" }), CancellationToken.None);
        Assert.IsFalse(invalidPath.Succeeded);
        var templated = await adapter.ValidateAsync(Compile(CreateConfiguration() with
        {
            BaseUrl = "${input.baseUrl}",
            Path = "${input.path}"
        }), CancellationToken.None);
        Assert.IsTrue(templated.Succeeded);

        foreach (var auth in new HttpAuthConfiguration?[]
        {
            null,
            new HttpAuthConfiguration { Mode = HttpAuthMode.None },
            new HttpAuthConfiguration { Mode = HttpAuthMode.Bearer },
            new HttpAuthConfiguration { Mode = HttpAuthMode.Basic },
            new HttpAuthConfiguration { Mode = HttpAuthMode.ApiKeyHeader },
            new HttpAuthConfiguration { Mode = HttpAuthMode.ApiKeyQuery }
        })
        {
            var result = await adapter.ValidateAsync(Compile(CreateConfiguration() with { Auth = auth }), CancellationToken.None);
            if (auth is null || auth.Mode == HttpAuthMode.None)
            {
                Assert.IsTrue(result.Succeeded);
            }
            else
            {
                Assert.IsFalse(result.Succeeded);
            }
        }

        Assert.IsTrue((await adapter.ValidateAsync(Compile(CreateConfiguration() with
        {
            Auth = new HttpAuthConfiguration { Mode = (HttpAuthMode)999 }
        }), CancellationToken.None)).Succeeded);
    }

    /// <summary>
    /// Verifies the adapter returns normalized failures for request construction, response parsing, and transport errors.
    /// </summary>
    [TestMethod]
    public async Task HttpAdapterNormalizesConstructionParsingAndTransportFailures()
    {
        var wrongConfiguration = await ExecuteAsync(
            CreateCompiled("other", new JsonObject()),
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.AreEqual(OperationErrorCode.AdapterConfigurationInvalid, wrongConfiguration.Error?.Code);

        var missingTemplate = await ExecuteAsync(
            Compile(CreateConfiguration() with { BaseUrl = "${secret.vault.url}" }),
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.AreEqual(OperationErrorCode.MappingFailed, missingTemplate.Error?.Code);

        var invalidResolvedUri = await ExecuteAsync(
            Compile(CreateConfiguration() with { BaseUrl = "${input.baseUrl}" }),
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)),
            new JsonObject { ["baseUrl"] = "not-an-absolute-uri" });
        Assert.AreEqual(OperationErrorCode.AdapterConfigurationInvalid, invalidResolvedUri.Error?.Code);

        var invalidResponseJson = await ExecuteAsync(
            Compile(CreateConfiguration()),
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{invalid", Encoding.UTF8, "application/json")
            }));
        Assert.AreEqual(OperationErrorCode.ResponseParsingFailed, invalidResponseJson.Error?.Code);
        Assert.IsTrue(invalidResponseJson.Error?.Metadata["exception.type"]?.Contains("Json", StringComparison.Ordinal) ?? false);

        var requestFailure = await ExecuteAsync(
            Compile(CreateConfiguration()),
            (_, _) => throw new HttpRequestException("offline"));
        Assert.AreEqual(OperationErrorCode.AdapterExecutionFailed, requestFailure.Error?.Code);
        Assert.IsTrue(requestFailure.Error?.Retryable ?? false);

        var invalidContentType = await ExecuteAsync(
            Compile(CreateConfiguration() with
            {
                BodyTemplate = new JsonObject(),
                Headers = new Dictionary<string, string> { ["Content-Type"] = "bad content type;" }
            }),
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.AreEqual(OperationErrorCode.AdapterConfigurationInvalid, invalidContentType.Error?.Code);

        var invalidRelativeUri = await ExecuteAsync(
            Compile(CreateConfiguration() with { Path = "${input.path}" }),
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)),
            new JsonObject { ["path"] = "http://[bad" });
        Assert.AreEqual(OperationErrorCode.AdapterConfigurationInvalid, invalidRelativeUri.Error?.Code);

        var missingAuthSecret = await ExecuteAsync(
            Compile(CreateConfiguration() with
            {
                Auth = new HttpAuthConfiguration
                {
                    Mode = HttpAuthMode.Bearer,
                    Token = SecretReference.Parse("${secret.vault.token}")
                }
            }),
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.AreEqual(OperationErrorCode.MappingFailed, missingAuthSecret.Error?.Code);
    }

    /// <summary>
    /// Verifies default status handling, response metadata, request header placement, and payload forms.
    /// </summary>
    [TestMethod]
    public async Task HttpAdapterHandlesDefaultStatusesAndAllResponseAndHeaderForms()
    {
        CapturedHttpRequest? captured = null;
        var defaultStatus = await ExecuteAsync(
            Compile(CreateConfiguration() with
            {
                ExpectedStatusCodes = [],
                Headers = new Dictionary<string, string>
                {
                    ["X-Request"] = "value",
                    ["Content-Type"] = "text/plain",
                    ["Content-Language"] = "en-US"
                }
            }),
            async (request, cancellationToken) =>
            {
                captured = await CapturedHttpRequest.CreateAsync(request, cancellationToken);
                var response = new HttpResponseMessage(HttpStatusCode.NoContent)
                {
                    Content = new StringContent(" [1,2] ", Encoding.UTF8, "text/plain")
                };
                response.Headers.Add("X-Response", "value");
                return response;
            });

        Assert.IsTrue(defaultStatus.Succeeded);
        Assert.AreEqual(1, defaultStatus.Payload?[0]?.GetValue<int>());
        Assert.IsNotNull(captured);
        Assert.AreEqual("value", captured.Headers["X-Request"]);
        Assert.IsTrue(captured.ContentHeaders["Content-Type"].Contains("text/plain", StringComparison.OrdinalIgnoreCase));
        Assert.AreEqual("en-US", captured.ContentHeaders["Content-Language"]);
        Assert.IsTrue(defaultStatus.Diagnostics.Single(diagnostic => diagnostic.Name == "http.response")
            .Metadata.ContainsKey("http.response.header.X-Response"));

        var noContent = await ExecuteAsync(
            Compile(CreateConfiguration()),
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        Assert.IsTrue(noContent.Succeeded);
        Assert.IsNull(noContent.Payload);

        var emptyText = await ExecuteAsync(
            Compile(CreateConfiguration()),
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("   ", Encoding.UTF8, "text/plain")
            }));
        Assert.IsNull(emptyText.Payload);

        var unexpectedClientError = await ExecuteAsync(
            Compile(CreateConfiguration()),
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)));
        Assert.IsFalse(unexpectedClientError.Succeeded);
        Assert.IsFalse(unexpectedClientError.Error?.Retryable ?? true);
        Assert.IsFalse(unexpectedClientError.Error?.Metadata.ContainsKey("http.response.body") ?? true);
    }

    /// <summary>
    /// Verifies authentication modes, JSON media types, non-empty failures, and empty response content.
    /// </summary>
    [TestMethod]
    public async Task HttpAdapterHandlesAuthenticationAndNullableResponseContent()
    {
        CapturedHttpRequest? captured = null;
        var bearer = SecretReference.Parse("${secret.vault.bearer}");
        var apiKey = SecretReference.Parse("${secret.vault.api-key}");
        var success = await ExecuteAsync(
            Compile(CreateConfiguration() with
            {
                Query = new Dictionary<string, string> { ["query"] = "value" },
                Auth = new HttpAuthConfiguration
                {
                    Mode = HttpAuthMode.Bearer,
                    Token = bearer
                }
            }),
            async (request, cancellationToken) =>
            {
                captured = await CapturedHttpRequest.CreateAsync(request, cancellationToken);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("plain", Encoding.UTF8, "application/json")
                };
            },
            secrets: new Dictionary<string, string> { [bearer.Expression] = "token" });
        Assert.IsFalse(success.Succeeded);
        Assert.AreEqual(OperationErrorCode.ResponseParsingFailed, success.Error?.Code);
        Assert.IsNotNull(captured);
        Assert.AreEqual("Bearer token", captured.Headers["Authorization"]);

        var basic = await ExecuteAsync(
            Compile(CreateConfiguration() with
            {
                Auth = new HttpAuthConfiguration
                {
                    Mode = HttpAuthMode.Basic,
                    Username = SecretReference.Parse("${secret.vault.username}"),
                    Password = SecretReference.Parse("${secret.vault.password}")
                }
            }),
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)),
            secrets: new Dictionary<string, string>
            {
                ["${secret.vault.username}"] = "ada",
                ["${secret.vault.password}"] = "pass"
            });
        Assert.IsTrue(basic.Succeeded);

        var headerKey = await ExecuteAsync(
            Compile(CreateConfiguration() with
            {
                Auth = new HttpAuthConfiguration
                {
                    Mode = HttpAuthMode.ApiKeyHeader,
                    Token = apiKey,
                    HeaderName = "X-Api-Key"
                }
            }),
            async (request, cancellationToken) =>
            {
                captured = await CapturedHttpRequest.CreateAsync(request, cancellationToken);
                return new HttpResponseMessage(HttpStatusCode.OK);
            },
            secrets: new Dictionary<string, string> { [apiKey.Expression] = "key" });
        Assert.IsTrue(headerKey.Succeeded);
        Assert.AreEqual("key", captured?.Headers["X-Api-Key"]);

        var queryKey = await ExecuteAsync(
            Compile(CreateConfiguration() with
            {
                Auth = new HttpAuthConfiguration
                {
                    Mode = HttpAuthMode.ApiKeyQuery,
                    Token = apiKey,
                    QueryName = "api_key"
                }
            }),
            async (request, cancellationToken) =>
            {
                captured = await CapturedHttpRequest.CreateAsync(request, cancellationToken);
                return new HttpResponseMessage(HttpStatusCode.OK);
            },
            secrets: new Dictionary<string, string> { [apiKey.Expression] = "key" });
        Assert.IsTrue(queryKey.Succeeded);
        Assert.IsTrue(captured?.Url.Contains("api_key=key", StringComparison.Ordinal) ?? false);

        var unexpected = await ExecuteAsync(
            Compile(CreateConfiguration()),
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)
            {
                Content = new StringContent("failure", Encoding.UTF8, "text/plain")
            }));
        Assert.IsTrue(unexpected.Error?.Retryable ?? false);
        Assert.AreEqual("failure", unexpected.Error?.Metadata["http.response.body"]);

        var nullContent = await ExecuteAsync(
            Compile(CreateConfiguration()),
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = null! }));
        Assert.IsTrue(nullContent.Succeeded);
        Assert.IsNull(nullContent.Payload);

        var unspecifiedContentType = await ExecuteAsync(
            Compile(CreateConfiguration()),
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(Encoding.UTF8.GetBytes("plain"))
            }));
        Assert.IsTrue(unspecifiedContentType.Succeeded);
        Assert.AreEqual("plain", unspecifiedContentType.Payload?.GetValue<string>());
    }

    private static HttpOperationAdapter CreateAdapter(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> response)
    {
        return new HttpOperationAdapter(new HttpClient(new DelegateHttpMessageHandler(response)), new DefaultOperationTemplateRenderer());
    }

    private static async Task<AdapterExecutionResult> ExecuteAsync(
        CompiledOperation operation,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> response,
        JsonNode? payload = null,
        IReadOnlyDictionary<string, string>? secrets = null)
    {
        var adapter = CreateAdapter(response);
        return await adapter.ExecuteAsync(new AdapterExecutionRequest
        {
            Operation = operation,
            Context = new OperationExecutionContext(),
            Payload = payload,
            ResolvedSecrets = secrets is null
                ? new Dictionary<string, string>()
                : new Dictionary<string, string>(secrets, StringComparer.Ordinal)
        }, CancellationToken.None);
    }

    private static HttpAdapterConfiguration CreateConfiguration()
    {
        return new HttpAdapterConfiguration
        {
            Method = "GET",
            BaseUrl = "https://api.example",
            Path = "/resource",
            ExpectedStatusCodes = [200]
        };
    }

    private static CompiledOperation Compile(HttpAdapterConfiguration configuration)
    {
        return CreateCompiled(HttpAdapterConfiguration.AdapterKind, configuration.ToAdapterConfiguration().Settings);
    }

    private static CompiledOperation CreateCompiled(string adapterKind, JsonObject settings)
    {
        return new CompiledOperation
        {
            OperationKey = "http.coverage",
            Version = "1.0.0",
            Kind = HttpAdapterConfiguration.AdapterKind,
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

    private sealed class DelegateHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> response;

        public DelegateHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> response)
        {
            this.response = response;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return response(request, cancellationToken);
        }
    }

    private sealed record CapturedHttpRequest(
        string Url,
        IReadOnlyDictionary<string, string> Headers,
        IReadOnlyDictionary<string, string> ContentHeaders)
    {
        public static async Task<CapturedHttpRequest> CreateAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var headers = request.Headers.ToDictionary(header => header.Key, header => string.Join(",", header.Value));
            var contentHeaders = request.Content is null
                ? new Dictionary<string, string>()
                : request.Content.Headers.ToDictionary(header => header.Key, header => string.Join(",", header.Value));
            if (request.Content is not null)
            {
                await request.Content.ReadAsStringAsync(cancellationToken);
            }

            return new CapturedHttpRequest(request.RequestUri!.ToString(), headers, contentHeaders);
        }
    }
}
