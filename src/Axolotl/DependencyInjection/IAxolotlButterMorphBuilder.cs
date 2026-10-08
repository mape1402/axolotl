using Microsoft.Extensions.DependencyInjection;

namespace Axolotl.Mesh.DependencyInjection;

/// <summary>
/// Configures ButterMorph-backed Axolotl mapper and validator bridges.
/// </summary>
public interface IAxolotlButterMorphBuilder
{
    /// <summary>
    /// Gets the service collection being configured.
    /// </summary>
    IServiceCollection Services { get; }

    /// <summary>
    /// Uses a mapper implementation that delegates mapping work to ButterMorph.
    /// </summary>
    /// <typeparam name="TMapper">The mapper implementation type.</typeparam>
    /// <returns>The same builder for chaining.</returns>
    IAxolotlButterMorphBuilder UseMapper<TMapper>()
        where TMapper : class, IOperationPayloadMapper;

    /// <summary>
    /// Uses a validator implementation that delegates validation work to ButterMorph.
    /// </summary>
    /// <typeparam name="TValidator">The validator implementation type.</typeparam>
    /// <returns>The same builder for chaining.</returns>
    IAxolotlButterMorphBuilder UseValidator<TValidator>()
        where TValidator : class, IOperationPayloadValidator;
}
