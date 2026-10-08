namespace Axolotl.Mesh;

public sealed record OperationDefinition
{
    public required string Key { get; init; }

    public required string Name { get; init; }

    public string? Description { get; init; }

    public required string Kind { get; init; }

    public string? Owner { get; init; }

    public string[] Tags { get; init; } = [];

    public string? CurrentVersion { get; init; }

    public OperationDefinitionStatus Status { get; init; } = OperationDefinitionStatus.Draft;

    public Dictionary<string, string> Metadata { get; init; } = [];
}

public enum OperationDefinitionStatus
{
    Draft,
    Ready,
    Deprecated,
    Archived
}
