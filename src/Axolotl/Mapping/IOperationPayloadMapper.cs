namespace Axolotl.Mesh;

/// <summary>
/// Maps payloads before adapter execution and after adapter execution.
/// </summary>
public interface IOperationPayloadMapper
{
    /// <summary>
    /// Maps a payload for the requested execution stage.
    /// </summary>
    /// <param name="request">The mapping request.</param>
    /// <param name="cancellationToken">A token used to cancel mapping.</param>
    /// <returns>The mapping result.</returns>
    ValueTask<OperationMappingResult> MapAsync(
        OperationMappingRequest request,
        CancellationToken cancellationToken);
}
