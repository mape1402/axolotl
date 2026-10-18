namespace Axolotl.Mesh;

/// <summary>
/// Configures dependencies used by <see cref="DefaultOperationExecutor"/>.
/// </summary>
public sealed record OperationExecutorOptions
{
    /// <summary>
    /// Gets code-first request bindings.
    /// </summary>
    public IAxolotlRequestRegistry RequestRegistry { get; init; } = AxolotlRequestRegistry.Empty;

    /// <summary>
    /// Gets the resolver used to locate compiled operations by key.
    /// </summary>
    public IOperationResolver? OperationResolver { get; init; }

    /// <summary>
    /// Gets the legacy provider used when an explicit operation resolver has not been configured.
    /// </summary>
    public IOperationProvider OperationProvider { get; init; } = EmptyOperationProvider.Instance;

    /// <summary>
    /// Gets the resolver used to locate adapters by operation kind.
    /// </summary>
    public required IOperationAdapterResolver AdapterResolver { get; init; }

    /// <summary>
    /// Gets the serializer used to convert typed models to internal payloads.
    /// </summary>
    public IOperationPayloadSerializer PayloadSerializer { get; init; } = new DefaultOperationPayloadSerializer();

    /// <summary>
    /// Gets the resolver used to resolve secret references during execution.
    /// </summary>
    public ISecretResolver SecretResolver { get; init; } = EmptySecretResolver.Instance;

    /// <summary>
    /// Gets the mapper used before and after adapter execution.
    /// </summary>
    public IOperationPayloadMapper Mapper { get; init; } = PassThroughOperationPayloadMapper.Instance;

    /// <summary>
    /// Gets the resolver used to dispatch mapping providers.
    /// </summary>
    public IOperationPayloadMapperResolver? MapperResolver { get; init; }

    /// <summary>
    /// Gets the validator used before and after adapter execution.
    /// </summary>
    public IOperationPayloadValidator Validator { get; init; } = PassThroughOperationPayloadValidator.Instance;

    /// <summary>
    /// Gets the resolver used to dispatch validation providers.
    /// </summary>
    public IOperationPayloadValidatorResolver? ValidatorResolver { get; init; }

    /// <summary>
    /// Gets the service used to redact diagnostics and payloads.
    /// </summary>
    public IRedactionService RedactionService { get; init; } = DefaultRedactionService.Instance;

    /// <summary>
    /// Gets the strategy used to calculate retry delays.
    /// </summary>
    public IRetryDelayStrategy RetryDelayStrategy { get; init; } = DefaultRetryDelayStrategy.Instance;

    /// <summary>
    /// Gets operation execution observers invoked outside dispatch behavior.
    /// </summary>
    public IReadOnlyCollection<IOperationExecutionObserver> Observers { get; init; } = [];
}
