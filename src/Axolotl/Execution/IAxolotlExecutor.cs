namespace Axolotl.Mesh;

/// <summary>
/// Executes Axolotl operations through the configured operation definitions and adapters.
/// </summary>
public interface IAxolotlExecutor
{
    /// <summary>
    /// Executes the operation associated with the request type.
    /// </summary>
    /// <param name="request">The operation request.</param>
    /// <param name="cancellationToken">A token used to cancel execution.</param>
    /// <returns>The normalized operation execution result.</returns>
    ValueTask<OperationExecutionResult> ExecuteAsync(
        IAxolotlRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes the operation associated with the request type and caller metadata.
    /// </summary>
    /// <typeparam name="TMetadata">The metadata model type.</typeparam>
    /// <param name="request">The operation request.</param>
    /// <param name="metadata">The caller metadata.</param>
    /// <param name="cancellationToken">A token used to cancel execution.</param>
    /// <returns>The normalized operation execution result.</returns>
    ValueTask<OperationExecutionResult> ExecuteAsync<TMetadata>(
        IAxolotlRequest request,
        TMetadata metadata,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes the operation associated with the request type and returns a typed result.
    /// </summary>
    /// <typeparam name="TResponse">The response model type.</typeparam>
    /// <param name="request">The operation request.</param>
    /// <param name="cancellationToken">A token used to cancel execution.</param>
    /// <returns>The typed operation execution result.</returns>
    ValueTask<OperationExecutionResult<TResponse>> ExecuteAsync<TResponse>(
        IAxolotlRequest<TResponse> request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes the operation associated with the request type and caller metadata, then returns a typed result.
    /// </summary>
    /// <typeparam name="TResponse">The response model type.</typeparam>
    /// <typeparam name="TMetadata">The metadata model type.</typeparam>
    /// <param name="request">The operation request.</param>
    /// <param name="metadata">The caller metadata.</param>
    /// <param name="cancellationToken">A token used to cancel execution.</param>
    /// <returns>The typed operation execution result.</returns>
    ValueTask<OperationExecutionResult<TResponse>> ExecuteAsync<TResponse, TMetadata>(
        IAxolotlRequest<TResponse> request,
        TMetadata metadata,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes an operation by name using a supplied payload.
    /// </summary>
    /// <param name="operationName">The operation name.</param>
    /// <param name="payload">The operation payload.</param>
    /// <param name="cancellationToken">A token used to cancel execution.</param>
    /// <returns>The normalized operation execution result.</returns>
    ValueTask<OperationExecutionResult> ExecuteAsync(
        string operationName,
        object? payload,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes an operation by name using a supplied payload and caller metadata.
    /// </summary>
    /// <param name="operationName">The operation name.</param>
    /// <param name="payload">The operation payload.</param>
    /// <param name="metadata">The caller metadata.</param>
    /// <param name="cancellationToken">A token used to cancel execution.</param>
    /// <returns>The normalized operation execution result.</returns>
    ValueTask<OperationExecutionResult> ExecuteAsync(
        string operationName,
        object? payload,
        object? metadata,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes an already prepared operation execution request.
    /// </summary>
    /// <param name="request">The execution request.</param>
    /// <returns>The normalized operation execution result.</returns>
    ValueTask<OperationExecutionResult> ExecuteAsync(OperationExecutionRequest request);
}
