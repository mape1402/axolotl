namespace Axolotl.Mesh.Yaml;

/// <summary>
/// Loads operation versions from YAML authoring documents.
/// </summary>
public interface IOperationYamlLoader
{
    /// <summary>
    /// Loads an operation version from YAML text.
    /// </summary>
    /// <param name="yaml">The YAML document text.</param>
    /// <returns>The YAML load result.</returns>
    OperationYamlLoadResult Load(string yaml);
}
