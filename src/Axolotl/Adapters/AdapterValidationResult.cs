namespace Axolotl.Mesh;

public sealed record AdapterValidationResult
{
    public bool Succeeded => Errors.Length == 0;

    public OperationError[] Errors { get; init; } = [];

    public static AdapterValidationResult Success { get; } = new();

    public static AdapterValidationResult Failure(params OperationError[] errors)
    {
        return new AdapterValidationResult
        {
            Errors = errors
        };
    }
}
