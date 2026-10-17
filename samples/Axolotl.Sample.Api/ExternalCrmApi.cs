using System.Net;
using System.Xml.Linq;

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

        var payload = await request.ReadFromJsonAsync<ExternalCustomerRequest>(cancellationToken)
            .ConfigureAwait(false);
        var response = new ExternalCustomerResponse
        {
            CustomerId = $"crm-{customerId}",
            Name = payload?.Name ?? string.Empty,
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

        var payload = await request.ReadFromJsonAsync<ExternalOrderRequest>(cancellationToken)
            .ConfigureAwait(false);
        var response = new ExternalOrderResponse
        {
            OrderId = $"crm-{orderId}",
            CustomerId = payload?.CustomerId,
            Total = payload?.Total,
            Source = Source
        };

        return Results.Created($"/external/crm/orders/{orderId}", response);
    }

    /// <inheritdoc />
    public async Task<IResult> LookupCustomerSoapAsync(
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        if (!authorization.IsAuthorized(request))
        {
            return Results.StatusCode((int)HttpStatusCode.Unauthorized);
        }

        using var reader = new StreamReader(request.Body);
        var body = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        var customerId = XDocument
            .Parse(body)
            .Descendants()
            .FirstOrDefault(element => element.Name.LocalName.Equals("CustomerId", StringComparison.Ordinal))
            ?.Value ?? string.Empty;
        var response = $$"""
            <soapenv:Envelope xmlns:soapenv="http://schemas.xmlsoap.org/soap/envelope/" xmlns:sample="urn:axolotl:sample">
              <soapenv:Body>
                <sample:LookupCustomerResponse>
                  <sample:CustomerId>crm-{{customerId}}</sample:CustomerId>
                  <sample:Name>Sample Customer {{customerId}}</sample:Name>
                  <sample:Source>{{Source}}</sample:Source>
                </sample:LookupCustomerResponse>
              </soapenv:Body>
            </soapenv:Envelope>
            """;

        return Results.Text(response, "text/xml");
    }
}
