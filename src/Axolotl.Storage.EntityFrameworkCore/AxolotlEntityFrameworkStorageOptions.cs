using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Axolotl.Mesh.Storage.EntityFrameworkCore;

/// <summary>
/// Captures provider-neutral Entity Framework Core storage configuration for Axolotl definitions.
/// </summary>
public sealed class AxolotlEntityFrameworkStorageOptions
{
    private readonly List<Action<EntityTypeBuilder<OperationDefinitionEntity>>> entityConfigurations = [];

    /// <summary>
    /// Gets the factory used to generate and persist definition identifiers.
    /// </summary>
    public IOperationDefinitionIdFactory IdFactory { get; private set; } = new UlidBinaryOperationDefinitionIdFactory();

    /// <summary>
    /// Configures the persistent operation definition entity.
    /// </summary>
    /// <param name="configure">The Entity Framework Core entity configuration callback.</param>
    /// <returns>The same options instance for chaining.</returns>
    public AxolotlEntityFrameworkStorageOptions Entity(
        Action<EntityTypeBuilder<OperationDefinitionEntity>> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        entityConfigurations.Add(configure);
        return this;
    }

    /// <summary>
    /// Changes the factory used to generate and persist definition identifiers.
    /// </summary>
    /// <typeparam name="TFactory">The identifier factory type.</typeparam>
    /// <returns>The same options instance for chaining.</returns>
    public AxolotlEntityFrameworkStorageOptions UseIdFactory<TFactory>()
        where TFactory : class, IOperationDefinitionIdFactory, new()
    {
        return UseIdFactory(new TFactory());
    }

    /// <summary>
    /// Changes the factory used to generate and persist definition identifiers.
    /// </summary>
    /// <param name="factory">The identifier factory instance.</param>
    /// <returns>The same options instance for chaining.</returns>
    public AxolotlEntityFrameworkStorageOptions UseIdFactory(IOperationDefinitionIdFactory factory)
    {
        IdFactory = factory ?? throw new ArgumentNullException(nameof(factory));
        return this;
    }

    internal void ApplyEntityConfiguration(EntityTypeBuilder<OperationDefinitionEntity> entity)
    {
        foreach (var configure in entityConfigurations)
        {
            configure(entity);
        }
    }
}
