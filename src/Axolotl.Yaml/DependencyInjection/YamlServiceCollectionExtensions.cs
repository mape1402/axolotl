using Axolotl.Mesh.Yaml;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Axolotl.Mesh.DependencyInjection;

/// <summary>
/// Provides YAML operation definition registration helpers for Axolotl.Mesh.
/// </summary>
public static class YamlServiceCollectionExtensions
{
    /// <summary>
    /// Registers YAML as an operation definition format.
    /// </summary>
    /// <param name="builder">The Axolotl builder.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IAxolotlBuilder UseYamlDefinitions(this IAxolotlBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton<IOperationYamlLoader, OperationYamlLoader>();
        return builder.UseOperationDefinitionDecoder<YamlOperationDefinitionDecoder>();
    }

    /// <summary>
    /// Registers YAML as an operation definition format and configures legacy YAML file options.
    /// </summary>
    /// <param name="builder">The Axolotl builder.</param>
    /// <param name="configureYaml">The legacy YAML file configuration callback.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IAxolotlBuilder UseYamlOperations(
        this IAxolotlBuilder builder,
        Action<IAxolotlYamlOperationsBuilder> configureYaml)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configureYaml);

        var options = GetOrAddOptions(builder.Services);
        configureYaml(new AxolotlYamlOperationsBuilder(options));
        return builder.UseYamlDefinitions();
    }

    private static YamlOperationProviderOptions GetOrAddOptions(IServiceCollection services)
    {
        var options = services
            .Where(service => service.ServiceType == typeof(YamlOperationProviderOptions) &&
                service.ImplementationInstance is YamlOperationProviderOptions)
            .Select(service => (YamlOperationProviderOptions)service.ImplementationInstance!)
            .LastOrDefault();

        if (options is not null)
        {
            return options;
        }

        options = new YamlOperationProviderOptions();
        services.AddSingleton(options);
        return options;
    }
}
