namespace Axolotl.Mesh;

/// <summary>
/// Validates payloads by accepting them unchanged.
/// </summary>
public sealed class PassThroughOperationPayloadValidator : IOperationPayloadValidator
{
    /// <summary>
    /// Gets the shared pass-through validator instance.
    /// </summary>
    public static PassThroughOperationPayloadValidator Instance { get; } = new();

    /// <inheritdoc />
    public ValueTask<OperationValidationResult> ValidateAsync(
        OperationValidationRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return ValueTask.FromResult(OperationValidationResult.Success);
    }
}
