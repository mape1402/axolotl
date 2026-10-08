namespace Axolotl.Mesh;

/// <summary>
/// Describes execution policies applied around adapter execution.
/// </summary>
public sealed record ExecutionPolicy
{
    /// <summary>
    /// Gets the optional timeout in milliseconds.
    /// </summary>
    public int? TimeoutMs { get; init; }

    /// <summary>
    /// Gets retry behavior for the operation.
    /// </summary>
    public RetryPolicy Retry { get; init; } = new();

    /// <summary>
    /// Gets circuit breaker behavior for the operation.
    /// </summary>
    public CircuitBreakerPolicy CircuitBreaker { get; init; } = new();
}

/// <summary>
/// Describes retry behavior for operation execution.
/// </summary>
public sealed record RetryPolicy
{
    /// <summary>
    /// Gets the number of retry attempts.
    /// </summary>
    public int Attempts { get; init; }

    /// <summary>
    /// Gets the retry backoff strategy.
    /// </summary>
    public RetryBackoffStrategy Strategy { get; init; } = RetryBackoffStrategy.None;

    /// <summary>
    /// Gets the initial retry delay in milliseconds.
    /// </summary>
    public int? InitialDelayMs { get; init; }

    /// <summary>
    /// Gets the maximum retry delay in milliseconds.
    /// </summary>
    public int? MaxDelayMs { get; init; }

    /// <summary>
    /// Gets the jitter ratio applied to retry delays.
    /// </summary>
    public double? JitterRatio { get; init; }
}

/// <summary>
/// Lists supported retry backoff strategies.
/// </summary>
public enum RetryBackoffStrategy
{
    /// <summary>
    /// No retry backoff is applied.
    /// </summary>
    None,

    /// <summary>
    /// Retries use the same delay between attempts.
    /// </summary>
    Fixed,

    /// <summary>
    /// Retries increase delay linearly.
    /// </summary>
    Linear,

    /// <summary>
    /// Retries increase delay exponentially.
    /// </summary>
    Exponential
}

/// <summary>
/// Describes circuit breaker behavior for operation execution.
/// </summary>
public sealed record CircuitBreakerPolicy
{
    /// <summary>
    /// Gets a value indicating whether circuit breaker behavior is enabled.
    /// </summary>
    public bool Enabled { get; init; }

    /// <summary>
    /// Gets the failure threshold that opens the circuit.
    /// </summary>
    public double? FailureThreshold { get; init; }

    /// <summary>
    /// Gets the minimum throughput required before evaluating failures.
    /// </summary>
    public int? MinimumThroughput { get; init; }

    /// <summary>
    /// Gets the duration in milliseconds that the circuit remains open.
    /// </summary>
    public int? BreakDurationMs { get; init; }
}
