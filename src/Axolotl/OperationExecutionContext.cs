namespace Axolotl.Mesh;

public sealed record OperationExecutionContext
{
    public string? CorrelationId { get; init; }

    public string? CausationId { get; init; }

    public string? IdempotencyKey { get; init; }

    public Dictionary<string, string> Metadata { get; init; } = [];
}
