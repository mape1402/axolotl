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
    /// Registers the core Axolotl services and returns the Axolotl builder.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The Axolotl builder used to attach capabilities.</returns>
    public static IAxolotlBuilder AddAxolotl(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        RegisterCoreServices(services);

        return new AxolotlBuilder(services);
    }

    /// <summary>
    /// Registers the built-in HTTP operation adapter.
    /// </summary>
    /// <param name="builder">The Axolotl builder.</param>
    /// <returns>The same Axolotl builder for chaining.</returns>
    public static IAxolotlBuilder UseHttp(this IAxolotlBuilder builder)
    {
        return UseHttp(builder, configureHttp: null);
    }

    /// <summary>
    /// Registers the built-in HTTP operation adapter.
    /// </summary>
    /// <param name="builder">The Axolotl builder.</param>
    /// <param name="configureHttp">The optional HTTP transport configuration callback.</param>
    /// <returns>The same Axolotl builder for chaining.</returns>
    public static IAxolotlBuilder UseHttp(
        this IAxolotlBuilder builder,
        Action<IAxolotlHttpBuilder>? configureHttp)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var httpClientBuilder = builder.Services.AddHttpClient<IAxolotlOperationAdapter, HttpOperationAdapter>(
            HttpAdapterConfiguration.AdapterKind);
        configureHttp?.Invoke(new AxolotlHttpBuilder(httpClientBuilder));

        return builder;
    }

    /// <summary>
    /// Configures operation sources used by <see cref="IOperationProvider"/>.
    /// </summary>
    /// <param name="builder">The Axolotl builder.</param>
    /// <param name="configureOperations">The operation source configuration callback.</param>
    /// <returns>The same Axolotl builder for chaining.</returns>
    public static IAxolotlBuilder UseOperations(
        this IAxolotlBuilder builder,
        Action<IAxolotlOperationsBuilder> configureOperations)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configureOperations);

        var options = GetOrAddOperationProviderOptions(builder.Services);
        configureOperations(new AxolotlOperationsBuilder(options));

        return builder;
    }

    /// <summary>
    /// Configures ButterMorph-backed mapping and validation bridge implementations.
    /// </summary>
    /// <param name="builder">The Axolotl builder.</param>
    /// <returns>The same Axolotl builder for chaining.</returns>
    public static IAxolotlBuilder UseButterMorph(this IAxolotlBuilder builder)
    {
        return UseButterMorph(builder, configureButterMorph: null);
    }

    /// <summary>
    /// Configures ButterMorph-backed mapping and validation bridge implementations.
    /// </summary>
    /// <param name="builder">The Axolotl builder.</param>
    /// <param name="configureButterMorph">The optional ButterMorph bridge configuration callback.</param>
    /// <returns>The same Axolotl builder for chaining.</returns>
    public static IAxolotlBuilder UseButterMorph(
        this IAxolotlBuilder builder,
        Action<IAxolotlButterMorphBuilder>? configureButterMorph)
    {
        ArgumentNullException.ThrowIfNull(builder);

        configureButterMorph?.Invoke(new AxolotlButterMorphBuilder(builder.Services));

        return builder;
    }

    private static void RegisterCoreServices(IServiceCollection services)
    {
        services.TryAddSingleton<IOperationCompiler, DefaultOperationCompiler>();
        services.TryAddSingleton<IOperationYamlLoader, OperationYamlLoader>();
        services.TryAddSingleton<ISecretResolver>(serviceProvider =>
            new DefaultSecretResolver(serviceProvider.GetService<Microsoft.Extensions.Configuration.IConfiguration>()));
        services.TryAddSingleton<IOperationPayloadMapper, PassThroughOperationPayloadMapper>();
        services.TryAddSingleton<IOperationPayloadValidator, PassThroughOperationPayloadValidator>();
        services.TryAddSingleton<IRedactionService, DefaultRedactionService>();
        services.TryAddSingleton<IRetryDelayStrategy, DefaultRetryDelayStrategy>();
        services.TryAddSingleton<IOperationAdapterResolver, OperationAdapterRegistry>();
        GetOrAddOperationProviderOptions(services);
        services.TryAddSingleton<IOperationProvider, YamlOperationProvider>();
        services.TryAddSingleton(CreateOperationExecutorOptions);
        services.TryAddSingleton<IOperationExecutor, DefaultOperationExecutor>();
    }

    private static OperationProviderOptions GetOrAddOperationProviderOptions(IServiceCollection services)
    {
        var options = services
            .Where(service => service.ServiceType == typeof(OperationProviderOptions) &&
                service.ImplementationInstance is OperationProviderOptions)
            .Select(service => (OperationProviderOptions)service.ImplementationInstance!)
            .LastOrDefault();

        if (options is not null)
        {
            return options;
        }

        options = new OperationProviderOptions();
        services.AddSingleton(options);

        return options;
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
