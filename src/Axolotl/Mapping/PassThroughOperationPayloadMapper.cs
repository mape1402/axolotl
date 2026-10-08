namespace Axolotl.Mesh;

/// <summary>
/// Maps payloads by returning them unchanged.
/// </summary>
public sealed class PassThroughOperationPayloadMapper : IOperationPayloadMapper
{
    /// <summary>
    /// Gets the shared pass-through mapper instance.
    /// </summary>
    public static PassThroughOperationPayloadMapper Instance { get; } = new();

    /// <inheritdoc />
    public ValueTask<OperationMappingResult> MapAsync(
        OperationMappingRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return ValueTask.FromResult(OperationMappingResult.Success(request.Payload?.DeepClone()));
    }
}
