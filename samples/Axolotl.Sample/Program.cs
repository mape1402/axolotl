using System.Net;
using System.Text.Json.Nodes;
using Axolotl.Mesh;
using Axolotl.Mesh.Http;
using Axolotl.Mesh.Yaml;

namespace Axolotl.Sample;

/// <summary>
/// Runs the Axolotl.Mesh executable sample.
/// </summary>
internal static class Program
{
    /// <summary>
    /// Loads, compiles, and executes the sample operation.
    /// </summary>
    /// <returns>The process exit code.</returns>
    private static async Task<int> Main()
    {
        var yamlPath = Path.Combine(AppContext.BaseDirectory, "samples", "customers.create.yaml");
        var yaml = await File.ReadAllTextAsync(yamlPath).ConfigureAwait(false);
        var loadResult = new OperationYamlLoader().Load(yaml);
        Ensure(loadResult.Succeeded, "YAML sample failed to load.");

        var compileResult = new DefaultOperationCompiler().Compile(loadResult.OperationVersion!);
        Ensure(compileResult.Succeeded, "Operation failed to compile.");
        var operation = compileResult.Operation ?? throw new InvalidOperationException("Operation compiler returned no operation.");

        var handler = new SampleHttpMessageHandler();
        var executor = new DefaultOperationExecutor(new OperationExecutorOptions
        {
            AdapterResolver = new OperationAdapterRegistry(
            [
                new HttpOperationAdapter(new HttpClient(handler))
            ]),
            SecretResolver = new DictionarySecretResolver(new Dictionary<string, string>
            {
                ["${secret.crm.baseUrl}"] = "https://crm.example",
                ["${secret.crm.accessToken}"] = "sample-token"
            })
        });

        var result = await executor.ExecuteAsync(new OperationExecutionRequest
        {
            Operation = operation,
            Context = new OperationExecutionContext
            {
                CorrelationId = "sample-correlation"
            },
            Input = new JsonObject
            {
                ["id"] = "cust-001",
                ["name"] = "Ada Lovelace"
            }
        }).ConfigureAwait(false);

        Ensure(result.Status == OperationExecutionStatus.Succeeded, $"Execution failed with status {result.Status}.");
        Ensure(result.Output?["customerId"]?.GetValue<string>() == "crm-cust-001", "Unexpected customer id.");
        Ensure(handler.RequestUri?.ToString() == "https://crm.example/customers", "Unexpected request URI.");
        Ensure(handler.AuthorizationHeader == "Bearer sample-token", "Authorization header was not resolved.");

        var diagnosticText = string.Join(
            " ",
            result.Diagnostics.SelectMany(diagnostic => diagnostic.Metadata.Values));
        Ensure(!diagnosticText.Contains("sample-token", StringComparison.Ordinal), "Diagnostics leaked the access token.");
        Ensure(!diagnosticText.Contains("https://crm.example", StringComparison.Ordinal), "Diagnostics leaked the base URL secret.");

        Console.WriteLine("Axolotl.Mesh sample executed successfully.");
        Console.WriteLine($"Operation: {operation.OperationKey}@{operation.Version}");
        Console.WriteLine($"Checksum: {operation.Checksum}");
        Console.WriteLine($"Adapter status: {result.AdapterStatus}");
        Console.WriteLine($"Customer id: {result.Output?["customerId"]?.GetValue<string>()}");
        Console.WriteLine("Diagnostics redacted: true");

        return 0;
    }

    /// <summary>
    /// Throws when a sample assertion is not satisfied.
    /// </summary>
    /// <param name="condition">The condition that must be true.</param>
    /// <param name="message">The error message to use when the condition is false.</param>
    private static void Ensure(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    /// <summary>
    /// Captures the outgoing HTTP request and returns a deterministic sample response.
    /// </summary>
    private sealed class SampleHttpMessageHandler : HttpMessageHandler
    {
        /// <summary>
        /// Gets the request URI captured by the sample handler.
        /// </summary>
        public Uri? RequestUri { get; private set; }

        /// <summary>
        /// Gets the authorization header captured by the sample handler.
        /// </summary>
        public string? AuthorizationHeader { get; private set; }

        /// <inheritdoc />
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            AuthorizationHeader = request.Headers.Authorization?.ToString();

            var body = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            Ensure(body.Contains("Ada Lovelace", StringComparison.Ordinal), "Request body did not include the sample input.");

            return new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent("""{"customerId":"crm-cust-001","token":"sample-token"}""")
            };
        }
    }
}
