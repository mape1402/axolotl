using OctoMap;

namespace Axolotl.Mesh.OctoMap;

/// <summary>
/// Represents a strongly typed OctoMap operation mapping registration.
/// </summary>
public interface IOctoMapOperationMapping
{
    /// <summary>
    /// Gets the mapping identifier used by an operation definition.
    /// </summary>
    string Id { get; }

    /// <summary>
    /// Maps a source model through OctoMap.
    /// </summary>
    /// <param name="mapper">The scoped OctoMap mapper.</param>
    /// <param name="source">The typed source model.</param>
    /// <returns>The mapped destination model.</returns>
    object Map(IOctoMapper mapper, object source);
}
