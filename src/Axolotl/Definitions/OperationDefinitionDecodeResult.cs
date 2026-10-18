namespace Axolotl.Mesh;

/// <summary>
/// Represents the result of decoding a stored operation definition.
/// </summary>
public sealed record OperationDefinitionDecodeResult
{
    /// <summary>
    /// Gets a value indicating whether decoding completed without errors.
    /// </summary>
    public bool Succeeded => Errors.Length == 0;

    /// <summary>
    /// Gets the decoded operation version when decoding succeeds.
    /// </summary>
    public OperationVersion? OperationVersion { get; init; }

    /// <summary>
    /// Gets decoding errors.
    /// </summary>
    public OperationError[] Errors { get; init; } = [];

    /// <summary>
    /// Creates a successful decoding result.
    /// </summary>
    /// <param name="operationVersion">The decoded operation version.</param>
    /// <returns>A successful decoding result.</returns>
    public static OperationDefinitionDecodeResult Success(OperationVersion operationVersion)
    {
        ArgumentNullException.ThrowIfNull(operationVersion);
        return new OperationDefinitionDecodeResult { OperationVersion = operationVersion };
    }

    /// <summary>
    /// Creates a failed decoding result.
    /// </summary>
    /// <param name="errors">The decoding errors.</param>
    /// <returns>A failed decoding result.</returns>
    public static OperationDefinitionDecodeResult Failure(params OperationError[] errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        return new OperationDefinitionDecodeResult { Errors = errors };
    }
}
