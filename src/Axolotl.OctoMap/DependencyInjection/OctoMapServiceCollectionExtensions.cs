using Axolotl.Mesh.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using OctoMap;

namespace Axolotl.Mesh.OctoMap.DependencyInjection;

/// <summary>
/// Provides OctoMap registration helpers for Axolotl.Mesh.
/// </summary>
public static class OctoMapServiceCollectionExtensions
{
    /// <summary>
    /// Registers OctoMap and typed operation mapping registrations.
    /// </summary>
    /// <param name="builder">The Axolotl builder.</param>
    /// <param name="configure">The OctoMap operation mapping configuration callback.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IAxolotlBuilder UseOctoMap(
        this IAxolotlBuilder builder,
        Action<IOctoMapOperationMappingBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        var mappingBuilder = new OctoMapOperationMappingBuilder();
        configure(mappingBuilder);
        builder.Services.AddOctoMap(registration =>
        {
            foreach (var configureRegistration in mappingBuilder.Configuration)
            {
                configureRegistration(registration);
            }
        });
        foreach (var mapping in mappingBuilder.Mappings)
        {
            builder.Services.AddSingleton(mapping);
            builder.Services.AddSingleton<IOctoMapOperationMapping>(mapping);
        }

        return builder.UseMappingProvider<OctoMapOperationPayloadMapper>();
    }
}
