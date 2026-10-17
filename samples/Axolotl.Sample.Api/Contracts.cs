using Axolotl.Mesh;

namespace Axolotl.Sample.Api;

/// <summary>
/// Represents the request body used by the sample customer endpoint.
/// </summary>
[AxolotlOperation("customers.create")]
internal sealed class CreateCustomerRequest : IAxolotlRequest<ExternalCustomerResponse>
{
    /// <summary>
    /// Gets the customer identifier.
    /// </summary>
    public required string CustomerId { get; init; }

    /// <summary>
    /// Gets the customer name.
    /// </summary>
    public required string Name { get; init; }
}

/// <summary>
/// Represents the request body used by the sample order endpoint.
/// </summary>
internal sealed class CreateOrderRequest
{
    /// <summary>
    /// Gets the order identifier.
    /// </summary>
    public required string OrderId { get; init; }

    /// <summary>
    /// Gets the customer identifier.
    /// </summary>
    public required string CustomerId { get; init; }

    /// <summary>
    /// Gets the order total.
    /// </summary>
    public decimal Total { get; init; }
}

/// <summary>
/// Represents the request body used by the sample SOAP lookup endpoint.
/// </summary>
internal sealed class LookupCustomerRequest
{
    /// <summary>
    /// Gets the customer identifier.
    /// </summary>
    public required string CustomerId { get; init; }
}

/// <summary>
/// Represents the health response returned by the sample API.
/// </summary>
internal sealed class HealthStatus
{
    /// <summary>
    /// Gets the health status.
    /// </summary>
    public required string Status { get; init; }
}

/// <summary>
/// Represents the customer response returned by the fake CRM endpoint.
/// </summary>
internal sealed class ExternalCustomerResponse
{
    /// <summary>
    /// Gets the CRM customer identifier.
    /// </summary>
    public required string CustomerId { get; init; }

    /// <summary>
    /// Gets the customer name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the response source.
    /// </summary>
    public required string Source { get; init; }
}

/// <summary>
/// Represents the customer request received by the fake CRM endpoint.
/// </summary>
internal sealed class ExternalCustomerRequest
{
    /// <summary>
    /// Gets the customer name.
    /// </summary>
    public string? Name { get; init; }
}

/// <summary>
/// Represents the order request received by the fake CRM endpoint.
/// </summary>
internal sealed class ExternalOrderRequest
{
    /// <summary>
    /// Gets the customer identifier.
    /// </summary>
    public string? CustomerId { get; init; }

    /// <summary>
    /// Gets the order total.
    /// </summary>
    public decimal? Total { get; init; }
}

/// <summary>
/// Represents the order response returned by the fake CRM endpoint.
/// </summary>
internal sealed class ExternalOrderResponse
{
    /// <summary>
    /// Gets the CRM order identifier.
    /// </summary>
    public required string OrderId { get; init; }

    /// <summary>
    /// Gets the customer identifier.
    /// </summary>
    public string? CustomerId { get; init; }

    /// <summary>
    /// Gets the order total.
    /// </summary>
    public decimal? Total { get; init; }

    /// <summary>
    /// Gets the response source.
    /// </summary>
    public required string Source { get; init; }
}
