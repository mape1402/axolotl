namespace Axolotl.Mesh;

/// <summary>
/// Describes a completed operation execution without exposing payloads or secrets.
/// </summary>
public sealed record OperationExecutionCompleted
{
    /// <summary>
    /// Gets the compiled operation that was executed.
    /// </summary>
    public required CompiledOperation Operation { get; init; }

    /// <summary>
    /// Gets the per-call execution context.
    /// </summary>
    public required OperationExecutionContext Context { get; init; }

    /// <summary>
    /// Gets the normalized execution result.
    /// </summary>
    public required OperationExecutionResult Result { get; init; }
}
