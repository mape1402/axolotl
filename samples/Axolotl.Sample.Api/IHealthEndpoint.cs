namespace Axolotl.Sample.Api;

/// <summary>
/// Defines the health endpoint behavior for the sample API.
/// </summary>
internal interface IHealthEndpoint
{
    /// <summary>
    /// Returns the health response.
    /// </summary>
    /// <returns>The HTTP result for the health endpoint.</returns>
    IResult Get();
}
