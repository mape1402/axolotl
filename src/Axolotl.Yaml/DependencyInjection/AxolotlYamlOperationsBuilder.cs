using Axolotl.Mesh.Yaml;
using Microsoft.Extensions.Configuration;

namespace Axolotl.Mesh.DependencyInjection;

/// <summary>
/// Default implementation of <see cref="IAxolotlYamlOperationsBuilder"/>.
/// </summary>
public sealed class AxolotlYamlOperationsBuilder : IAxolotlYamlOperationsBuilder
{
    private readonly YamlOperationProviderOptions options;

    /// <summary>
    /// Initializes a new instance of the <see cref="AxolotlYamlOperationsBuilder"/> class.
    /// </summary>
    /// <param name="options">The YAML operation source options being configured.</param>
    public AxolotlYamlOperationsBuilder(YamlOperationProviderOptions options)
    {
        this.options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <inheritdoc />
    public IAxolotlYamlOperationsBuilder FromYamlFiles(params string[] patterns)
    {
        ArgumentNullException.ThrowIfNull(patterns);

        foreach (var pattern in patterns.Where(pattern => !string.IsNullOrWhiteSpace(pattern)))
        {
            options.FilePatterns.Add(pattern);
        }

        return this;
    }

    /// <inheritdoc />
    public IAxolotlYamlOperationsBuilder FromConfiguration(IConfiguration configuration, string sectionPath)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(sectionPath);

        var section = configuration.GetSection(sectionPath);
        var values = section.GetSection("YamlFiles")
            .GetChildren()
            .Select(child => child.Value)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value!)
            .ToArray();

        if (values.Length > 0)
        {
            return FromYamlFiles(values);
        }

        return string.IsNullOrWhiteSpace(section.Value)
            ? this
            : FromYamlFiles(section.Value);
    }
}
