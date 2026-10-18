using System.Text.Json.Nodes;

namespace Axolotl.Mesh;

/// <summary>
/// Carries the data required to map an operation payload.
/// </summary>
public sealed record OperationMappingRequest
{
    /// <summary>
    /// Gets the compiled operation being executed.
    /// </summary>
    public required CompiledOperation Operation { get; init; }

    /// <summary>
    /// Gets the per-call execution context.
    /// </summary>
    public OperationExecutionContext Context { get; init; } = new();

    /// <summary>
    /// Gets the mapping stage.
    /// </summary>
    public required OperationMappingStage Stage { get; init; }

    /// <summary>
    /// Gets the mapping reference associated with the stage.
    /// </summary>
    public OperationMappingReference? Mapping { get; init; }

    /// <summary>
    /// Gets the payload to map.
    /// </summary>
    public JsonNode? Payload { get; init; }

    /// <summary>
    /// Gets the original typed source model when one is available.
    /// </summary>
    public object? SourceModel { get; init; }
}

/// <summary>
/// Lists payload mapping stages.
/// </summary>
public enum OperationMappingStage
{
    /// <summary>
    /// Maps the caller input into an adapter request payload.
    /// </summary>
    Request,

    /// <summary>
    /// Maps the adapter response payload into a normalized output payload.
    /// </summary>
    Response
}
