using Axolotl.Mesh.DependencyInjection;
using Axolotl.Mesh.Storage.FileSystem.DependencyInjection;
using Axolotl.Mesh.WebUI;
using Axolotl.Mesh.WebUI.DependencyInjection;
using Axolotl.Sample.Api;
using Axolotl.Mesh;
using System.Text.Json.Nodes;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<IHealthEndpoint, HealthEndpoint>();
builder.Services.AddSingleton<IExternalApiAuthorization, ExternalApiAuthorization>();
builder.Services.AddSingleton<IExternalCrmApi, ExternalCrmApi>();

builder.Services
    .AddAxolotl()
    .UseRequests(requests => requests
        .FromAssemblyContaining<CreateCustomerRequest>())
    .UseConfiguration(builder.Configuration)
    .UseYamlDefinitions()
    .UseFileSystemStorage(storage => storage
        .InDirectory(builder.Environment.ContentRootPath)
        .FromFiles(builder.Configuration.GetSection("Axolotl:Operations:YamlFiles").Get<string[]>() ?? []))
    .UseHttp()
    .UseSoap()
    .UseWebUi();

var app = builder.Build();

app.MapGet("/health", (IHealthEndpoint endpoint) => endpoint.Get());
app.MapAxolotlWebUi();

app.MapPost("/customers", async (
    CreateCustomerRequest request,
    IAxolotlExecutor executor,
    CancellationToken cancellationToken) =>
    ToTypedHttpResult(await executor.ExecuteAsync(request, cancellationToken).ConfigureAwait(false)));

app.MapPost("/orders", async (
    CreateOrderRequest request,
    IAxolotlExecutor executor,
    CancellationToken cancellationToken) =>
    ToUntypedHttpResult(await executor.ExecuteAsync("orders.create", request, cancellationToken).ConfigureAwait(false)));

app.MapPost("/customers/lookup-soap", async (
    LookupCustomerRequest request,
    IAxolotlExecutor executor,
    CancellationToken cancellationToken) =>
    ToSoapHttpResult(await executor.ExecuteAsync("customers.lookup", request, cancellationToken).ConfigureAwait(false)));

app.MapPost("/external/crm/customers/{customerId}", async (
    string customerId,
    HttpRequest request,
    IExternalCrmApi externalCrm,
    CancellationToken cancellationToken) =>
    await externalCrm.CreateCustomerAsync(customerId, request, cancellationToken).ConfigureAwait(false));

app.MapPost("/external/crm/orders/{orderId}", async (
    string orderId,
    HttpRequest request,
    IExternalCrmApi externalCrm,
    CancellationToken cancellationToken) =>
    await externalCrm.CreateOrderAsync(orderId, request, cancellationToken).ConfigureAwait(false));

app.MapPost("/external/soap/customers", async (
    HttpRequest request,
    IExternalCrmApi externalCrm,
    CancellationToken cancellationToken) =>
    await externalCrm.LookupCustomerSoapAsync(request, cancellationToken).ConfigureAwait(false));

app.Run();

static IResult ToTypedHttpResult<TOutput>(OperationExecutionResult<TOutput> result)
{
    if (result.Status == OperationExecutionStatus.Succeeded)
    {
        return Results.Ok(result.Output);
    }

    return ToProblem(result.Status, result.Error);
}

static IResult ToUntypedHttpResult(OperationExecutionResult result)
{
    if (result.Status == OperationExecutionStatus.Succeeded)
    {
        return Results.Ok(result.Output);
    }

    return ToProblem(result.Status, result.Error);
}

static IResult ToSoapHttpResult(OperationExecutionResult result)
{
    if (result.Status == OperationExecutionStatus.Succeeded &&
        result.Output is JsonValue value &&
        value.TryGetValue<string>(out var xml))
    {
        return Results.Text(xml, "text/xml");
    }

    if (result.Status == OperationExecutionStatus.Succeeded)
    {
        return Results.Ok(result.Output);
    }

    return ToProblem(result.Status, result.Error);
}

static IResult ToProblem(OperationExecutionStatus status, OperationError? error)
{
    return Results.Problem(
        error?.Message ?? "Operation execution failed.",
        statusCode: status == OperationExecutionStatus.Cancelled
            ? StatusCodes.Status499ClientClosedRequest
            : StatusCodes.Status502BadGateway,
        extensions: new Dictionary<string, object?>
        {
            ["operationStatus"] = status.ToString(),
            ["errorCode"] = error?.Code.ToString()
        });
}
