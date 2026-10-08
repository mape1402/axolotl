namespace Axolotl.Mesh;

public sealed record ExecutionPolicy
{
    public int? TimeoutMs { get; init; }

    public RetryPolicy Retry { get; init; } = new();

    public CircuitBreakerPolicy CircuitBreaker { get; init; } = new();
}

public sealed record RetryPolicy
{
    public int Attempts { get; init; }

    public RetryBackoffStrategy Strategy { get; init; } = RetryBackoffStrategy.None;

    public int? InitialDelayMs { get; init; }

    public int? MaxDelayMs { get; init; }

    public double? JitterRatio { get; init; }
}

public enum RetryBackoffStrategy
{
    None,
    Fixed,
    Linear,
    Exponential
}

public sealed record CircuitBreakerPolicy
{
    public bool Enabled { get; init; }

    public double? FailureThreshold { get; init; }

    public int? MinimumThroughput { get; init; }

    public int? BreakDurationMs { get; init; }
}
