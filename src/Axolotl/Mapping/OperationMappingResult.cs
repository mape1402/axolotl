using System.Text.Json.Nodes;

namespace Axolotl.Mesh;

/// <summary>
/// Represents the result of mapping an operation payload.
/// </summary>
public sealed record OperationMappingResult
{
    /// <summary>
    /// Gets a value indicating whether mapping succeeded.
    /// </summary>
    public bool Succeeded => Error is null;

    /// <summary>
    /// Gets the mapped payload.
    /// </summary>
    public JsonNode? Payload { get; init; }

    /// <summary>
    /// Gets the mapping error when mapping failed.
    /// </summary>
    public OperationError? Error { get; init; }

    /// <summary>
    /// Creates a successful mapping result.
    /// </summary>
    /// <param name="payload">The mapped payload.</param>
    /// <returns>The successful mapping result.</returns>
    public static OperationMappingResult Success(JsonNode? payload)
    {
        return new OperationMappingResult
        {
            Payload = payload
        };
    }

    /// <summary>
    /// Creates a failed mapping result.
    /// </summary>
    /// <param name="error">The mapping error.</param>
    /// <returns>The failed mapping result.</returns>
    public static OperationMappingResult Failure(OperationError error)
    {
        ArgumentNullException.ThrowIfNull(error);

        return new OperationMappingResult
        {
            Error = error
        };
    }
}
