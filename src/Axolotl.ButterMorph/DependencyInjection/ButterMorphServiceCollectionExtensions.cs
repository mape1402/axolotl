using Axolotl.Mesh.DependencyInjection;
using ButterMorph.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace Axolotl.Mesh.ButterMorph.DependencyInjection;

/// <summary>
/// Provides ButterMorph pipeline registration helpers for Axolotl.Mesh.
/// </summary>
public static class ButterMorphServiceCollectionExtensions
{
    /// <summary>
    /// Registers ButterMorph mapping and validation providers.
    /// </summary>
    /// <param name="builder">The Axolotl builder.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IAxolotlBuilder UseButterMorph(this IAxolotlBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddButterMorph();
        return builder
            .UseMappingProvider<ButterMorphOperationPayloadMapper>()
            .UseValidationProvider<ButterMorphOperationPayloadValidator>();
    }
}
