using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Axolotl.Mesh;
using Axolotl.Mesh.Configuration;
using Axolotl.Mesh.DependencyInjection;
using Axolotl.Mesh.Soap;
using Axolotl.Mesh.Storage.FileSystem.DependencyInjection;
using Axolotl.Mesh.Yaml;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Axolotl.Tests;

/// <summary>
/// Verifies the public Axolotl execution API.
/// </summary>
[TestClass]
public sealed class ExecutionApiTests
{
    /// <summary>
    /// Verifies that Axolotl can execute one code-first operation and one definition-first operation.
    /// </summary>
    [TestMethod]
    public async Task ExecutorRunsCodeFirstAndDefinitionFirstOperations()
    {
        var directory = Directory.CreateTempSubdirectory("axolotl-execution-api-");
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory.FullName, "customers.create.yaml"), """
                key: customers.create
                version: 1.0.0
                kind: http
                adapter:
                  method: POST
                  baseUrl: ${config:ExternalApis:Crm:BaseUrl}
                  path: /customers/${input.customerId}
                  headers:
                    Content-Type: application/json
                  body:
                    requestCustomerId: ${input.customerId}
                    name: ${input.name}
                  expectedStatusCodes: [201]
                """);
            await File.WriteAllTextAsync(Path.Combine(directory.FullName, "orders.create.yaml"), """
                key: orders.create
                version: 1.0.0
                kind: http
                adapter:
                  method: POST
                  baseUrl: ${config:ExternalApis:Crm:BaseUrl}
                  path: /orders/${input.orderId}
                  headers:
                    Content-Type: application/json
                  body:
                    orderId: ${input.orderId}
                    customerId: ${input.customerId}
                    total: ${input.total}
                  expectedStatusCodes: [201]
                """);

            var handler = new CapturingHttpMessageHandler(RespondAsync);
            using var serviceProvider = CreateServiceProvider(directory.FullName, handler);
            var executor = serviceProvider.GetRequiredService<IAxolotlExecutor>();

            var customer = await executor.ExecuteAsync(new CreateCustomerRequest
            {
                CustomerId = "cust-100",
                Name = "Ada Lovelace"
            });
            var order = await executor.ExecuteAsync(
                "orders.create",
                new CreateOrderRequest
                {
                    OrderId = "ord-200",
                    CustomerId = "cust-100",
                    Total = 42.50m
                });

            Assert.AreEqual(OperationExecutionStatus.Succeeded, customer.Status);
            Assert.AreEqual("crm-cust-100", customer.Output?.CustomerId);
            Assert.AreEqual(OperationExecutionStatus.Succeeded, order.Status);
            Assert.AreEqual("crm-ord-200", order.Output?["orderId"]?.GetValue<string>());
            Assert.AreEqual(2, handler.Requests.Count);
            Assert.AreEqual("http://localhost/customers/cust-100", handler.Requests[0].RequestUri?.ToString());
            Assert.AreEqual("http://localhost/orders/ord-200", handler.Requests[1].RequestUri?.ToString());
            Assert.AreEqual(
                "cust-100",
                JsonNode.Parse(handler.Requests[0].Body!)?["requestCustomerId"]?.GetValue<string>());
            Assert.AreEqual("Ada Lovelace", JsonNode.Parse(handler.Requests[0].Body!)?["name"]?.GetValue<string>());
            Assert.AreEqual(42.50m, JsonNode.Parse(handler.Requests[1].Body!)?["total"]?.GetValue<decimal>());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// Verifies that a YAML envelope property is consumed by the SOAP adapter configuration.
    /// </summary>
    [TestMethod]
    public async Task YamlSoapDefinitionUsesEnvelopeAdapterProperty()
    {
        var loadResult = new OperationYamlLoader().Load("""
            key: customers.lookup
            version: 1.0.0
            kind: soap
            adapter:
              endpoint: https://crm.example/soap/customers
              namespaces:
                sample: urn:axolotl:sample
              envelope:
                body:
                  "sample:LookupCustomer":
                    "sample:CustomerId": "${input.customerId}"
            """);

        Assert.IsTrue(loadResult.Succeeded);
        Assert.IsNotNull(loadResult.OperationVersion);

        var compilation = new DefaultOperationCompiler().Compile(loadResult.OperationVersion);
        var adapter = new SoapOperationAdapter(new HttpClient(), new DefaultOperationTemplateRenderer());
        var validation = await adapter.ValidateAsync(compilation.Operation!, CancellationToken.None);

        Assert.IsTrue(compilation.Succeeded);
        Assert.IsTrue(validation.Succeeded);
    }

    /// <summary>
    /// Verifies that code-first execution reports an unbound request type clearly.
    /// </summary>
    [TestMethod]
    public async Task CodeFirstExecutionReportsUnboundRequest()
    {
        IServiceCollection services = new ServiceCollection();
        services
            .AddAxolotl()
            .UseHttp();

        using var serviceProvider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });
        var executor = serviceProvider.GetRequiredService<IAxolotlExecutor>();

        var result = await executor.ExecuteAsync(new UnboundRequest());

        Assert.AreEqual(OperationExecutionStatus.Failed, result.Status);
        Assert.AreEqual(OperationErrorCode.OperationNotFound, result.Error?.Code);
    }

    private static ServiceProvider CreateServiceProvider(
        string operationDirectory,
        CapturingHttpMessageHandler handler)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Axolotl:Operations:YamlFiles:0"] = Path.Combine(operationDirectory, "*.yaml"),
                ["ExternalApis:Crm:BaseUrl"] = "http://localhost"
            })
            .Build();
        IServiceCollection services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton(handler);
        services
            .AddAxolotl()
            .UseRequests(requests => requests
                .FromAssemblyContaining<CreateCustomerRequest>())
            .UseConfiguration(configuration)
            .UseYamlDefinitions()
            .UseFileSystemStorage(storage => storage
                .FromFiles(Path.Combine(operationDirectory, "*.yaml")))
            .UseHttp(http =>
                http.HttpClient.ConfigurePrimaryHttpMessageHandler(serviceProvider =>
                    serviceProvider.GetRequiredService<CapturingHttpMessageHandler>()));

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });
    }

    private static Task<HttpResponseMessage> RespondAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var path = request.RequestUri?.AbsolutePath ?? string.Empty;
        var payload = path.StartsWith("/customers/", StringComparison.Ordinal)
            ? """{"customerId":"crm-cust-100","source":"sample-crm"}"""
            : """{"orderId":"crm-ord-200","source":"sample-crm"}""";

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Created)
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        });
    }

    [AxolotlOperation("customers.create")]
    private sealed class CreateCustomerRequest : IAxolotlRequest<CustomerResponse>
    {
        public required string CustomerId { get; init; }

        public required string Name { get; init; }
    }

    private sealed class CreateOrderRequest
    {
        public required string OrderId { get; init; }

        public required string CustomerId { get; init; }

        public decimal Total { get; init; }
    }

    private sealed class CustomerResponse
    {
        public required string CustomerId { get; init; }

        public string? Source { get; init; }
    }

    private sealed class UnboundRequest : IAxolotlRequest
    {
    }

    private sealed class CapturedRequest
    {
        public Uri? RequestUri { get; init; }

        public string? Body { get; init; }
    }

    private sealed class CapturingHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler;

        public CapturingHttpMessageHandler(
            Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
        {
            this.handler = handler;
        }

        public List<CapturedRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var body = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            Requests.Add(new CapturedRequest
            {
                RequestUri = request.RequestUri,
                Body = body
            });

            return await handler(request, cancellationToken).ConfigureAwait(false);
        }
    }
}
