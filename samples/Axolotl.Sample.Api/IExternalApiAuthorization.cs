namespace Axolotl.Sample.Api;

/// <summary>
/// Defines authorization validation for the fake external API.
/// </summary>
internal interface IExternalApiAuthorization
{
    /// <summary>
    /// Determines whether the request is authorized.
    /// </summary>
    /// <param name="request">The HTTP request.</param>
    /// <returns><see langword="true"/> when the request is authorized; otherwise, <see langword="false"/>.</returns>
    bool IsAuthorized(HttpRequest request);
}
