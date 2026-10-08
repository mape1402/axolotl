using System.Text.Json.Nodes;

namespace Axolotl.Mesh;

public sealed record OperationContractReference
{
    public required string Id { get; init; }

    public string? Version { get; init; }

    public JsonObject? Snapshot { get; init; }
}

public sealed record OperationMappingReference
{
    public required string Id { get; init; }

    public string? Version { get; init; }

    public JsonObject? Snapshot { get; init; }
}

public sealed record OperationValidationReference
{
    public required string Id { get; init; }

    public string? Version { get; init; }

    public string? Target { get; init; }

    public JsonObject? Snapshot { get; init; }
}
