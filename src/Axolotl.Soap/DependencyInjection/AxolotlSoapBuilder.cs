using Microsoft.Extensions.DependencyInjection;

namespace Axolotl.Mesh.DependencyInjection;

internal sealed class AxolotlSoapBuilder : IAxolotlSoapBuilder
{
    public AxolotlSoapBuilder(IHttpClientBuilder httpClient)
    {
        HttpClient = httpClient;
    }

    public IHttpClientBuilder HttpClient { get; }
}
