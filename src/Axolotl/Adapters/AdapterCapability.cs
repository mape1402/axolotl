namespace Axolotl.Mesh;

/// <summary>
/// Describes an adapter capability required or provided by an execution component.
/// </summary>
public sealed record AdapterCapability
{
    /// <summary>
    /// Gets the capability name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the optional capability version.
    /// </summary>
    public string? Version { get; init; }
}
