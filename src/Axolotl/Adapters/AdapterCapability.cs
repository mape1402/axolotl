namespace Axolotl.Mesh;

public sealed record AdapterCapability
{
    public required string Name { get; init; }

    public string? Version { get; init; }
}
