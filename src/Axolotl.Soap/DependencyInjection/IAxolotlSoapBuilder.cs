using Microsoft.Extensions.DependencyInjection;

namespace Axolotl.Mesh.DependencyInjection;

/// <summary>
/// Configures the built-in SOAP operation adapter.
/// </summary>
public interface IAxolotlSoapBuilder
{
    /// <summary>
    /// Gets the SOAP adapter HTTP client builder.
    /// </summary>
    IHttpClientBuilder HttpClient { get; }
}
