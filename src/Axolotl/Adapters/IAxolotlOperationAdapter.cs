namespace Axolotl.Mesh;

/// <summary>
/// Defines the contract implemented by protocol adapters that validate and execute compiled operations.
/// </summary>
public interface IAxolotlOperationAdapter
{
    /// <summary>
    /// Gets the adapter kind handled by this adapter.
    /// </summary>
    string Kind { get; }

    /// <summary>
    /// Validates that a compiled operation can be executed by this adapter.
    /// </summary>
    /// <param name="operation">The compiled operation to validate.</param>
    /// <param name="cancellationToken">A token used to cancel validation.</param>
    /// <returns>The adapter validation result.</returns>
    ValueTask<AdapterValidationResult> ValidateAsync(
        CompiledOperation operation,
        CancellationToken cancellationToken);

    /// <summary>
    /// Executes a compiled operation through this adapter.
    /// </summary>
    /// <param name="request">The adapter execution request.</param>
    /// <param name="cancellationToken">A token used to cancel execution.</param>
    /// <returns>The adapter execution result.</returns>
    ValueTask<AdapterExecutionResult> ExecuteAsync(
        AdapterExecutionRequest request,
        CancellationToken cancellationToken);
}
