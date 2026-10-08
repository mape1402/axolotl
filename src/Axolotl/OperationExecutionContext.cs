namespace Axolotl.Mesh;

/// <summary>
/// Carries per-call context for operation execution.
/// </summary>
public sealed record OperationExecutionContext
{
    /// <summary>
    /// Gets the correlation identifier.
    /// </summary>
    public string? CorrelationId { get; init; }

    /// <summary>
    /// Gets the causation identifier.
    /// </summary>
    public string? CausationId { get; init; }

    /// <summary>
    /// Gets the idempotency key supplied by the caller.
    /// </summary>
    public string? IdempotencyKey { get; init; }

    /// <summary>
    /// Gets caller-supplied execution metadata.
    /// </summary>
    public Dictionary<string, string> Metadata { get; init; } = [];
}
