using Axolotl.Mesh.Soap;
using Microsoft.Extensions.DependencyInjection;

namespace Axolotl.Mesh.DependencyInjection;

/// <summary>
/// Provides SOAP adapter registration helpers for Axolotl.Mesh.
/// </summary>
public static class SoapServiceCollectionExtensions
{
    /// <summary>
    /// Registers the SOAP operation adapter.
    /// </summary>
    /// <param name="builder">The Axolotl builder.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IAxolotlBuilder UseSoap(this IAxolotlBuilder builder)
    {
        return UseSoap(builder, configureSoap: null);
    }

    /// <summary>
    /// Registers the SOAP operation adapter.
    /// </summary>
    /// <param name="builder">The Axolotl builder.</param>
    /// <param name="configureSoap">The optional HTTP client configuration callback.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IAxolotlBuilder UseSoap(
        this IAxolotlBuilder builder,
        Action<IAxolotlSoapBuilder>? configureSoap)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var httpClientBuilder = builder.Services.AddHttpClient<IAxolotlOperationAdapter, SoapOperationAdapter>(
            SoapAdapterConfiguration.AdapterKind);
        configureSoap?.Invoke(new AxolotlSoapBuilder(httpClientBuilder));

        return builder;
    }
}
