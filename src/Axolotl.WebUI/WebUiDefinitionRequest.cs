namespace Axolotl.Mesh.WebUI;

/// <summary>
/// Represents a definition save request accepted by the Axolotl WebUI API.
/// </summary>
public sealed record WebUiDefinitionRequest
{
    /// <summary>
    /// Gets the serialized format identifier.
    /// </summary>
    public required string Format { get; init; }

    /// <summary>
    /// Gets the raw definition content.
    /// </summary>
    public required string Content { get; init; }

    /// <summary>
    /// Gets optional storage metadata.
    /// </summary>
    public Dictionary<string, string> Metadata { get; init; } = [];
}
