namespace Axolotl.Sample.Api;

/// <summary>
/// Defines CRM operations exposed by the sample API.
/// </summary>
internal interface ICrmOperations
{
    /// <summary>
    /// Creates a customer through the configured operation.
    /// </summary>
    /// <param name="request">The customer request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The HTTP result produced by the operation.</returns>
    Task<IResult> CreateCustomerAsync(CreateCustomerRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Creates an order through the configured operation.
    /// </summary>
    /// <param name="request">The order request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The HTTP result produced by the operation.</returns>
    Task<IResult> CreateOrderAsync(CreateOrderRequest request, CancellationToken cancellationToken);
}
