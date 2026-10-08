using System.Text.Json.Nodes;

namespace Axolotl.Mesh;

public sealed record OperationExecutionResult
{
    public OperationExecutionStatus Status { get; init; }

    public JsonNode? Output { get; init; }

    public string? AdapterStatus { get; init; }

    public TimeSpan Duration { get; init; }

    public int RetryAttempts { get; init; }

    public OperationError? Error { get; init; }

    public OperationDiagnostic[] Diagnostics { get; init; } = [];
}

public enum OperationExecutionStatus
{
    Succeeded,
    Failed,
    ValidationFailed,
    MappingFailed,
    AdapterFailed,
    Cancelled
}

public sealed record OperationDiagnostic
{
    public required string Name { get; init; }

    public string? Message { get; init; }

    public Dictionary<string, string> Metadata { get; init; } = [];
}
