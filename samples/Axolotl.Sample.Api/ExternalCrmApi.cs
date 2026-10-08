using System.Net;
using System.Text.Json.Nodes;

namespace Axolotl.Sample.Api;

/// <summary>
/// Implements the fake CRM API endpoints used by the sample.
/// </summary>
internal sealed class ExternalCrmApi : IExternalCrmApi
{
    private const string Source = "sample-crm";

    private readonly IExternalApiAuthorization authorization;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExternalCrmApi"/> class.
    /// </summary>
    /// <param name="authorization">The authorization validator.</param>
    public ExternalCrmApi(IExternalApiAuthorization authorization)
    {
        this.authorization = authorization;
    }

    /// <inheritdoc />
    public async Task<IResult> CreateCustomerAsync(
        string customerId,
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        if (!authorization.IsAuthorized(request))
        {
            return Results.StatusCode((int)HttpStatusCode.Unauthorized);
        }

        var payload = await request.ReadFromJsonAsync<JsonObject>(cancellationToken)
            .ConfigureAwait(false);
        var name = payload?["name"]?.GetValue<string>() ?? string.Empty;
        var response = new ExternalCustomerResponse
        {
            CustomerId = $"crm-{customerId}",
            Name = name,
            Source = Source
        };

        return Results.Created($"/external/crm/customers/{customerId}", response);
    }

    /// <inheritdoc />
    public async Task<IResult> CreateOrderAsync(
        string orderId,
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        if (!authorization.IsAuthorized(request))
        {
            return Results.StatusCode((int)HttpStatusCode.Unauthorized);
        }

        var payload = await request.ReadFromJsonAsync<JsonObject>(cancellationToken)
            .ConfigureAwait(false);
        var response = new ExternalOrderResponse
        {
            OrderId = $"crm-{orderId}",
            CustomerId = payload?["customerId"]?.GetValue<string>(),
            Total = payload?["total"]?.GetValue<decimal>(),
            Source = Source
        };

        return Results.Created($"/external/crm/orders/{orderId}", response);
    }
}
