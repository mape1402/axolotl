using Axolotl.Mesh.Yaml;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Axolotl.Mesh.DependencyInjection;

/// <summary>
/// Provides YAML operation source registration helpers for Axolotl.Mesh.
/// </summary>
public static class YamlServiceCollectionExtensions
{
    /// <summary>
    /// Registers YAML as the operation definition source.
    /// </summary>
    /// <param name="builder">The Axolotl builder.</param>
    /// <param name="configureYaml">The YAML source configuration callback.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IAxolotlBuilder UseYamlOperations(
        this IAxolotlBuilder builder,
        Action<IAxolotlYamlOperationsBuilder> configureYaml)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configureYaml);

        var options = GetOrAddOptions(builder.Services);
        builder.Services.TryAddSingleton<IOperationYamlLoader, OperationYamlLoader>();
        configureYaml(new AxolotlYamlOperationsBuilder(options));

        return builder.UseOperationProvider<YamlOperationProvider>();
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
