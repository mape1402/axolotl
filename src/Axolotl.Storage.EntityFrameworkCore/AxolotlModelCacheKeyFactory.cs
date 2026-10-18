using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Axolotl.Mesh.Storage.EntityFrameworkCore;

/// <summary>
/// Separates cached Entity Framework Core models by Axolotl storage configuration.
/// </summary>
internal sealed class AxolotlModelCacheKeyFactory : IModelCacheKeyFactory
{
    /// <inheritdoc />
    public object Create(DbContext context, bool designTime)
    {
        ArgumentNullException.ThrowIfNull(context);
        var axolotlContext = context as AxolotlDbContext ??
            throw new InvalidOperationException("The Axolotl model cache key factory requires an AxolotlDbContext instance.");
        return (context.GetType(), axolotlContext.StorageOptions, designTime);
    }
}
