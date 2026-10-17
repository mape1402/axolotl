using Axolotl.Mesh.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Axolotl.Mesh.DependencyInjection;

/// <summary>
/// Provides Microsoft configuration integration for Axolotl.Mesh.
/// </summary>
public static class ConfigurationServiceCollectionExtensions
{
    /// <summary>
    /// Registers an <see cref="ISecretResolver"/> that resolves configuration and environment references.
    /// </summary>
    /// <param name="builder">The Axolotl builder.</param>
    /// <param name="configuration">The application configuration source.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IAxolotlBuilder UseConfiguration(
        this IAxolotlBuilder builder,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configuration);

        builder.Services.Replace(ServiceDescriptor.Singleton<ISecretResolver>(
            new DefaultSecretResolver(configuration)));

        return builder;
    }
}
