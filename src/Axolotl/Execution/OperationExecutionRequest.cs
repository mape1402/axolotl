using System.Text.Json.Nodes;

namespace Axolotl.Mesh;

/// <summary>
/// Carries the data required to execute a compiled operation.
/// </summary>
public sealed record OperationExecutionRequest
{
    /// <summary>
    /// Gets the compiled operation to execute.
    /// </summary>
    public required CompiledOperation Operation { get; init; }

    /// <summary>
    /// Gets the input payload supplied by the caller.
    /// </summary>
    public JsonNode? Input { get; init; }

    /// <summary>
    /// Gets the original typed input model when execution started through the proxy API.
    /// </summary>
    public object? InputModel { get; init; }

    /// <summary>
    /// Gets the per-call execution context.
    /// </summary>
    public OperationExecutionContext Context { get; init; } = new();

    /// <summary>
    /// Gets the cancellation token for this execution request.
    /// </summary>
    public CancellationToken CancellationToken { get; init; }
}
