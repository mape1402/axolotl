namespace Axolotl.Mesh;

/// <summary>
/// Describes the stable identity and metadata for a logical operation.
/// </summary>
public sealed record OperationDefinition
{
    /// <summary>
    /// Gets the stable operation key.
    /// </summary>
    public required string Key { get; init; }

    /// <summary>
    /// Gets the display name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the optional operation description.
    /// </summary>
    public string? Description { get; init; }

    /// <summary>
    /// Gets the adapter kind used by the operation.
    /// </summary>
    public required string Kind { get; init; }

    /// <summary>
    /// Gets the owning team, service, or application.
    /// </summary>
    public string? Owner { get; init; }

    /// <summary>
    /// Gets tags associated with the operation.
    /// </summary>
    public string[] Tags { get; init; } = [];

    /// <summary>
    /// Gets the current operation version.
    /// </summary>
    public string? CurrentVersion { get; init; }

    /// <summary>
    /// Gets the operation definition status.
    /// </summary>
    public OperationDefinitionStatus Status { get; init; } = OperationDefinitionStatus.Draft;

    /// <summary>
    /// Gets operation definition metadata.
    /// </summary>
    public Dictionary<string, string> Metadata { get; init; } = [];
}

/// <summary>
/// Lists statuses for operation definitions.
/// </summary>
public enum OperationDefinitionStatus
{
    /// <summary>
    /// The operation definition is being drafted.
    /// </summary>
    Draft,

    /// <summary>
    /// The operation definition is ready for use.
    /// </summary>
    Ready,

    /// <summary>
    /// The operation definition is deprecated.
    /// </summary>
    Deprecated,

    /// <summary>
    /// The operation definition is archived.
    /// </summary>
    Archived
}
