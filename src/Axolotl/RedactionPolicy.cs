namespace Axolotl.Mesh;

/// <summary>
/// Describes values that must be redacted from diagnostics and logs.
/// </summary>
public sealed record RedactionPolicy
{
    /// <summary>
    /// Gets header names that must be redacted.
    /// </summary>
    public string[] Headers { get; init; } = [];

    /// <summary>
    /// Gets body paths that must be redacted.
    /// </summary>
    public string[] BodyPaths { get; init; } = [];
}
