using Axolotl.Mesh.DependencyInjection;

namespace Axolotl.Mesh.Storage.EntityFrameworkCore.DependencyInjection;

/// <summary>
/// Provides Entity Framework Core storage registration helpers for Axolotl.Mesh.
/// </summary>
public static class EntityFrameworkCoreStorageServiceCollectionExtensions
{
    /// <summary>
    /// Registers Entity Framework Core storage for raw operation definitions.
    /// </summary>
    /// <typeparam name="TDbContext">The application-defined Axolotl database context type.</typeparam>
    /// <param name="builder">The Axolotl builder.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IAxolotlBuilder UseEntityFrameworkCoreStorage<TDbContext>(this IAxolotlBuilder builder)
        where TDbContext : AxolotlOperationDbContext
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.UseOperationDefinitionStore<EntityFrameworkOperationDefinitionStore<TDbContext>>();
    }
}
