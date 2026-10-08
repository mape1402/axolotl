using System.Net;
using System.Text.Json.Nodes;
using Axolotl.Mesh;
using Axolotl.Mesh.DependencyInjection;
using Axolotl.Mesh.Http;
using Axolotl.Mesh.Yaml;
using Microsoft.Extensions.DependencyInjection;

namespace Axolotl.Sample;

/// <summary>
/// Configures dependency injection and runs the Axolotl.Mesh executable sample.
/// </summary>
internal static class Program
{
    /// <summary>
    /// Builds the sample service provider and runs the sample.
    /// </summary>
    /// <returns>The process exit code.</returns>
    private static async Task<int> Main()
    {
        IServiceCollection services = new ServiceCollection();

        services
            .AddAxolotlMesh()
            .AddAxolotlHttpAdapter(builder =>
                builder.ConfigurePrimaryHttpMessageHandler<SampleHttpMessageHandler>())
            .AddSingleton<ISampleRunner, SampleRunner>()
            .AddSingleton<ISecretResolver, SampleSecretResolver>()
            .AddSingleton<ISampleHttpRequestRecorder, SampleHttpRequestRecorder>()
            .AddTransient<SampleHttpMessageHandler>();

        await using var serviceProvider = services.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true
            });

        return await serviceProvider
            .GetRequiredService<ISampleRunner>()
            .RunAsync()
            .ConfigureAwait(false);
    }
}

/// <summary>
/// Runs the sample flow.
/// </summary>
internal interface ISampleRunner
{
    /// <summary>
    /// Executes the sample.
    /// </summary>
    /// <returns>The process exit code.</returns>
    Task<int> RunAsync();
}

/// <summary>
/// Loads, compiles, and executes the sample operation through injected Axolotl.Mesh services.
/// </summary>
internal sealed class SampleRunner : ISampleRunner
{
    private readonly IOperationYamlLoader yamlLoader;
    private readonly IOperationCompiler compiler;
    private readonly IOperationExecutor executor;
    private readonly ISampleHttpRequestRecorder recorder;

    /// <summary>
    /// Initializes a new instance of the <see cref="SampleRunner"/> class.
    /// </summary>
    /// <param name="yamlLoader">The YAML loader.</param>
    /// <param name="compiler">The operation compiler.</param>
    /// <param name="executor">The operation executor.</param>
    /// <param name="recorder">The HTTP request recorder.</param>
    public SampleRunner(
        IOperationYamlLoader yamlLoader,
        IOperationCompiler compiler,
        IOperationExecutor executor,
        ISampleHttpRequestRecorder recorder)
    {
        this.yamlLoader = yamlLoader;
        this.compiler = compiler;
        this.executor = executor;
        this.recorder = recorder;
    }

