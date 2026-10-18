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
    /// Registers the operation definition store used by the Axolotl engine.
    /// </summary>
    /// <typeparam name="TStore">The operation definition store implementation.</typeparam>
    /// <param name="builder">The Axolotl builder.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IAxolotlBuilder UseOperationDefinitionStore<TStore>(this IAxolotlBuilder builder)
        where TStore : class, IOperationDefinitionStore
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (builder.Services.Any(service => service.ServiceType == typeof(OperationDefinitionStoreRegistration)))
        {
            throw new InvalidOperationException(
                "Only one operation definition store can be registered for an Axolotl engine instance.");
        }

        builder.Services.RemoveAll<IOperationDefinitionStore>();
        builder.Services.AddSingleton<TStore>();
        builder.Services.AddSingleton<IOperationDefinitionStore>(serviceProvider =>
            serviceProvider.GetRequiredService<TStore>());
        builder.Services.AddSingleton(new OperationDefinitionStoreRegistration(typeof(TStore)));

        return builder;
    }

    /// <summary>
    /// Registers an operation definition decoder module.
    /// </summary>
    /// <typeparam name="TDecoder">The operation definition decoder implementation.</typeparam>
    /// <param name="builder">The Axolotl builder.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IAxolotlBuilder UseOperationDefinitionDecoder<TDecoder>(this IAxolotlBuilder builder)
        where TDecoder : class, IOperationDefinitionDecoder
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddSingleton<IOperationDefinitionDecoder, TDecoder>();
        return builder;
    }

    /// <summary>
    /// Registers a mapping provider module.
    /// </summary>
    /// <typeparam name="TMapper">The mapping provider implementation.</typeparam>
    /// <param name="builder">The Axolotl builder.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IAxolotlBuilder UseMappingProvider<TMapper>(this IAxolotlBuilder builder)
        where TMapper : class, IOperationPayloadMapper
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddSingleton<IOperationPayloadMapper, TMapper>();
        return builder;
    }

    /// <summary>
    /// Registers a validation provider module.
    /// </summary>
    /// <typeparam name="TValidator">The validation provider implementation.</typeparam>
    /// <param name="builder">The Axolotl builder.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IAxolotlBuilder UseValidationProvider<TValidator>(this IAxolotlBuilder builder)
        where TValidator : class, IOperationPayloadValidator
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddSingleton<IOperationPayloadValidator, TValidator>();
        return builder;
    }

    private static void RegisterCoreServices(IServiceCollection services)
    {
        services.TryAddSingleton<IOperationCompiler, DefaultOperationCompiler>();
        services.TryAddSingleton<ISecretResolver>(EmptySecretResolver.Instance);
        services.TryAddSingleton<IOperationPayloadSerializer, DefaultOperationPayloadSerializer>();
        services.TryAddSingleton<IOperationPayloadMapper, PassThroughOperationPayloadMapper>();
        services.TryAddSingleton<IOperationPayloadValidator, PassThroughOperationPayloadValidator>();
        services.TryAddSingleton<IOperationPayloadMapperResolver, OperationPayloadMapperRegistry>();
        services.TryAddSingleton<IOperationPayloadValidatorResolver, OperationPayloadValidatorRegistry>();
        services.TryAddSingleton<IOperationTemplateRenderer, DefaultOperationTemplateRenderer>();
        services.TryAddSingleton<IRedactionService, DefaultRedactionService>();
        services.TryAddSingleton<IRetryDelayStrategy, DefaultRetryDelayStrategy>();
        services.TryAddSingleton<IOperationAdapterResolver, OperationAdapterRegistry>();
        services.TryAddSingleton<IOperationDefinitionStore>(EmptyOperationDefinitionStore.Instance);
        services.TryAddSingleton<IOperationDefinitionDecoderResolver, OperationDefinitionDecoderRegistry>();
        services.TryAddSingleton<IOperationResolver, DefaultOperationResolver>();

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
            OperationResolver = serviceProvider.GetRequiredService<IOperationResolver>(),
            RequestRegistry = serviceProvider.GetRequiredService<IAxolotlRequestRegistry>(),
            AdapterResolver = serviceProvider.GetRequiredService<IOperationAdapterResolver>(),
            PayloadSerializer = serviceProvider.GetRequiredService<IOperationPayloadSerializer>(),
            SecretResolver = serviceProvider.GetRequiredService<ISecretResolver>(),
            Mapper = serviceProvider.GetRequiredService<IOperationPayloadMapper>(),
            MapperResolver = serviceProvider.GetRequiredService<IOperationPayloadMapperResolver>(),
            Validator = serviceProvider.GetRequiredService<IOperationPayloadValidator>(),
            ValidatorResolver = serviceProvider.GetRequiredService<IOperationPayloadValidatorResolver>(),
            RedactionService = serviceProvider.GetRequiredService<IRedactionService>(),
            RetryDelayStrategy = serviceProvider.GetRequiredService<IRetryDelayStrategy>(),
            Observers = serviceProvider.GetServices<IOperationExecutionObserver>().ToArray()
        };
    }

    private sealed record OperationDefinitionStoreRegistration(Type StoreType);
}
