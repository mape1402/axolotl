using System.Text.Json.Nodes;

namespace Axolotl.Mesh;

public sealed record AdapterExecutionResult
{
    public required bool Succeeded { get; init; }

    public string? Status { get; init; }

    public JsonNode? Payload { get; init; }

    public OperationError? Error { get; init; }

    public OperationDiagnostic[] Diagnostics { get; init; } = [];
}
