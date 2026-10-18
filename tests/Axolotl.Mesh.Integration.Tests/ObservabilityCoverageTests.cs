using System.Diagnostics;
using Axolotl.Mesh;
using Axolotl.Mesh.Observability;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Axolotl.Mesh.Integration.Tests;

/// <summary>
/// Verifies OpenTelemetry-compatible observer behavior with and without active listeners.
/// </summary>
[TestClass]
public sealed class ObservabilityCoverageTests
{
    /// <summary>
    /// Verifies telemetry activities, success and failure states, cancellation, and disposal behavior.
    /// </summary>
    [TestMethod]
    public async Task TelemetryObserverHandlesListenerAndNoListenerPaths()
    {
        using var observer = new AxolotlExecutionTelemetryObserver();
        var operation = new CompiledOperation
        {
            OperationKey = "telemetry.operation",
            Version = "1.0.0",
            Kind = "test",
            AdapterConfiguration = new AdapterConfiguration { Kind = "test", Settings = new() },
            ExecutionPolicy = new ExecutionPolicy(),
            RedactionPolicy = new RedactionPolicy(),
            Checksum = "test"
        };

        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () => await observer.OnStartedAsync(
            new OperationExecutionStarted
            {
                Operation = operation,
                Context = new OperationExecutionContext { CorrelationId = "cancelled" }
            },
            cancellation.Token));

        var startedActivities = 0;
        using (var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Axolotl.Mesh",
            Sample = static (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            SampleUsingParentId = static (ref ActivityCreationOptions<string> _) => ActivitySamplingResult.AllData,
            ActivityStarted = _ => startedActivities++
        })
        {
            ActivitySource.AddActivityListener(listener);
            var successContext = new OperationExecutionContext { CorrelationId = "success" };
            await observer.OnStartedAsync(new OperationExecutionStarted
            {
                Operation = operation,
                Context = successContext
            }, CancellationToken.None);

            Assert.AreEqual(1, startedActivities);
            await observer.OnCompletedAsync(new OperationExecutionCompleted
            {
                Operation = operation,
                Context = successContext,
                Result = new OperationExecutionResult
                {
                    Status = OperationExecutionStatus.Succeeded,
                    AdapterStatus = "ok",
                    Duration = TimeSpan.FromMilliseconds(1)
                }
            }, CancellationToken.None);

            var failureContext = new OperationExecutionContext { CorrelationId = "failure" };
            await observer.OnStartedAsync(new OperationExecutionStarted
            {
                Operation = operation,
                Context = failureContext
            }, CancellationToken.None);
            Assert.AreEqual(2, startedActivities);
            await observer.OnCompletedAsync(new OperationExecutionCompleted
            {
                Operation = operation,
                Context = failureContext,
                Result = new OperationExecutionResult
                {
                    Status = OperationExecutionStatus.AdapterFailed,
                    AdapterStatus = "failed",
                    Duration = TimeSpan.FromMilliseconds(1),
                    RetryAttempts = 1,
                    Error = new OperationError
                    {
                        Code = OperationErrorCode.AdapterExecutionFailed,
                        Message = "Failed"
                    }
                }
            }, CancellationToken.None);

            using var pendingObserver = new AxolotlExecutionTelemetryObserver();
            await pendingObserver.OnStartedAsync(new OperationExecutionStarted
            {
                Operation = operation,
                Context = new OperationExecutionContext { CorrelationId = "pending" }
            }, CancellationToken.None);
            pendingObserver.Dispose();
        }

        await observer.OnCompletedAsync(new OperationExecutionCompleted
        {
            Operation = operation,
            Context = new OperationExecutionContext { CorrelationId = "not-started" },
            Result = new OperationExecutionResult { Status = OperationExecutionStatus.Succeeded }
        }, CancellationToken.None);

        await observer.OnStartedAsync(new OperationExecutionStarted
        {
            Operation = operation,
            Context = new OperationExecutionContext { CorrelationId = "without-listener" }
        }, CancellationToken.None);
    }
}
