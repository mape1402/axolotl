using Axolotl.Mesh.DependencyInjection;
using Axolotl.Sample.Api;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<IHealthEndpoint, HealthEndpoint>();
builder.Services.AddSingleton<IOperationExecutionContextFactory, OperationExecutionContextFactory>();
builder.Services.AddSingleton<IOperationHttpResultMapper, OperationHttpResultMapper>();
builder.Services.AddScoped<ICrmOperations, AxolotlCrmOperations>();
builder.Services.AddSingleton<IExternalApiAuthorization, ExternalApiAuthorization>();
builder.Services.AddSingleton<IExternalCrmApi, ExternalCrmApi>();

builder.Services
    .AddAxolotl()
    .UseOperations(operations => operations.FromConfiguration(builder.Configuration, "Axolotl:Operations"))
    .UseButterMorph()
    .UseHttp();

var app = builder.Build();

app.MapGet("/health", (IHealthEndpoint endpoint) => endpoint.Get());

app.MapPost("/customers", async (
    CreateCustomerRequest request,
    ICrmOperations operations,
    CancellationToken cancellationToken) =>
    await operations.CreateCustomerAsync(request, cancellationToken).ConfigureAwait(false));

app.MapPost("/orders", async (
    CreateOrderRequest request,
    ICrmOperations operations,
    CancellationToken cancellationToken) =>
    await operations.CreateOrderAsync(request, cancellationToken).ConfigureAwait(false));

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

app.Run();
