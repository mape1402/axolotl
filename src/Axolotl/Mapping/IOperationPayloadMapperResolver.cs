namespace Axolotl.Mesh;

/// <summary>
/// Resolves and executes mapping providers for operation pipeline stages.
/// </summary>
public interface IOperationPayloadMapperResolver
{
    /// <summary>
    /// Maps an operation payload through the configured mapping provider.
    /// </summary>
    /// <param name="request">The mapping request.</param>
    /// <param name="cancellationToken">A token used to cancel mapping.</param>
    /// <returns>The mapping result.</returns>
    ValueTask<OperationMappingResult> MapAsync(
        OperationMappingRequest request,
        CancellationToken cancellationToken);
}
