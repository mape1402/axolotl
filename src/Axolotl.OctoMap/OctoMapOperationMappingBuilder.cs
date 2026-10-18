using OctoMap;

namespace Axolotl.Mesh.OctoMap;

/// <summary>
/// Collects OctoMap-backed code-first operation mapping registrations.
/// </summary>
public sealed class OctoMapOperationMappingBuilder : IOctoMapOperationMappingBuilder
{
    private readonly List<IOctoMapOperationMapping> mappings = [];

    /// <summary>
    /// Gets the OctoMap registration callbacks.
    /// </summary>
    public List<Action<IOctoMapRegistrationBuilder>> Configuration { get; } = [];

    /// <summary>
    /// Gets the typed operation mapping registrations.
    /// </summary>
    public IReadOnlyCollection<IOctoMapOperationMapping> Mappings => mappings;

    /// <inheritdoc />
    public IOctoMapOperationMappingBuilder Configure(Action<IOctoMapRegistrationBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        Configuration.Add(configure);
        return this;
    }

    /// <inheritdoc />
    public IOctoMapOperationMappingBuilder Map<TSource, TDestination>(string id)
    {
        mappings.Add(new OctoMapOperationMapping<TSource, TDestination>(id));
        return this;
    }
}
