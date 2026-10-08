using Microsoft.Extensions.DependencyInjection;

namespace Axolotl.Mesh.DependencyInjection;

/// <summary>
/// Default implementation of <see cref="IAxolotlHttpBuilder"/>.
/// </summary>
public sealed class AxolotlHttpBuilder : IAxolotlHttpBuilder
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AxolotlHttpBuilder"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client builder used by the adapter.</param>
    public AxolotlHttpBuilder(IHttpClientBuilder httpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);

        HttpClient = httpClient;
    }

    /// <inheritdoc />
    public IHttpClientBuilder HttpClient { get; }
}
