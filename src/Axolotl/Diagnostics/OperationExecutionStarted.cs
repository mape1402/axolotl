namespace Axolotl.Mesh;

/// <summary>
/// Describes an operation execution that has started.
/// </summary>
public sealed record OperationExecutionStarted
{
    /// <summary>
    /// Gets the compiled operation being executed.
    /// </summary>
    public required CompiledOperation Operation { get; init; }

    /// <summary>
    /// Gets the per-call execution context.
    /// </summary>
    public required OperationExecutionContext Context { get; init; }
}
