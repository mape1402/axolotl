using Microsoft.EntityFrameworkCore;

namespace Axolotl.Mesh.Storage.EntityFrameworkCore;

/// <summary>
/// Base Entity Framework Core context that exposes persisted Axolotl operation definitions.
/// </summary>
public abstract class AxolotlOperationDbContext : DbContext
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AxolotlOperationDbContext"/> class.
    /// </summary>
    /// <param name="options">The context options configured by the consuming application.</param>
    protected AxolotlOperationDbContext(DbContextOptions options)
        : base(options)
    {
    }

    /// <summary>
    /// Gets persisted operation definitions.
    /// </summary>
    public DbSet<OperationDefinitionEntity> OperationDefinitions => Set<OperationDefinitionEntity>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<OperationDefinitionEntity>(entity =>
        {
            entity.ToTable("AxolotlOperationDefinitions");
            entity.HasKey(definition => definition.Id);
            entity.Property(definition => definition.Id).HasMaxLength(256);
            entity.Property(definition => definition.Format).HasMaxLength(64);
            entity.Property(definition => definition.Content).IsRequired();
            entity.Property(definition => definition.MetadataJson).IsRequired();
        });
    }
}
