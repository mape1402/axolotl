namespace Axolotl.Mesh;

/// <summary>
/// Calculates the delay before a retry attempt.
/// </summary>
public interface IRetryDelayStrategy
{
    /// <summary>
    /// Gets the delay before the next retry attempt.
    /// </summary>
    /// <param name="policy">The retry policy.</param>
    /// <param name="retryAttempt">The one-based retry attempt number.</param>
    /// <returns>The delay to apply before the retry attempt.</returns>
    TimeSpan GetDelay(RetryPolicy policy, int retryAttempt);
}

/// <summary>
/// Calculates delays from the built-in retry policy model.
/// </summary>
public sealed class DefaultRetryDelayStrategy : IRetryDelayStrategy
{
    /// <summary>
    /// Gets the shared default retry delay strategy.
    /// </summary>
    public static DefaultRetryDelayStrategy Instance { get; } = new();

    /// <inheritdoc />
    public TimeSpan GetDelay(RetryPolicy policy, int retryAttempt)
    {
        ArgumentNullException.ThrowIfNull(policy);

        if (retryAttempt <= 0 || policy.Strategy == RetryBackoffStrategy.None)
        {
            return TimeSpan.Zero;
        }

        var initialDelay = Math.Max(0, policy.InitialDelayMs ?? 0);
        var delay = policy.Strategy switch
        {
            RetryBackoffStrategy.Fixed => initialDelay,
            RetryBackoffStrategy.Linear => initialDelay * retryAttempt,
            RetryBackoffStrategy.Exponential => initialDelay * (int)Math.Pow(2, retryAttempt - 1),
            _ => 0
        };

        if (policy.MaxDelayMs is { } maxDelay)
        {
            delay = Math.Min(delay, Math.Max(0, maxDelay));
        }

        if (policy.JitterRatio is > 0)
        {
            var ratio = Math.Clamp(policy.JitterRatio.Value, 0, 1);
            var factor = 1 + ((Random.Shared.NextDouble() * 2) - 1) * ratio;
            delay = (int)Math.Max(0, delay * factor);
        }

        return TimeSpan.FromMilliseconds(delay);
    }
}