    /// <inheritdoc />
    public async Task<int> RunAsync()
    {
        var yamlPath = Path.Combine(AppContext.BaseDirectory, "samples", "customers.create.yaml");
        var yaml = await File.ReadAllTextAsync(yamlPath).ConfigureAwait(false);
        var loadResult = yamlLoader.Load(yaml);
        Ensure(loadResult.Succeeded, "YAML sample failed to load.");

        var compileResult = compiler.Compile(loadResult.OperationVersion!);
        Ensure(compileResult.Succeeded, "Operation failed to compile.");
        var operation = compileResult.Operation ?? throw new InvalidOperationException("Operation compiler returned no operation.");

        var result = await executor.ExecuteAsync(new OperationExecutionRequest
        {
            Operation = operation,
            Context = new OperationExecutionContext
            {
                CorrelationId = "sample-correlation",
                Metadata = new Dictionary<string, string>
                {
                    ["source"] = "sample"
                }
            },
            Input = new JsonObject
            {
                ["id"] = "cust-001",
                ["name"] = "Ada Lovelace"
            }
        }).ConfigureAwait(false);

        Ensure(result.Status == OperationExecutionStatus.Succeeded, $"Execution failed with status {result.Status}.");
        Ensure(result.Output?["customerId"]?.GetValue<string>() == "crm-cust-001", "Unexpected customer id.");
        Ensure(
            recorder.RequestUri?.ToString() == "https://crm.example/customers/cust-001?source=sample&trace=sample-correlation",
            "Unexpected request URI.");
        Ensure(recorder.AuthorizationHeader == "Bearer sample-token", "Authorization header was not resolved.");
        Ensure(recorder.CorrelationHeader == "sample-correlation", "Correlation header was not templated.");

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

    private static void Ensure(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}

/// <summary>
/// Records the HTTP request emitted by the sample adapter.
/// </summary>
internal interface ISampleHttpRequestRecorder
{
    /// <summary>
    /// Gets the request URI captured by the sample handler.
    /// </summary>
    Uri? RequestUri { get; }

    /// <summary>
    /// Gets the authorization header captured by the sample handler.
    /// </summary>
    string? AuthorizationHeader { get; }

    /// <summary>
    /// Gets the correlation header captured by the sample handler.
    /// </summary>
    string? CorrelationHeader { get; }

    /// <summary>
    /// Captures request details.
    /// </summary>
    /// <param name="requestUri">The request URI.</param>
    /// <param name="authorizationHeader">The authorization header.</param>
    /// <param name="correlationHeader">The correlation header.</param>
    void Capture(Uri? requestUri, string? authorizationHeader, string? correlationHeader);
}

/// <summary>
/// Stores request information captured by the sample HTTP handler.
/// </summary>
internal sealed class SampleHttpRequestRecorder : ISampleHttpRequestRecorder
{
    /// <inheritdoc />
    public Uri? RequestUri { get; private set; }

    /// <inheritdoc />
    public string? AuthorizationHeader { get; private set; }

    /// <inheritdoc />
    public string? CorrelationHeader { get; private set; }

    /// <inheritdoc />
    public void Capture(Uri? requestUri, string? authorizationHeader, string? correlationHeader)
    {
        RequestUri = requestUri;
        AuthorizationHeader = authorizationHeader;
        CorrelationHeader = correlationHeader;
    }
}

/// <summary>
/// Resolves the sample secrets used by the YAML operation.
/// </summary>
internal sealed class SampleSecretResolver : ISecretResolver
{
    private static readonly IReadOnlyDictionary<string, string> Secrets = new Dictionary<string, string>
    {
        ["${secret.crm.baseUrl}"] = "https://crm.example",
        ["${secret.crm.accessToken}"] = "sample-token"
    };

    /// <inheritdoc />
    public ValueTask<string?> ResolveAsync(
        SecretReference reference,
        OperationExecutionContext context,
        CancellationToken cancellationToken)
    {
        return ValueTask.FromResult(Secrets.TryGetValue(reference.Expression, out var value) ? value : null);
    }
}

/// <summary>
/// Captures the outgoing HTTP request and returns a deterministic sample response.
/// </summary>
internal sealed class SampleHttpMessageHandler : HttpMessageHandler
{
    private readonly ISampleHttpRequestRecorder recorder;

    /// <summary>
    /// Initializes a new instance of the <see cref="SampleHttpMessageHandler"/> class.
    /// </summary>
    /// <param name="recorder">The request recorder.</param>
    public SampleHttpMessageHandler(ISampleHttpRequestRecorder recorder)
    {
        this.recorder = recorder;
    }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        recorder.Capture(
            request.RequestUri,
            request.Headers.Authorization?.ToString(),
            request.Headers.TryGetValues("X-Correlation-Id", out var correlationHeaders)
                ? correlationHeaders.SingleOrDefault()
                : null);

        var body = request.Content is null
            ? string.Empty
            : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        Ensure(body.Contains("Ada Lovelace", StringComparison.Ordinal), "Request body did not include the sample input.");
        Ensure(body.Contains("cust-001", StringComparison.Ordinal), "Request body did not include the sample id.");
        Ensure(body.Contains("sample-correlation", StringComparison.Ordinal), "Request body did not include the sample context.");

        return new HttpResponseMessage(HttpStatusCode.Created)
        {
            Content = new StringContent("""{"customerId":"crm-cust-001","token":"sample-token"}""")
        };
    }

    private static void Ensure(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
