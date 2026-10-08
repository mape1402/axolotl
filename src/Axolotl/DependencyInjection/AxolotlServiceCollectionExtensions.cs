using Axolotl.Mesh.Http;
using Axolotl.Mesh.Yaml;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Axolotl.Mesh.DependencyInjection;

/// <summary>
/// Provides dependency injection registration helpers for Axolotl.Mesh.
/// </summary>
public static class AxolotlServiceCollectionExtensions
{
    /// <summary>
    /// Registers the core Axolotl.Mesh services.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same service collection for chaining.</returns>
    public static IServiceCollection AddAxolotlMesh(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<IOperationCompiler, DefaultOperationCompiler>();
        services.TryAddSingleton<IOperationYamlLoader, OperationYamlLoader>();
        services.TryAddSingleton<ISecretResolver, EmptySecretResolver>();
        services.TryAddSingleton<IOperationPayloadMapper, PassThroughOperationPayloadMapper>();
        services.TryAddSingleton<IOperationPayloadValidator, PassThroughOperationPayloadValidator>();
        services.TryAddSingleton<IRedactionService, DefaultRedactionService>();
        services.TryAddSingleton<IRetryDelayStrategy, DefaultRetryDelayStrategy>();
        services.TryAddSingleton<IOperationAdapterResolver, OperationAdapterRegistry>();
        services.TryAddSingleton(CreateOperationExecutorOptions);
        services.TryAddSingleton<IOperationExecutor, DefaultOperationExecutor>();

        return services;
    }

    /// <summary>
    /// Registers the built-in HTTP operation adapter using a named <see cref="HttpClient"/>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="httpClientName">The HTTP client name used to create adapter clients.</param>
    /// <returns>The same service collection for chaining.</returns>
    public static IServiceCollection AddAxolotlHttpAdapter(
        this IServiceCollection services,
        string httpClientName = HttpAdapterConfiguration.AdapterKind)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(httpClientName);

        services.AddHttpClient<IAxolotlOperationAdapter, HttpOperationAdapter>(httpClientName);

        return services;
    }

    private static OperationExecutorOptions CreateOperationExecutorOptions(IServiceProvider serviceProvider)
    {
        return new OperationExecutorOptions
        {
            AdapterResolver = serviceProvider.GetRequiredService<IOperationAdapterResolver>(),
            SecretResolver = serviceProvider.GetRequiredService<ISecretResolver>(),
            Mapper = serviceProvider.GetRequiredService<IOperationPayloadMapper>(),
            Validator = serviceProvider.GetRequiredService<IOperationPayloadValidator>(),
            RedactionService = serviceProvider.GetRequiredService<IRedactionService>(),
            RetryDelayStrategy = serviceProvider.GetRequiredService<IRetryDelayStrategy>()
        };
    }
}
