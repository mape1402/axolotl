namespace Axolotl.Mesh;

public sealed record OperationError
{
    public required OperationErrorCode Code { get; init; }

    public required string Message { get; init; }

    public bool Retryable { get; init; }

    public Dictionary<string, string> Metadata { get; init; } = [];

    public OperationDiagnostic[] Diagnostics { get; init; } = [];
}

public enum OperationErrorCode
{
    ValidationFailed,
    MappingFailed,
    SecretResolutionFailed,
    AdapterConfigurationInvalid,
    AdapterExecutionFailed,
    Timeout,
    RetryExhausted,
    CircuitOpen,
    UnexpectedStatusCode,
    ResponseParsingFailed,
    OutputValidationFailed,
    CapabilityMissing
}
