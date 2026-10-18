namespace Axolotl.Mesh;

/// <summary>
/// Describes an optional filter applied while reading persisted operation definitions.
/// </summary>
public sealed record OperationDefinitionFilter
{
    /// <summary>
    /// Gets the optional operation key filter.
    /// </summary>
    public string? OperationKey { get; init; }

    /// <summary>
    /// Gets the optional operation version filter.
    /// </summary>
    public string? Version { get; init; }
}
