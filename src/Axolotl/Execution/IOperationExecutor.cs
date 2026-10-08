namespace Axolotl.Mesh;

/// <summary>
/// Executes compiled operations in-process through protocol adapters.
/// </summary>
public interface IOperationExecutor
{
    /// <summary>
    /// Executes a compiled operation.
    /// </summary>
    /// <param name="request">The execution request.</param>
    /// <returns>The normalized operation execution result.</returns>
    ValueTask<OperationExecutionResult> ExecuteAsync(OperationExecutionRequest request);
}
