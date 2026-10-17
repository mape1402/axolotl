using Microsoft.Extensions.DependencyInjection;

namespace Axolotl.Mesh.DependencyInjection;

internal sealed class AxolotlSoapBuilder : IAxolotlSoapBuilder
{
    public AxolotlSoapBuilder(IHttpClientBuilder httpClient)
    {
        HttpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    }

    public IHttpClientBuilder HttpClient { get; }
}
