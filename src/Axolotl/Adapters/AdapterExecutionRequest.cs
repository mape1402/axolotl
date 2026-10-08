using System.Text.Json.Nodes;

namespace Axolotl.Mesh;

/// <summary>
/// Carries the data an adapter needs to execute a compiled operation.
/// </summary>
public sealed record AdapterExecutionRequest
{
    /// <summary>
    /// Gets the compiled operation being executed.
    /// </summary>
    public required CompiledOperation Operation { get; init; }

    /// <summary>
    /// Gets the per-call execution context supplied by the caller.
    /// </summary>
    public OperationExecutionContext Context { get; init; } = new();

    /// <summary>
    /// Gets the adapter request payload after mapping.
    /// </summary>
    public JsonNode? Payload { get; init; }

    /// <summary>
    /// Gets the secret values resolved for this adapter execution.
    /// </summary>
    public Dictionary<string, string> ResolvedSecrets { get; init; } = [];
}
