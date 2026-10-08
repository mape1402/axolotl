using System.Text.Json.Nodes;
using Axolotl.Mesh;

namespace Axolotl.Sample.Api;

/// <summary>
/// Executes CRM operations through Axolotl.Mesh services.
/// </summary>
internal sealed class AxolotlCrmOperations : ICrmOperations
{
    private readonly IOperationProvider operationProvider;
    private readonly IOperationExecutor executor;
    private readonly IOperationExecutionContextFactory contextFactory;
    private readonly IOperationHttpResultMapper resultMapper;

    /// <summary>
    /// Initializes a new instance of the <see cref="AxolotlCrmOperations"/> class.
    /// </summary>
    /// <param name="operationProvider">The operation provider.</param>
    /// <param name="executor">The operation executor.</param>
    /// <param name="contextFactory">The execution context factory.</param>
    /// <param name="resultMapper">The operation result mapper.</param>
    public AxolotlCrmOperations(
        IOperationProvider operationProvider,
        IOperationExecutor executor,
        IOperationExecutionContextFactory contextFactory,
        IOperationHttpResultMapper resultMapper)
    {
        this.operationProvider = operationProvider;
        this.executor = executor;
        this.contextFactory = contextFactory;
        this.resultMapper = resultMapper;
    }

    /// <inheritdoc />
    public async Task<IResult> CreateCustomerAsync(
        CreateCustomerRequest request,
        CancellationToken cancellationToken)
    {
        var input = new JsonObject
        {
            ["customerId"] = request.CustomerId,
            ["name"] = request.Name
        };

        return await ExecuteAsync("customers.create", input, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IResult> CreateOrderAsync(
        CreateOrderRequest request,
        CancellationToken cancellationToken)
    {
        var input = new JsonObject
        {
            ["orderId"] = request.OrderId,
            ["customerId"] = request.CustomerId,
            ["total"] = request.Total
        };

        return await ExecuteAsync("orders.create", input, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Executes an operation and converts its result to an HTTP response.
    /// </summary>
    /// <param name="operationKey">The operation key.</param>
    /// <param name="input">The operation input.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The HTTP result produced from the operation execution.</returns>
    private async Task<IResult> ExecuteAsync(
        string operationKey,
        JsonObject input,
        CancellationToken cancellationToken)
    {
        var operation = await operationProvider.GetAsync(operationKey, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        if (operation is null)
        {
            return Results.Problem($"Operation '{operationKey}' was not found.", statusCode: 500);
        }

        var result = await executor.ExecuteAsync(new OperationExecutionRequest
        {
            Operation = operation,
            Context = contextFactory.Create("sample-api"),
            Input = input,
            CancellationToken = cancellationToken
        }).ConfigureAwait(false);

        return resultMapper.ToHttpResult(result);
    }
}
