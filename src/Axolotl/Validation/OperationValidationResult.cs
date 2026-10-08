namespace Axolotl.Mesh;

/// <summary>
/// Represents the result of validating an operation payload.
/// </summary>
public sealed record OperationValidationResult
{
    /// <summary>
    /// Gets a value indicating whether validation succeeded.
    /// </summary>
    public bool Succeeded => Errors.Length == 0;

    /// <summary>
    /// Gets validation errors.
    /// </summary>
    public OperationError[] Errors { get; init; } = [];

    /// <summary>
    /// Gets a reusable successful validation result.
    /// </summary>
    public static OperationValidationResult Success { get; } = new();

    /// <summary>
    /// Creates a failed validation result.
    /// </summary>
    /// <param name="errors">The validation errors.</param>
    /// <returns>The failed validation result.</returns>
    public static OperationValidationResult Failure(params OperationError[] errors)
    {
        return new OperationValidationResult
        {
            Errors = errors
        };
    }
}
