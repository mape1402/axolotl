using Crabalidator.DependencyInjection;

namespace Axolotl.Mesh.Crabalidator;

/// <summary>
/// Collects Crabalidator-backed code-first operation validation registrations.
/// </summary>
public sealed class CrabalidatorOperationValidationBuilder : ICrabalidatorOperationValidationBuilder
{
    private readonly List<ICrabalidatorOperationValidation> validations = [];

    /// <summary>
    /// Gets the Crabalidator registration callbacks.
    /// </summary>
    public List<Action<CrabalidatorRegistrationBuilder>> Configuration { get; } = [];

    /// <summary>
    /// Gets the typed operation validation registrations.
    /// </summary>
    public IReadOnlyCollection<ICrabalidatorOperationValidation> Validations => validations;

    /// <inheritdoc />
    public ICrabalidatorOperationValidationBuilder Configure(Action<CrabalidatorRegistrationBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        Configuration.Add(configure);
        return this;
    }

    /// <inheritdoc />
    public ICrabalidatorOperationValidationBuilder Validate<TModel>(string id)
    {
        validations.Add(new CrabalidatorOperationValidation<TModel>(id));
        return this;
    }
}
