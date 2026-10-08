using Microsoft.Extensions.Configuration;

namespace Axolotl.Mesh.DependencyInjection;

/// <summary>
/// Default implementation of <see cref="IAxolotlOperationsBuilder"/>.
/// </summary>
public sealed class AxolotlOperationsBuilder : IAxolotlOperationsBuilder
{
    private readonly OperationProviderOptions options;

    /// <summary>
    /// Initializes a new instance of the <see cref="AxolotlOperationsBuilder"/> class.
    /// </summary>
    /// <param name="options">The operation provider options being configured.</param>
    public AxolotlOperationsBuilder(OperationProviderOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        this.options = options;
    }

    /// <inheritdoc />
    public IAxolotlOperationsBuilder FromYamlFiles(params string[] patterns)
    {
        ArgumentNullException.ThrowIfNull(patterns);

        foreach (var pattern in patterns.Where(pattern => !string.IsNullOrWhiteSpace(pattern)))
        {
            options.YamlFilePatterns.Add(pattern);
        }

        return this;
    }

    /// <inheritdoc />
    public IAxolotlOperationsBuilder FromConfiguration(IConfiguration configuration, string sectionPath)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(sectionPath);

        var section = configuration.GetSection(sectionPath);
        var yamlFiles = section.GetSection("YamlFiles");
        var patterns = yamlFiles.GetChildren()
            .Select(child => child.Value)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value!)
            .ToArray();

        if (patterns.Length > 0)
        {
            return FromYamlFiles(patterns);
        }

        if (!string.IsNullOrWhiteSpace(section.Value))
        {
            FromYamlFiles(section.Value);
        }

        return this;
    }
}
