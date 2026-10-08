using System.Text.Json.Nodes;

namespace Axolotl.Mesh;

/// <summary>
/// Represents the raw result returned by a protocol adapter before the operation output is normalized.
/// </summary>
public sealed record AdapterExecutionResult
{
    /// <summary>
    /// Gets a value indicating whether the adapter execution succeeded.
    /// </summary>
    public required bool Succeeded { get; init; }

    /// <summary>
    /// Gets the adapter-specific status value.
    /// </summary>
    public string? Status { get; init; }

    /// <summary>
    /// Gets the adapter response payload.
    /// </summary>
    public JsonNode? Payload { get; init; }

    /// <summary>
    /// Gets the operation error produced by the adapter, when execution failed.
    /// </summary>
    public OperationError? Error { get; init; }

    /// <summary>
    /// Gets redacted diagnostics produced by the adapter.
    /// </summary>
    public OperationDiagnostic[] Diagnostics { get; init; } = [];
}
