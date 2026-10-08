using Microsoft.Extensions.Configuration;

namespace Axolotl.Mesh.DependencyInjection;

/// <summary>
/// Configures operation sources for the Axolotl operation provider.
/// </summary>
public interface IAxolotlOperationsBuilder
{
    /// <summary>
    /// Adds YAML operation files.
    /// </summary>
    /// <param name="patterns">The file patterns relative to the application output path, or absolute file patterns.</param>
    /// <returns>The same builder for chaining.</returns>
    IAxolotlOperationsBuilder FromYamlFiles(params string[] patterns);

    /// <summary>
    /// Adds YAML operation files from a configuration section.
    /// </summary>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="sectionPath">The section containing a <c>YamlFiles</c> array or a single string value.</param>
    /// <returns>The same builder for chaining.</returns>
    IAxolotlOperationsBuilder FromConfiguration(IConfiguration configuration, string sectionPath);
}
