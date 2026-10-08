namespace Axolotl.Mesh;

/// <summary>
/// Represents the result of validating a compiled operation against an adapter.
/// </summary>
public sealed record AdapterValidationResult
{
    /// <summary>
    /// Gets a value indicating whether validation completed without errors.
    /// </summary>
    public bool Succeeded => Errors.Length == 0;

    /// <summary>
    /// Gets validation errors reported by the adapter.
    /// </summary>
    public OperationError[] Errors { get; init; } = [];

    /// <summary>
    /// Gets a reusable successful validation result.
    /// </summary>
    public static AdapterValidationResult Success { get; } = new();

    /// <summary>
    /// Creates a failed validation result from the supplied errors.
    /// </summary>
    /// <param name="errors">The validation errors.</param>
    /// <returns>A failed adapter validation result.</returns>
    public static AdapterValidationResult Failure(params OperationError[] errors)
    {
        return new AdapterValidationResult
        {
            Errors = errors
        };
    }
}
