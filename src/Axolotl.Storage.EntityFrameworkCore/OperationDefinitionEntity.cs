namespace Axolotl.Mesh.Storage.EntityFrameworkCore;

/// <summary>
/// Represents one persisted Axolotl operation definition.
/// </summary>
public sealed class OperationDefinitionEntity
{
    /// <summary>
    /// Gets or sets the generated persistent identifier.
    /// </summary>
    public OperationDefinitionId Id { get; set; }

    /// <summary>
    /// Gets or sets the logical key that identifies the single operation definition.
    /// </summary>
    public required string DefinitionKey { get; set; }

    /// <summary>
    /// Gets or sets the serialized format identifier.
    /// </summary>
    public required string Format { get; set; }

    /// <summary>
    /// Gets or sets the persisted definition content for one operation.
    /// </summary>
    public required string Content { get; set; }

    /// <summary>
    /// Gets or sets the monotonically increasing revision.
    /// </summary>
    public long Revision { get; set; }

    /// <summary>
    /// Gets or sets the UTC time at which the definition was last modified.
    /// </summary>
    public DateTimeOffset UpdatedAtUtc { get; set; }

    /// <summary>
    /// Gets or sets serialized metadata.
    /// </summary>
    public required string MetadataJson { get; set; }
}
