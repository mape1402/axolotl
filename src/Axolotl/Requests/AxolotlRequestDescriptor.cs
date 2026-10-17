namespace Axolotl.Mesh;

/// <summary>
/// Describes the operation binding discovered for a code-first request model.
/// </summary>
public sealed record AxolotlRequestDescriptor
{
    /// <summary>
    /// Gets the request model type.
    /// </summary>
    public required Type RequestType { get; init; }

    /// <summary>
    /// Gets the optional response model type.
    /// </summary>
    public Type? ResponseType { get; init; }

    /// <summary>
    /// Gets the operation name.
    /// </summary>
    public required string OperationName { get; init; }

    /// <summary>
    /// Gets the optional operation version.
    /// </summary>
    public string? Version { get; init; }
}
