namespace Axolotl.Mesh;

/// <summary>
/// Configures operation sources used by <see cref="IOperationProvider"/>.
/// </summary>
public sealed class OperationProviderOptions
{
    /// <summary>
    /// Gets YAML file patterns used to load operations.
    /// </summary>
    public List<string> YamlFilePatterns { get; } = [];
}
