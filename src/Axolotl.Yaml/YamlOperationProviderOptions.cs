namespace Axolotl.Mesh.Yaml;

/// <summary>
/// Configures YAML files used as an operation definition source.
/// </summary>
public sealed class YamlOperationProviderOptions
{
    /// <summary>
    /// Gets file patterns relative to the application output path, or absolute file patterns.
    /// </summary>
    public List<string> FilePatterns { get; } = [];
}
