using Microsoft.Extensions.Configuration;

namespace Axolotl.Mesh.DependencyInjection;

/// <summary>
/// Configures YAML operation definition sources.
/// </summary>
public interface IAxolotlYamlOperationsBuilder
{
    /// <summary>
    /// Adds YAML file patterns relative to the application output path, or absolute file patterns.
    /// </summary>
    /// <param name="patterns">The YAML file patterns.</param>
    /// <returns>The same builder for chaining.</returns>
    IAxolotlYamlOperationsBuilder FromYamlFiles(params string[] patterns);

    /// <summary>
    /// Adds YAML file patterns from a configuration section.
    /// </summary>
    /// <param name="configuration">The application configuration source.</param>
    /// <param name="sectionPath">The section containing a <c>YamlFiles</c> array or a single string value.</param>
    /// <returns>The same builder for chaining.</returns>
    IAxolotlYamlOperationsBuilder FromConfiguration(IConfiguration configuration, string sectionPath);
}
