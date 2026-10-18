using OctoMap;

namespace Axolotl.Mesh.OctoMap;

/// <summary>
/// Represents a strongly typed OctoMap operation mapping registration.
/// </summary>
/// <typeparam name="TSource">The expected source model type.</typeparam>
/// <typeparam name="TDestination">The destination model type.</typeparam>
public sealed class OctoMapOperationMapping<TSource, TDestination> : IOctoMapOperationMapping
{
    /// <summary>
    /// Initializes a new instance of the <see cref="OctoMapOperationMapping{TSource, TDestination}"/> class.
    /// </summary>
    /// <param name="id">The mapping identifier used by an operation definition.</param>
    public OctoMapOperationMapping(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        Id = id;
    }

    /// <inheritdoc />
    public string Id { get; }

    /// <inheritdoc />
    public object Map(IOctoMapper mapper, object source)
    {
        ArgumentNullException.ThrowIfNull(mapper);
        ArgumentNullException.ThrowIfNull(source);
        return mapper.Map<TSource, TDestination>((TSource)source)!;
    }
}
