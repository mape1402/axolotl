using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Axolotl.Mesh.DependencyInjection;

/// <summary>
/// Provides dependency injection registration helpers for the Axolotl kernel.
/// </summary>
public static class AxolotlServiceCollectionExtensions
{
    /// <summary>
    /// Registers the core Axolotl engine and returns the composition builder.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The builder used to attach Axolotl modules.</returns>
    public static IAxolotlBuilder AddAxolotl(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        RegisterCoreServices(services);

        return new AxolotlBuilder(services);
    }

    /// <summary>
    /// Configures assemblies scanned for code-first request bindings.
    /// </summary>
    /// <param name="builder">The Axolotl builder.</param>
    /// <param name="configureRequests">The request binding configuration callback.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IAxolotlBuilder UseRequests(
        this IAxolotlBuilder builder,
        Action<IAxolotlRequestsBuilder> configureRequests)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configureRequests);

        configureRequests(new AxolotlRequestsBuilder(GetOrAddRequestRegistryOptions(builder.Services)));

        return builder;
    }

    /// <summary>
    /// Replaces the operation provider used by the Axolotl engine.
    /// </summary>
    /// <typeparam name="TProvider">The operation provider implementation.</typeparam>
    /// <param name="builder">The Axolotl builder.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IAxolotlBuilder UseOperationProvider<TProvider>(this IAxolotlBuilder builder)
        where TProvider : class, IOperationProvider
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.RemoveAll<IOperationProvider>();
        builder.Services.AddSingleton<TProvider>();
        builder.Services.AddSingleton<IOperationProvider>(serviceProvider =>
            serviceProvider.GetRequiredService<TProvider>());

        return builder;
    }

    private static void RegisterCoreServices(IServiceCollection services)
    {
        services.TryAddSingleton<IOperationCompiler, DefaultOperationCompiler>();
        services.TryAddSingleton<ISecretResolver>(EmptySecretResolver.Instance);
        services.TryAddSingleton<IOperationPayloadSerializer, DefaultOperationPayloadSerializer>();
        services.TryAddSingleton<IOperationPayloadMapper, PassThroughOperationPayloadMapper>();
        services.TryAddSingleton<IOperationPayloadValidator, PassThroughOperationPayloadValidator>();
        services.TryAddSingleton<IOperationTemplateRenderer, DefaultOperationTemplateRenderer>();
        services.TryAddSingleton<IRedactionService, DefaultRedactionService>();
        services.TryAddSingleton<IRetryDelayStrategy, DefaultRetryDelayStrategy>();
        services.TryAddSingleton<IOperationAdapterResolver, OperationAdapterRegistry>();
        services.TryAddSingleton<IOperationProvider>(EmptyOperationProvider.Instance);

        GetOrAddRequestRegistryOptions(services);
        services.TryAddSingleton<IAxolotlRequestRegistry>(serviceProvider =>
        {
            var options = serviceProvider.GetRequiredService<AxolotlRequestRegistryOptions>();
            return options.Assemblies.Count == 0
                ? AxolotlRequestRegistry.Empty
                : new AxolotlRequestRegistry(options.Assemblies);
        });

        services.TryAddSingleton(CreateOperationExecutorOptions);
        services.TryAddSingleton<IAxolotlExecutor, DefaultOperationExecutor>();
    }

    private static AxolotlRequestRegistryOptions GetOrAddRequestRegistryOptions(IServiceCollection services)
    {
        var options = services
            .Where(service => service.ServiceType == typeof(AxolotlRequestRegistryOptions) &&
                service.ImplementationInstance is AxolotlRequestRegistryOptions)
            .Select(service => (AxolotlRequestRegistryOptions)service.ImplementationInstance!)
            .LastOrDefault();

        if (options is not null)
        {
            return options;
        }

        options = new AxolotlRequestRegistryOptions();
        services.AddSingleton(options);

        return options;
    }

    private static OperationExecutorOptions CreateOperationExecutorOptions(IServiceProvider serviceProvider)
    {
        return new OperationExecutorOptions
        {
            OperationProvider = serviceProvider.GetRequiredService<IOperationProvider>(),
            RequestRegistry = serviceProvider.GetRequiredService<IAxolotlRequestRegistry>(),
            AdapterResolver = serviceProvider.GetRequiredService<IOperationAdapterResolver>(),
            PayloadSerializer = serviceProvider.GetRequiredService<IOperationPayloadSerializer>(),
            SecretResolver = serviceProvider.GetRequiredService<ISecretResolver>(),
            Mapper = serviceProvider.GetRequiredService<IOperationPayloadMapper>(),
            Validator = serviceProvider.GetRequiredService<IOperationPayloadValidator>(),
            RedactionService = serviceProvider.GetRequiredService<IRedactionService>(),
            RetryDelayStrategy = serviceProvider.GetRequiredService<IRetryDelayStrategy>()
        };
    }
}
