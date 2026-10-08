namespace Axolotl.Sample.Api;

/// <summary>
/// Returns the sample API health response.
/// </summary>
internal sealed class HealthEndpoint : IHealthEndpoint
{
    /// <inheritdoc />
    public IResult Get()
    {
        return Results.Ok(new HealthStatus
        {
            Status = "ok"
        });
    }
}
