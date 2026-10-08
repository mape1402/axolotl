namespace Axolotl.Sample.Api;

/// <summary>
/// Validates authorization headers for the fake external API used by the sample.
/// </summary>
internal sealed class ExternalApiAuthorization : IExternalApiAuthorization
{
    private readonly IConfiguration configuration;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExternalApiAuthorization"/> class.
    /// </summary>
    /// <param name="configuration">The application configuration.</param>
    public ExternalApiAuthorization(IConfiguration configuration)
    {
        this.configuration = configuration;
    }

    /// <inheritdoc />
    public bool IsAuthorized(HttpRequest request)
    {
        var expected = $"Bearer {configuration["ExternalApis:Crm:AccessToken"]}";
        return request.Headers.Authorization.Count == 1 &&
            request.Headers.Authorization[0]?.Equals(expected, StringComparison.Ordinal) == true;
    }
}
