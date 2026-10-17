# Axolotl.Mesh

Axolotl.Mesh is a .NET library for executing operations through adapter-backed definitions.

The library keeps the application API small:

- Code-first requests bind to operations with `[AxolotlOperation]`.
- Definition-first calls execute an operation by name with a supplied payload.
- Adapters execute the configured action through a specific protocol or capability.
- Mapping and validation are extension points, not part of the first executable slice.

## Packages

Axolotl.Mesh is a microkernel. Install the core package, then add only the modules required by the application:

| Package | Responsibility |
| --- | --- |
| `Axolotl.Mesh` | Operation engine, contracts, request registry, execution pipeline, and extension points. |
| `Axolotl.Mesh.Configuration` | Configuration and environment-backed secret resolution. |
| `Axolotl.Mesh.Yaml` | YAML operation definition loading. |
| `Axolotl.Mesh.Http` | HTTP operation adapter. |
| `Axolotl.Mesh.Soap` | SOAP operation adapter. |

For an application that loads YAML definitions and executes HTTP operations:

```bash
dotnet add package Axolotl.Mesh
dotnet add package Axolotl.Mesh.Configuration
dotnet add package Axolotl.Mesh.Yaml
dotnet add package Axolotl.Mesh.Http
```

Every package targets `net8.0`, `net9.0`, and `net10.0`. XML documentation files are generated for every target framework and are included in each NuGet package.

## Current Scope

This slice proves two operation paths:

1. A code-first operation.
2. A definition-first operation.

Both paths use the same executor and the same configured operation definitions. There are no mapping or validation documents in this slice; payloads pass through directly to the selected adapter.

## Composition

Register the core and compose the optional modules through the same builder:

```csharp
services
    .AddAxolotl()
    .UseRequests(requests => requests
        .FromAssemblyContaining<CreateCustomerRequest>())
    .UseConfiguration(configuration)
    .UseYamlOperations(yaml => yaml
        .FromYamlFiles("operations/*.yaml"))
    .UseHttp()
    .UseSoap();
```

`UseHttp()` and `UseSoap()` only register capabilities. `UseYamlOperations()` supplies definitions but does not interpret adapter configuration. URLs, paths, endpoints, headers, auth, config values, and secret references belong in operation definitions or in the caller-provided execution context.

The core package does not reference YAML, configuration, HTTP, SOAP, or any other concrete adapter. Custom operation providers, mappers, validators, template renderers, secret resolvers, and adapters plug into the same core abstractions.

## Code-First Execution

Bind a request model to an operation:

```csharp
[AxolotlOperation("customers.create")]
public sealed class CreateCustomerRequest : IAxolotlRequest<CustomerResponse>
{
    public required string CustomerId { get; init; }

    public required string Name { get; init; }
}
```

Execute it without operation strings in application code:

```csharp
var result = await executor.ExecuteAsync(
    new CreateCustomerRequest
    {
        CustomerId = "cust-100",
        Name = "Ada Lovelace"
    },
    cancellationToken);
```

Optional metadata can be supplied as a second argument:

```csharp
var result = await executor.ExecuteAsync(
    request,
    new { RequestedBy = "sample-api" },
    cancellationToken);
```

## Definition-First Execution

When the caller already has a payload and an operation name, execute the definition directly:

```csharp
var result = await executor.ExecuteAsync(
    "orders.create",
    new
    {
        OrderId = "ord-200",
        CustomerId = "cust-100",
        Total = 42.50m
    },
    cancellationToken);
```

This path is neutral. The operation name can represent any application concern; Axolotl only executes the configured operation.

## Operation Definition

YAML preserves the `adapter` object as neutral configuration. The selected adapter owns its schema. For example, an HTTP module interprets this operation:

```yaml
key: customers.create
version: 1.0.0
kind: http
name: Create customer

adapter:
  method: POST
  baseUrl: ${config:ExternalApis:Crm:BaseUrl}
  path: /external/crm/customers/${input.customerId}
  headers:
    Content-Type: application/json
  body:
    customerId: ${input.customerId}
    name: ${input.name}
  auth:
    mode: bearer
    token: ${config:ExternalApis:Crm:AccessToken}
  expectedStatusCodes: [201]
```

Likewise, the SOAP module interprets this operation:

```yaml
key: customers.lookup
version: 1.0.0
kind: soap
name: Lookup customer through SOAP

adapter:
  version: "1.1"
  endpoint: ${config:ExternalApis:SoapCrm:Endpoint}
  action: urn:axolotl:sample:LookupCustomer
  namespaces:
    sample: urn:axolotl:sample
  auth:
    mode: Bearer
    token: ${config:ExternalApis:SoapCrm:AccessToken}
  envelope:
    body:
      "sample:LookupCustomer":
        "sample:CustomerId": "${input.customerId}"
  expectedStatusCodes: [200]
```

## Samples

The console sample executes a code-first operation through dependency injection:

```bash
dotnet run --project samples/Axolotl.Sample/Axolotl.Sample.csproj --configuration Release --framework net8.0
```

The API sample exposes:

- `POST /customers`: code-first request bound by `[AxolotlOperation]`.
- `POST /orders`: definition-first HTTP execution by operation name.
- `POST /customers/lookup-soap`: definition-first SOAP execution by operation name.

```bash
dotnet run --project samples/Axolotl.Sample.Api/Axolotl.Sample.Api.csproj --configuration Release --framework net8.0 --urls http://localhost:5088
```

Example requests:

```bash
curl -X POST http://localhost:5088/customers \
  -H "Content-Type: application/json" \
  -d "{\"customerId\":\"cust-300\",\"name\":\"Grace Hopper\"}"

curl -X POST http://localhost:5088/orders \
  -H "Content-Type: application/json" \
  -d "{\"orderId\":\"ord-900\",\"customerId\":\"cust-300\",\"total\":99.95}"

curl -X POST http://localhost:5088/customers/lookup-soap \
  -H "Content-Type: application/json" \
  -d "{\"customerId\":\"cust-300\"}"
```

## Build

```bash
dotnet restore Axolotl.sln
dotnet build Axolotl.sln --configuration Release
dotnet test Axolotl.sln --configuration Release
dotnet pack Axolotl.sln --configuration Release --output ./nupkgs
```

## Release

1. Add release notes under a version heading in `CHANGELOG.md`.
2. Update `.release` with the matching tag, such as `v0.1.0`.
3. Merge the change to `main`.

The workflow creates a release branch, tags the commit, publishes the GitHub release, and pushes the NuGet package when trusted publishing is configured.
