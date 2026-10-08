using System.Text.Json.Nodes;

namespace Axolotl.Mesh;

public sealed record AdapterExecutionRequest
{
    public required CompiledOperation Operation { get; init; }

    public OperationExecutionContext Context { get; init; } = new();

    public JsonNode? Payload { get; init; }

    public Dictionary<string, string> ResolvedSecrets { get; init; } = [];
}
