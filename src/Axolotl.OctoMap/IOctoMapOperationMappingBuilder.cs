using OctoMap;

namespace Axolotl.Mesh.OctoMap;

/// <summary>
/// Configures OctoMap-backed code-first operation mappings.
/// </summary>
public interface IOctoMapOperationMappingBuilder
{
    /// <summary>
    /// Configures OctoMap profiles and map discovery.
    /// </summary>
    /// <param name="configure">The OctoMap registration callback.</param>
    /// <returns>The same builder for chaining.</returns>
    IOctoMapOperationMappingBuilder Configure(Action<IOctoMapRegistrationBuilder> configure);

    /// <summary>
    /// Registers a typed operation mapping.
    /// </summary>
    /// <typeparam name="TSource">The source model type.</typeparam>
    /// <typeparam name="TDestination">The destination model type.</typeparam>
    /// <param name="id">The mapping identifier used by an operation definition.</param>
    /// <returns>The same builder for chaining.</returns>
    IOctoMapOperationMappingBuilder Map<TSource, TDestination>(string id);
}
