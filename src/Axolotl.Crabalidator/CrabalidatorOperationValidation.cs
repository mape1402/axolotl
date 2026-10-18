using Crabalidator;

namespace Axolotl.Mesh.Crabalidator;

/// <summary>
/// Represents a strongly typed Crabalidator operation validation registration.
/// </summary>
/// <typeparam name="TModel">The model type validated by the registration.</typeparam>
public sealed class CrabalidatorOperationValidation<TModel> : ICrabalidatorOperationValidation
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CrabalidatorOperationValidation{TModel}"/> class.
    /// </summary>
    /// <param name="id">The validation identifier used by an operation definition.</param>
    public CrabalidatorOperationValidation(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        Id = id;
    }

    /// <inheritdoc />
    public string Id { get; }

    /// <inheritdoc />
    public ValueTask<ValidationResult> ValidateAsync(
        ICrabalidator validator,
        object source,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(source);
        return validator.ValidateAsync((TModel)source, cancellationToken);
    }
}
