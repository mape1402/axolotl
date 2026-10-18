using Axolotl.Mesh.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace Axolotl.Mesh.Observability.DependencyInjection;

/// <summary>
/// Provides observability registration helpers for Axolotl.Mesh.
/// </summary>
public static class ObservabilityServiceCollectionExtensions
{
    /// <summary>
    /// Registers .NET diagnostics tracing and metrics for operation executions.
    /// </summary>
    /// <param name="builder">The Axolotl builder.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IAxolotlBuilder UseObservability(this IAxolotlBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddSingleton<AxolotlExecutionTelemetryObserver>();
        builder.Services.AddSingleton<IOperationExecutionObserver>(serviceProvider =>
            serviceProvider.GetRequiredService<AxolotlExecutionTelemetryObserver>());
        return builder;
    }
}
