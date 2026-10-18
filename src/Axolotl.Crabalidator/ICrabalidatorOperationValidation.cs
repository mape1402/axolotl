using Crabalidator;

namespace Axolotl.Mesh.Crabalidator;

/// <summary>
/// Represents a strongly typed Crabalidator operation validation registration.
/// </summary>
public interface ICrabalidatorOperationValidation
{
    /// <summary>
    /// Gets the validation identifier used by an operation definition.
    /// </summary>
    string Id { get; }

    /// <summary>
    /// Validates a source model through Crabalidator.
    /// </summary>
    /// <param name="validator">The Crabalidator service.</param>
    /// <param name="source">The typed source model.</param>
    /// <param name="cancellationToken">A token used to cancel validation.</param>
    /// <returns>The Crabalidator validation result.</returns>
    ValueTask<ValidationResult> ValidateAsync(
        ICrabalidator validator,
        object source,
        CancellationToken cancellationToken);
}
