using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Axolotl.Mesh.Observability;

/// <summary>
/// Publishes operation execution traces and metrics using .NET diagnostics primitives.
/// </summary>
public sealed class AxolotlExecutionTelemetryObserver : IOperationExecutionObserver, IDisposable
{
    private static readonly ActivitySource ActivitySource = new("Axolotl.Mesh");
    private static readonly Meter Meter = new("Axolotl.Mesh");
    private static readonly Counter<long> Executions = Meter.CreateCounter<long>("axolotl.executions");
    private static readonly Counter<long> Failures = Meter.CreateCounter<long>("axolotl.execution.failures");
    private static readonly Histogram<double> Duration = Meter.CreateHistogram<double>("axolotl.execution.duration", "ms");

    private readonly ConcurrentDictionary<string, Activity?> activities = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public ValueTask OnStartedAsync(
        OperationExecutionStarted execution,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);
        cancellationToken.ThrowIfCancellationRequested();

        var activity = ActivitySource.StartActivity("axolotl.execute", ActivityKind.Client);
        activity?.SetTag("axolotl.operation.key", execution.Operation.OperationKey);
        activity?.SetTag("axolotl.operation.version", execution.Operation.Version);
        activity?.SetTag("axolotl.adapter.kind", execution.Operation.Kind);
        activities[execution.Context.CorrelationId ?? string.Empty] = activity;
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask OnCompletedAsync(
        OperationExecutionCompleted execution,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execution);

        var tags = new TagList
        {
            { "axolotl.operation.key", execution.Operation.OperationKey },
            { "axolotl.adapter.kind", execution.Operation.Kind },
            { "axolotl.status", execution.Result.Status.ToString() }
        };
        Executions.Add(1, tags);
        Duration.Record(execution.Result.Duration.TotalMilliseconds, tags);
        if (execution.Result.Status != OperationExecutionStatus.Succeeded)
        {
            Failures.Add(1, tags);
        }

        if (activities.TryRemove(execution.Context.CorrelationId ?? string.Empty, out var activity))
        {
            activity?.SetTag("axolotl.status", execution.Result.Status.ToString());
            activity?.SetTag("axolotl.retry.count", execution.Result.RetryAttempts);
            activity?.SetTag("axolotl.adapter.status", execution.Result.AdapterStatus);
            activity?.SetStatus(
                execution.Result.Status == OperationExecutionStatus.Succeeded
                    ? ActivityStatusCode.Ok
                    : ActivityStatusCode.Error,
                execution.Result.Error?.Code.ToString());
            activity?.Dispose();
        }

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var activity in activities.Values)
        {
            activity?.Dispose();
        }

        activities.Clear();
    }
}
