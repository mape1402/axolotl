namespace Axolotl.Mesh.Management;

/// <summary>
/// Represents a management-safe summary of a stored operation definition.
/// </summary>
public sealed record OperationDefinitionSummary
{
    /// <summary>
    /// Gets the storage-specific identifier.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Gets the serialized format identifier.
    /// </summary>
    public required string Format { get; init; }

    /// <summary>
    /// Gets the decoded operation key when the definition is valid.
    /// </summary>
    public string? OperationKey { get; init; }

    /// <summary>
    /// Gets the decoded operation version when the definition is valid.
    /// </summary>
    public string? Version { get; init; }

    /// <summary>
    /// Gets the decoded adapter kind when the definition is valid.
    /// </summary>
    public string? Kind { get; init; }

    /// <summary>
    /// Gets a value indicating whether the definition decodes and compiles successfully.
    /// </summary>
    public bool IsValid { get; init; }

    /// <summary>
    /// Gets validation errors for an invalid definition.
    /// </summary>
    public OperationError[] Errors { get; init; } = [];

    /// <summary>
    /// Gets the persisted revision.
    /// </summary>
    public long Revision { get; init; }

    /// <summary>
    /// Gets the last persisted UTC update time.
    /// </summary>
    public DateTimeOffset UpdatedAtUtc { get; init; }
}
