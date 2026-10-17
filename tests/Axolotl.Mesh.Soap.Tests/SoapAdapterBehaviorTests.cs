using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Axolotl.Mesh;
using Axolotl.Mesh.DependencyInjection;
using Axolotl.Mesh.Soap;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Axolotl.Mesh.Soap.Tests;

/// <summary>
/// Verifies SOAP adapter behavior for definition-first operations.
/// </summary>
[TestClass]
public sealed class SoapAdapterBehaviorTests
{
    /// <summary>
    /// Verifies that SOAP 1.1 envelopes render from payload, context, metadata, and secrets.
    /// </summary>
    [TestMethod]
    public async Task SoapAdapterRendersSoap11EnvelopeAndHeaders()
    {
        var configuration = CreateBaseConfiguration() with
        {
            Endpoint = "${secret.soap.endpoint}",
            Action = "urn:axolotl:sample:LookupCustomer",
            EnvelopeTemplate = new JsonObject
            {
                ["body"] = new JsonObject
                {
                    ["sample:LookupCustomer"] = new JsonObject
                    {
                        ["sample:CustomerId"] = "${input.customerId}",
                        ["sample:CorrelationId"] = "${context.correlationId}",
                        ["sample:Source"] = "${metadata.source}"
                    }
                }
            },
            Auth = new SoapAuthConfiguration
            {
                Mode = SoapAuthMode.Bearer,
                Token = SecretReference.Parse("${secret.soap.token}")
            }
        };
        var handler = new CapturingHttpMessageHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(CreateSuccessfulSoapResponse("crm-cust-100"), Encoding.UTF8, "text/xml")
            }));
        var adapter = new SoapOperationAdapter(new HttpClient(handler), new DefaultOperationTemplateRenderer());

        var result = await adapter.ExecuteAsync(
            new AdapterExecutionRequest
            {
                Operation = Compile(configuration),
                Context = new OperationExecutionContext
                {
                    CorrelationId = "corr-123",
                    Metadata = new Dictionary<string, string>
                    {
                        ["source"] = "unit-test"
                    }
                },
                Payload = new JsonObject
                {
                    ["customerId"] = "cust-100"
                },
                ResolvedSecrets = new Dictionary<string, string>
                {
                    ["${secret.soap.endpoint}"] = "https://soap.example/customers",
                    ["${secret.soap.token}"] = "token-value"
                }
            },
            CancellationToken.None);

        var requestDocument = XDocument.Parse(handler.RequestBody!);

        Assert.IsTrue(result.Succeeded);
        Assert.AreEqual("https://soap.example/customers", handler.RequestUri?.ToString());
        Assert.AreEqual("Bearer token-value", handler.RequestHeaders["Authorization"]);
        Assert.AreEqual("\"urn:axolotl:sample:LookupCustomer\"", handler.RequestHeaders["SOAPAction"]);
        Assert.IsTrue(handler.ContentHeaders["Content-Type"].Contains("text/xml", StringComparison.OrdinalIgnoreCase));
        Assert.AreEqual(
            "cust-100",
            requestDocument.Descendants().First(element =>
                element.Name.LocalName.Equals("CustomerId", StringComparison.Ordinal)).Value);
        Assert.AreEqual(
            "corr-123",
            requestDocument.Descendants().First(element =>
                element.Name.LocalName.Equals("CorrelationId", StringComparison.Ordinal)).Value);
        Assert.AreEqual(
            "unit-test",
            requestDocument.Descendants().First(element =>
                element.Name.LocalName.Equals("Source", StringComparison.Ordinal)).Value);
        Assert.AreEqual(CreateSuccessfulSoapResponse("crm-cust-100"), result.Payload?.GetValue<string>());
    }

    /// <summary>
    /// Verifies that SOAP 1.2 requests use the SOAP 1.2 media type and action parameter.
    /// </summary>
    [TestMethod]
    public async Task SoapAdapterSupportsSoap12ContentType()
    {
        var execution = await ExecuteDirectAsync(
            CreateBaseConfiguration() with
            {
                Version = SoapProtocolVersions.Soap12,
                Action = "urn:axolotl:sample:LookupCustomer"
            },
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(CreateSuccessfulSoapResponse("crm-cust-100"), Encoding.UTF8, "application/soap+xml")
            }));

        Assert.IsTrue(execution.Result.Succeeded);
        Assert.IsFalse(execution.Handler.RequestHeaders.ContainsKey("SOAPAction"));
        Assert.IsTrue(execution.Handler.ContentHeaders["Content-Type"].Contains("application/soap+xml", StringComparison.OrdinalIgnoreCase));
        Assert.IsTrue(execution.Handler.ContentHeaders["Content-Type"].Contains("action=\"urn:axolotl:sample:LookupCustomer\"", StringComparison.Ordinal));
    }

    /// <summary>
    /// Verifies that SOAP faults are surfaced as adapter failures with fault metadata.
    /// </summary>
    [TestMethod]
    public async Task SoapAdapterReportsSoapFaults()
    {
        var execution = await ExecuteDirectAsync(
            CreateBaseConfiguration(),
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)
            {
                Content = new StringContent("""
                    <soapenv:Envelope xmlns:soapenv="http://schemas.xmlsoap.org/soap/envelope/">
                      <soapenv:Body>
                        <soapenv:Fault>
                          <faultcode>soapenv:Server</faultcode>
                          <faultstring>Customer lookup failed</faultstring>
                        </soapenv:Fault>
                      </soapenv:Body>
                    </soapenv:Envelope>
                    """, Encoding.UTF8, "text/xml")
            }));

        Assert.IsFalse(execution.Result.Succeeded);
        Assert.AreEqual(OperationErrorCode.AdapterExecutionFailed, execution.Result.Error?.Code);
        Assert.AreEqual("soapenv:Server", execution.Result.Error?.Metadata["soap.fault.code"]);
        Assert.AreEqual("Customer lookup failed", execution.Result.Error?.Metadata["soap.fault.reason"]);
    }

    /// <summary>
    /// Verifies that invalid SOAP adapter configuration is reported before execution.
    /// </summary>
    [TestMethod]
    public async Task SoapAdapterValidatesConfigurationStrongly()
    {
        var configuration = new SoapAdapterConfiguration
        {
            Version = "2.0",
            Endpoint = "not-a-url",
            Namespaces = new Dictionary<string, string>
            {
                ["soapenv"] = "urn:reserved",
                [" "] = string.Empty
            },
            EnvelopeTemplate = new JsonObject(),
            ExpectedStatusCodes = [99, 600],
            Auth = new SoapAuthConfiguration
            {
                Mode = SoapAuthMode.ApiKeyHeader
            },
            RequestBodySizeLimitBytes = 0,
            ResponseBodySizeLimitBytes = -1
        };
        var adapter = new SoapOperationAdapter(new HttpClient(new CapturingHttpMessageHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)))),
            new DefaultOperationTemplateRenderer());

        var result = await adapter.ValidateAsync(Compile(configuration), CancellationToken.None);
        var messages = string.Join(" ", result.Errors.Select(error => error.Message));

        Assert.IsFalse(result.Succeeded);
        Assert.IsTrue(result.Errors.All(error => error.Code == OperationErrorCode.AdapterConfigurationInvalid));
        Assert.IsTrue(messages.Contains("version", StringComparison.OrdinalIgnoreCase));
        Assert.IsTrue(messages.Contains("endpoint", StringComparison.OrdinalIgnoreCase));
        Assert.IsTrue(messages.Contains("envelope", StringComparison.OrdinalIgnoreCase));
        Assert.IsTrue(messages.Contains("status code", StringComparison.OrdinalIgnoreCase));
        Assert.IsTrue(messages.Contains("API key", StringComparison.OrdinalIgnoreCase));
        Assert.IsTrue(messages.Contains("size limit", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Verifies that the SOAP adapter dependency injection helper exposes the HttpClient builder.
    /// </summary>
    [TestMethod]
    public async Task DependencyInjectionConfiguresSoapClientBuilder()
    {
        var handler = new CapturingHttpMessageHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(CreateSuccessfulSoapResponse("crm-cust-100"), Encoding.UTF8, "text/xml")
            }));
        IServiceCollection services = new ServiceCollection();
        services.AddSingleton(handler);
        services
            .AddAxolotl()
            .UseSoap(soap =>
                soap.HttpClient.ConfigurePrimaryHttpMessageHandler(serviceProvider =>
                    serviceProvider.GetRequiredService<CapturingHttpMessageHandler>()));

        using var serviceProvider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });

        var executor = serviceProvider.GetRequiredService<IAxolotlExecutor>();
        var result = await executor.ExecuteAsync(new OperationExecutionRequest
        {
            Operation = Compile(CreateBaseConfiguration()),
            Context = new OperationExecutionContext
            {
                CorrelationId = "corr-123"
            },
            Input = new JsonObject
            {
                ["customerId"] = "cust-100"
            }
        });

        Assert.AreEqual(OperationExecutionStatus.Succeeded, result.Status);
        Assert.AreEqual("https://soap.example/customers", handler.RequestUri?.ToString());
    }

    private static async Task<(AdapterExecutionResult Result, CapturingHttpMessageHandler Handler)> ExecuteDirectAsync(
        SoapAdapterConfiguration configuration,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler,
        JsonNode? payload = null,
        OperationExecutionContext? context = null,
        Dictionary<string, string>? secrets = null)
    {
        var capturingHandler = new CapturingHttpMessageHandler(handler);
        var adapter = new SoapOperationAdapter(new HttpClient(capturingHandler), new DefaultOperationTemplateRenderer());
        var result = await adapter.ExecuteAsync(
            new AdapterExecutionRequest
            {
                Operation = Compile(configuration),
                Context = context ?? new OperationExecutionContext
                {
                    CorrelationId = "corr-123"
                },
                Payload = payload ?? new JsonObject
                {
                    ["customerId"] = "cust-100"
                },
                ResolvedSecrets = secrets ?? []
            },
            CancellationToken.None);

        return (result, capturingHandler);
    }

    private static SoapAdapterConfiguration CreateBaseConfiguration()
    {
        return new SoapAdapterConfiguration
        {
            Version = SoapProtocolVersions.Soap11,
            Endpoint = "https://soap.example/customers",
            Namespaces = new Dictionary<string, string>
            {
                ["sample"] = "urn:axolotl:sample"
            },
            EnvelopeTemplate = new JsonObject
            {
                ["body"] = new JsonObject
                {
                    ["sample:LookupCustomer"] = new JsonObject
                    {
                        ["sample:CustomerId"] = "${input.customerId}",
                        ["sample:CorrelationId"] = "${context.correlationId}"
                    }
                }
            },
            ExpectedStatusCodes = [200]
        };
    }

    private static CompiledOperation Compile(SoapAdapterConfiguration configuration)
    {
        var result = new DefaultOperationCompiler().Compile(new OperationVersion
        {
            OperationKey = "soap.test",
            Version = "1.0.0",
            Kind = SoapAdapterConfiguration.AdapterKind,
            AdapterConfiguration = configuration.ToAdapterConfiguration(),
            ExecutionPolicy = new ExecutionPolicy(),
            RedactionPolicy = new RedactionPolicy
            {
                Headers = ["Authorization"],
                BodyPaths = []
            }
        });

        Assert.IsTrue(result.Succeeded);
        Assert.IsNotNull(result.Operation);
        return result.Operation;
    }

    private static string CreateSuccessfulSoapResponse(string customerId)
    {
        return $$"""
            <soapenv:Envelope xmlns:soapenv="http://schemas.xmlsoap.org/soap/envelope/" xmlns:sample="urn:axolotl:sample">
              <soapenv:Body>
                <sample:LookupCustomerResponse>
                  <sample:CustomerId>{{customerId}}</sample:CustomerId>
                </sample:LookupCustomerResponse>
              </soapenv:Body>
            </soapenv:Envelope>
            """;
    }

    private sealed class CapturingHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler;

        public CapturingHttpMessageHandler(
            Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
        {
            this.handler = handler;
        }

        public Uri? RequestUri { get; private set; }

        public Dictionary<string, string> RequestHeaders { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, string> ContentHeaders { get; } = new(StringComparer.OrdinalIgnoreCase);

        public string? RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            foreach (var header in request.Headers)
            {
                RequestHeaders[header.Key] = string.Join(",", header.Value);
            }

            if (request.Content is not null)
            {
                RequestBody = await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                foreach (var header in request.Content.Headers)
                {
                    ContentHeaders[header.Key] = string.Join(",", header.Value);
                }
            }

            return await handler(request, cancellationToken).ConfigureAwait(false);
        }
    }
}
