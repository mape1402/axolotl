using Crabalidator.DependencyInjection;

namespace Axolotl.Mesh.Crabalidator;

/// <summary>
/// Configures Crabalidator-backed code-first operation validations.
/// </summary>
public interface ICrabalidatorOperationValidationBuilder
{
    /// <summary>
    /// Configures Crabalidator validator registrations.
    /// </summary>
    /// <param name="configure">The Crabalidator registration callback.</param>
    /// <returns>The same builder for chaining.</returns>
    ICrabalidatorOperationValidationBuilder Configure(Action<CrabalidatorRegistrationBuilder> configure);

    /// <summary>
    /// Registers a typed operation validation.
    /// </summary>
    /// <typeparam name="TModel">The model type validated by the registration.</typeparam>
    /// <param name="id">The validation identifier used by an operation definition.</param>
    /// <returns>The same builder for chaining.</returns>
    ICrabalidatorOperationValidationBuilder Validate<TModel>(string id);
}
