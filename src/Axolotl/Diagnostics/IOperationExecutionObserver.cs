namespace Axolotl.Mesh;

/// <summary>
/// Observes operation execution lifecycle events without participating in dispatch behavior.
/// </summary>
public interface IOperationExecutionObserver
{
    /// <summary>
    /// Observes the start of an operation execution.
    /// </summary>
    /// <param name="execution">The started execution details.</param>
    /// <param name="cancellationToken">A token used to cancel observation.</param>
    /// <returns>A task that completes when observation has completed.</returns>
    ValueTask OnStartedAsync(
        OperationExecutionStarted execution,
        CancellationToken cancellationToken);

    /// <summary>
    /// Observes the completion of an operation execution.
    /// </summary>
    /// <param name="execution">The completed execution details.</param>
    /// <param name="cancellationToken">A token used to cancel observation.</param>
    /// <returns>A task that completes when observation has completed.</returns>
    ValueTask OnCompletedAsync(
        OperationExecutionCompleted execution,
        CancellationToken cancellationToken);
}
