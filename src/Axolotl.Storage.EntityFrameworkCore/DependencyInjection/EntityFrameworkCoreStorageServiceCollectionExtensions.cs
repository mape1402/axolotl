using Axolotl.Mesh.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Axolotl.Mesh.Storage.EntityFrameworkCore.DependencyInjection;

/// <summary>
/// Provides Entity Framework Core storage registration helpers for Axolotl.Mesh.
/// </summary>
public static class EntityFrameworkCoreStorageServiceCollectionExtensions
{
    /// <summary>
    /// Registers provider-neutral Entity Framework Core storage for raw operation definitions.
    /// </summary>
    /// <typeparam name="THostDbContext">The host context that supplies Entity Framework Core provider configuration.</typeparam>
    /// <param name="builder">The Axolotl builder.</param>
    /// <param name="configure">The optional Axolotl Entity Framework Core storage configuration.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IAxolotlBuilder UseEntityFrameworkStorage<THostDbContext>(
        this IAxolotlBuilder builder,
        Action<AxolotlEntityFrameworkStorageOptions>? configure = null)
        where THostDbContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (!builder.Services.Any(service => service.ServiceType == typeof(DbContextOptions<THostDbContext>)))
        {
            throw new InvalidOperationException(
                $"DbContext '{typeof(THostDbContext).Name}' must be registered before enabling Axolotl Entity Framework Core storage.");
        }

        var options = new AxolotlEntityFrameworkStorageOptions();
        configure?.Invoke(options);

        builder.UseOperationDefinitionStore<EntityFrameworkOperationDefinitionStore>();
        builder.Services.AddSingleton(options);
        builder.Services.AddSingleton<IDbContextFactory<AxolotlDbContext>, AxolotlDbContextFactory<THostDbContext>>();

        return builder;
    }

}
