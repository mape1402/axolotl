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

}
