using Axolotl.Mesh.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Axolotl.Mesh.DependencyInjection;

/// <summary>
/// Provides HTTP adapter registration helpers for Axolotl.Mesh.
/// </summary>
public static class HttpServiceCollectionExtensions
{
    /// <summary>
    /// Registers the HTTP operation adapter.
    /// </summary>
    /// <param name="builder">The Axolotl builder.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IAxolotlBuilder UseHttp(this IAxolotlBuilder builder)
    {
        return UseHttp(builder, configureHttp: null);
    }

    /// <summary>
    /// Registers the HTTP operation adapter.
    /// </summary>
    /// <param name="builder">The Axolotl builder.</param>
    /// <param name="configureHttp">The optional HTTP client configuration callback.</param>
    /// <returns>The same builder for chaining.</returns>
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
}
