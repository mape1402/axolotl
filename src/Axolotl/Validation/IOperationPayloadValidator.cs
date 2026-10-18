namespace Axolotl.Mesh;

/// <summary>
/// Validates payloads before adapter execution and after response mapping.
/// </summary>
public interface IOperationPayloadValidator
{
    /// <summary>
    /// Gets the provider identifier resolved by the validation pipeline.
    /// </summary>
    string Provider => "default";

    /// <summary>
    /// Validates a payload for the requested validation target.
    /// </summary>
    /// <param name="request">The validation request.</param>
    /// <param name="cancellationToken">A token used to cancel validation.</param>
    /// <returns>The validation result.</returns>
    ValueTask<OperationValidationResult> ValidateAsync(
        OperationValidationRequest request,
        CancellationToken cancellationToken);
}
