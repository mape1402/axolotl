namespace Axolotl.Mesh;

/// <summary>
/// Resolves and executes validation providers for operation pipeline targets.
/// </summary>
public interface IOperationPayloadValidatorResolver
{
    /// <summary>
    /// Validates an operation payload through configured validation providers.
    /// </summary>
    /// <param name="request">The validation request.</param>
    /// <param name="cancellationToken">A token used to cancel validation.</param>
    /// <returns>The validation result.</returns>
    ValueTask<OperationValidationResult> ValidateAsync(
        OperationValidationRequest request,
        CancellationToken cancellationToken);
}
