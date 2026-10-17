namespace Axolotl.Mesh;

/// <summary>
/// Represents a structured operation error.
/// </summary>
public sealed record OperationError
{
    /// <summary>
    /// Gets the stable error code.
    /// </summary>
    public required OperationErrorCode Code { get; init; }

    /// <summary>
    /// Gets the error message.
    /// </summary>
    public required string Message { get; init; }

    /// <summary>
    /// Gets a value indicating whether the error is retryable.
    /// </summary>
    public bool Retryable { get; init; }

    /// <summary>
    /// Gets error metadata.
    /// </summary>
    public Dictionary<string, string> Metadata { get; init; } = [];

    /// <summary>
    /// Gets redacted diagnostics associated with the error.
    /// </summary>
    public OperationDiagnostic[] Diagnostics { get; init; } = [];
}

/// <summary>
/// Lists stable operation error codes.
/// </summary>
public enum OperationErrorCode
{
    /// <summary>
    /// Input or intermediate validation failed.
    /// </summary>
    ValidationFailed,

    /// <summary>
    /// Request or response mapping failed.
    /// </summary>
    MappingFailed,

    /// <summary>
    /// Secret resolution failed.
    /// </summary>
    SecretResolutionFailed,

    /// <summary>
    /// Adapter configuration is invalid.
    /// </summary>
    AdapterConfigurationInvalid,

    /// <summary>
    /// Adapter execution failed.
    /// </summary>
    AdapterExecutionFailed,

    /// <summary>
    /// Execution timed out.
    /// </summary>
    Timeout,

    /// <summary>
    /// Retry attempts were exhausted.
    /// </summary>
    RetryExhausted,

    /// <summary>
    /// Circuit breaker policy rejected execution.
    /// </summary>
    CircuitOpen,

    /// <summary>
    /// The adapter returned an unexpected status.
    /// </summary>
    UnexpectedStatusCode,

    /// <summary>
    /// Response parsing failed.
    /// </summary>
    ResponseParsingFailed,

    /// <summary>
    /// Output validation failed.
    /// </summary>
    OutputValidationFailed,

    /// <summary>
    /// A required capability is missing.
    /// </summary>
    CapabilityMissing,

    /// <summary>
    /// The requested operation could not be found.
    /// </summary>
    OperationNotFound
}
