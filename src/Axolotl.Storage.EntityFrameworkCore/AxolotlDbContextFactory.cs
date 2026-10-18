using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Axolotl.Mesh.Storage.EntityFrameworkCore;

/// <summary>
/// Creates isolated Axolotl contexts from the Entity Framework Core options registered for a host context.
/// </summary>
/// <typeparam name="THostDbContext">The host context that supplies provider configuration.</typeparam>
internal sealed class AxolotlDbContextFactory<THostDbContext> : IDbContextFactory<AxolotlDbContext>
    where THostDbContext : DbContext
{
    private readonly IServiceScopeFactory scopeFactory;
    private readonly AxolotlEntityFrameworkStorageOptions storageOptions;

    /// <summary>
    /// Initializes a new instance of the <see cref="AxolotlDbContextFactory{THostDbContext}"/> class.
    /// </summary>
    /// <param name="scopeFactory">The factory used to resolve host context options safely.</param>
    /// <param name="storageOptions">The Axolotl storage model configuration.</param>
    public AxolotlDbContextFactory(
        IServiceScopeFactory scopeFactory,
        AxolotlEntityFrameworkStorageOptions storageOptions)
    {
        this.scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        this.storageOptions = storageOptions ?? throw new ArgumentNullException(nameof(storageOptions));
    }

    /// <inheritdoc />
    public AxolotlDbContext CreateDbContext()
    {
        using var scope = scopeFactory.CreateScope();
        var hostOptions = scope.ServiceProvider.GetRequiredService<DbContextOptions<THostDbContext>>();
        var builder = new DbContextOptionsBuilder<AxolotlDbContext>();
        var infrastructure = (IDbContextOptionsBuilderInfrastructure)builder;
        foreach (var extension in ((IDbContextOptions)hostOptions).Extensions)
        {
            if (extension is not CoreOptionsExtension)
            {
                infrastructure.AddOrUpdateExtension(extension);
            }
        }

        return new AxolotlDbContext(builder.Options, storageOptions);
    }

    /// <inheritdoc />
    public Task<AxolotlDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(CreateDbContext());
    }
}
