namespace Axolotl.Sample.Api;

/// <summary>
/// Defines the fake CRM endpoints consumed by the sample operations.
/// </summary>
internal interface IExternalCrmApi
{
    /// <summary>
    /// Creates a fake CRM customer.
    /// </summary>
    /// <param name="customerId">The requested customer identifier.</param>
    /// <param name="request">The HTTP request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The HTTP result for the fake CRM response.</returns>
    Task<IResult> CreateCustomerAsync(string customerId, HttpRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Creates a fake CRM order.
    /// </summary>
    /// <param name="orderId">The requested order identifier.</param>
    /// <param name="request">The HTTP request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The HTTP result for the fake CRM response.</returns>
    Task<IResult> CreateOrderAsync(string orderId, HttpRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Looks up a fake CRM customer through a SOAP envelope.
    /// </summary>
    /// <param name="request">The HTTP request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The HTTP result for the fake SOAP response.</returns>
    Task<IResult> LookupCustomerSoapAsync(HttpRequest request, CancellationToken cancellationToken);
}
