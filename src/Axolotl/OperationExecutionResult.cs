using System.Text.Json.Nodes;

namespace Axolotl.Mesh;

/// <summary>
/// Represents the normalized result of operation execution.
/// </summary>
public sealed record OperationExecutionResult
{
    /// <summary>
    /// Gets the execution status.
    /// </summary>
    public OperationExecutionStatus Status { get; init; }

    /// <summary>
    /// Gets the normalized output payload.
    /// </summary>
    public JsonNode? Output { get; init; }

    /// <summary>
    /// Gets the adapter-specific status.
    /// </summary>
    public string? AdapterStatus { get; init; }

    /// <summary>
    /// Gets the execution duration.
    /// </summary>
    public TimeSpan Duration { get; init; }

    /// <summary>
    /// Gets the number of retry attempts.
    /// </summary>
    public int RetryAttempts { get; init; }

    /// <summary>
    /// Gets the execution error, when execution failed.
    /// </summary>
    public OperationError? Error { get; init; }

    /// <summary>
    /// Gets redacted execution diagnostics.
    /// </summary>
    public OperationDiagnostic[] Diagnostics { get; init; } = [];
}

/// <summary>
/// Represents the normalized result of operation execution with a typed output model.
/// </summary>
/// <typeparam name="TOutput">The output model type.</typeparam>
public sealed record OperationExecutionResult<TOutput>
{
    /// <summary>
    /// Gets the execution status.
    /// </summary>
    public OperationExecutionStatus Status { get; init; }

    /// <summary>
    /// Gets the typed output model.
    /// </summary>
    public TOutput? Output { get; init; }

    /// <summary>
    /// Gets the raw normalized output payload.
    /// </summary>
    public JsonNode? RawOutput { get; init; }

    /// <summary>
    /// Gets the adapter-specific status.
    /// </summary>
    public string? AdapterStatus { get; init; }

    /// <summary>
    /// Gets the execution duration.
    /// </summary>
    public TimeSpan Duration { get; init; }

    /// <summary>
    /// Gets the number of retry attempts.
    /// </summary>
    public int RetryAttempts { get; init; }

    /// <summary>
    /// Gets the execution error, when execution failed.
    /// </summary>
    public OperationError? Error { get; init; }

    /// <summary>
    /// Gets redacted execution diagnostics.
    /// </summary>
    public OperationDiagnostic[] Diagnostics { get; init; } = [];
}

/// <summary>
/// Lists normalized operation execution statuses.
/// </summary>
public enum OperationExecutionStatus
{
    /// <summary>
    /// Execution succeeded.
    /// </summary>
    Succeeded,

    /// <summary>
    /// Execution failed.
    /// </summary>
    Failed,

    /// <summary>
    /// Input or output validation failed.
    /// </summary>
    ValidationFailed,

    /// <summary>
    /// Request or response mapping failed.
    /// </summary>
    MappingFailed,

    /// <summary>
    /// Adapter execution failed.
    /// </summary>
    AdapterFailed,

    /// <summary>
    /// Execution was cancelled.
    /// </summary>
    Cancelled
}

/// <summary>
/// Describes a redacted diagnostic emitted during operation execution.
/// </summary>
public sealed record OperationDiagnostic
{
    /// <summary>
    /// Gets the diagnostic name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the diagnostic message.
    /// </summary>
    public string? Message { get; init; }

    /// <summary>
    /// Gets diagnostic metadata.
    /// </summary>
    public Dictionary<string, string> Metadata { get; init; } = [];
}
