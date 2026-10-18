using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Axolotl.Mesh.Storage.EntityFrameworkCore;

/// <summary>
/// Provides the Entity Framework Core context used to persist Axolotl operation definitions.
/// </summary>
public class AxolotlDbContext : DbContext
{
    private readonly AxolotlEntityFrameworkStorageOptions storageOptions;

    /// <summary>
    /// Initializes a new instance of the <see cref="AxolotlDbContext"/> class.
    /// </summary>
    /// <param name="options">The configured Entity Framework Core options.</param>
    /// <param name="storageOptions">The Axolotl storage model configuration.</param>
    public AxolotlDbContext(
        DbContextOptions options,
        AxolotlEntityFrameworkStorageOptions storageOptions)
        : base(options)
    {
        this.storageOptions = storageOptions ?? throw new ArgumentNullException(nameof(storageOptions));
    }

    /// <summary>
    /// Gets the persisted operation definitions.
    /// </summary>
    public DbSet<OperationDefinitionEntity> OperationDefinitions => Set<OperationDefinitionEntity>();

    internal AxolotlEntityFrameworkStorageOptions StorageOptions => storageOptions;

    /// <inheritdoc />
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);
        optionsBuilder.ReplaceService<IModelCacheKeyFactory, AxolotlModelCacheKeyFactory>();
        base.OnConfiguring(optionsBuilder);
    }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<OperationDefinitionEntity>(entity =>
        {
            entity.HasKey(definition => definition.Id);
            entity.Property(definition => definition.Id)
                .HasConversion(storageOptions.IdFactory.CreateConverter())
                .ValueGeneratedNever();
            entity.Property(definition => definition.DefinitionKey).IsRequired();
            entity.Property(definition => definition.Format).IsRequired();
            entity.Property(definition => definition.Content).IsRequired();
            entity.Property(definition => definition.MetadataJson).IsRequired();
            entity.Property(definition => definition.Revision).IsConcurrencyToken();
            entity.HasIndex(definition => definition.DefinitionKey).IsUnique();

            storageOptions.ApplyEntityConfiguration(entity);
        });
    }
}
