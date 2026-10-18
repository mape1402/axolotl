using System.Text.Json.Nodes;

namespace Axolotl.Mesh.WebUI;

/// <summary>
/// Represents an operation test request accepted by the Axolotl WebUI API.
/// </summary>
public sealed record WebUiOperationTestRequest
{
    /// <summary>
    /// Gets the operation key to execute.
    /// </summary>
    public required string OperationKey { get; init; }

    /// <summary>
    /// Gets the JSON payload provided to the operation.
    /// </summary>
    public JsonNode? Payload { get; init; }

    /// <summary>
    /// Gets optional JSON metadata provided to the operation.
    /// </summary>
    public JsonNode? Metadata { get; init; }
}
