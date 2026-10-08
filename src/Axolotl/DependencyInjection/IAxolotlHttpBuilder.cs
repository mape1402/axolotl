using Microsoft.Extensions.DependencyInjection;

namespace Axolotl.Mesh.DependencyInjection;

/// <summary>
/// Configures HTTP adapter transport concerns.
/// </summary>
public interface IAxolotlHttpBuilder
{
    /// <summary>
    /// Gets the HTTP client builder used by the adapter.
    /// </summary>
    IHttpClientBuilder HttpClient { get; }
}
