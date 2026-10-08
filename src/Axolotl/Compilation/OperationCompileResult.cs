namespace Axolotl.Mesh;

public sealed record OperationCompileResult
{
    public bool Succeeded => Errors.Length == 0;

    public CompiledOperation? Operation { get; init; }

    public OperationError[] Errors { get; init; } = [];

    public static OperationCompileResult Success(CompiledOperation operation)
    {
        return new OperationCompileResult
        {
            Operation = operation
        };
    }

    public static OperationCompileResult Failure(params OperationError[] errors)
    {
        return new OperationCompileResult
        {
            Errors = errors
        };
    }
}
