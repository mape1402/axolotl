namespace Axolotl.Mesh;

/// <summary>
/// Represents the result of compiling an operation version.
/// </summary>
public sealed record OperationCompileResult
{
    /// <summary>
    /// Gets a value indicating whether compilation completed without errors.
    /// </summary>
    public bool Succeeded => Errors.Length == 0;

    /// <summary>
    /// Gets the compiled operation when compilation succeeds.
    /// </summary>
    public CompiledOperation? Operation { get; init; }

    /// <summary>
    /// Gets compilation errors.
    /// </summary>
    public OperationError[] Errors { get; init; } = [];

    /// <summary>
    /// Creates a successful compilation result.
    /// </summary>
    /// <param name="operation">The compiled operation.</param>
    /// <returns>A successful compilation result.</returns>
    public static OperationCompileResult Success(CompiledOperation operation)
    {
        return new OperationCompileResult
        {
            Operation = operation
        };
    }

    /// <summary>
    /// Creates a failed compilation result.
    /// </summary>
    /// <param name="errors">The compilation errors.</param>
    /// <returns>A failed compilation result.</returns>
    public static OperationCompileResult Failure(params OperationError[] errors)
    {
        return new OperationCompileResult
        {
            Errors = errors
        };
    }
}
