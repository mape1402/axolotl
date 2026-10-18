# Axolotl.Mesh

Axolotl.Mesh is a .NET library for executing operations through adapter-backed definitions.

The library keeps the application API small:

- Code-first requests bind to operations with `[AxolotlOperation]`.
- Definition-first calls execute an operation by name with a supplied payload.
- Adapters execute the configured action through a specific protocol or capability.
- Storage, decoding, adapters, mapping, validation, observability, and management remain replaceable modules.

## Packages

Axolotl.Mesh is a microkernel. Install the core package, then add only the modules required by the application:

| Package | Responsibility |
| --- | --- |
| `Axolotl.Mesh` | Operation engine, contracts, request registry, execution pipeline, and extension points. |
| `Axolotl.Mesh.Configuration` | Configuration and environment-backed secret resolution. |
| `Axolotl.Mesh.Yaml` | YAML operation definition loading. |
| `Axolotl.Mesh.Storage.FileSystem` | File-backed raw operation definition storage. |
| `Axolotl.Mesh.Storage.EntityFrameworkCore` | Provider-neutral Entity Framework Core definition storage. |
| `Axolotl.Mesh.Http` | HTTP operation adapter. |
| `Axolotl.Mesh.Soap` | SOAP operation adapter. |
| `Axolotl.Mesh.ButterMorph` | Definition-first ButterMorph mapping and validation providers. Targets `net9.0` and `net10.0`. |
| `Axolotl.Mesh.OctoMap` | Typed code-first OctoMap mapping provider. |
| `Axolotl.Mesh.Crabalidator` | Typed code-first Crabalidator validation provider. |
| `Axolotl.Mesh.Observability` | OpenTelemetry-compatible tracing and metrics observer. |
| `Axolotl.Mesh.Management` | Definition listing, inspection, validation, persistence, and deletion service. |
| `Axolotl.Mesh.WebUI` | Explicitly mapped browser UI and API for definition management and operation tests. |

For an application that loads YAML definitions and executes HTTP operations:

```bash
dotnet add package Axolotl.Mesh
dotnet add package Axolotl.Mesh.Yaml
dotnet add package Axolotl.Mesh.Storage.FileSystem
dotnet add package Axolotl.Mesh.Http
```

Every package except the ButterMorph module targets `net8.0`, `net9.0`, and `net10.0`. XML documentation files are generated for every target framework and are included in each NuGet package.

## Current Scope

Axolotl supports two operation paths:

1. A code-first operation.
2. A definition-first operation.

Both paths use the same executor, resolver, storage, decoder, compiler, adapter, and pipeline. Typed code remains typed at the public boundary; JSON is an internal representation used only between generic engine components.

## Composition

Register the core and compose the optional modules through the same builder:

```csharp
services
    .AddAxolotl()
    .UseRequests(requests => requests
        .FromAssemblyContaining<CreateCustomerRequest>())
    .UseConfiguration(configuration)
    .UseYamlDefinitions()
    .UseFileSystemStorage(storage => storage
        .FromFiles("operations/*.yaml"))
    .UseHttp()
    .UseSoap();
```

`UseHttp()` and `UseSoap()` only register capabilities. `UseYamlDefinitions()` adds a decoder; `UseFileSystemStorage(...)` supplies raw documents. URLs, paths, endpoints, headers, auth, config values, and secret references belong in operation definitions or in the caller-provided execution context.

The core package does not reference YAML, configuration, storage engines, HTTP, SOAP, mapping engines, validation engines, or WebUI code. Custom stores, decoders, adapters, mappers, validators, template renderers, secret resolvers, and observers plug into the same core abstractions.

## Definition Resolution

The runtime path is deliberately narrow:

`IOperationDefinitionStore -> IOperationDefinitionDecoder -> IOperationResolver -> IOperationCompiler -> IAxolotlOperationAdapter`

The store owns raw content and revisions. The decoder owns a format such as YAML. The resolver caches only compiled operations and can be invalidated by management writes. The engine only dispatches compiled operations to their adapter.

Use Entity Framework Core without coupling operation definitions to the host context model:

```csharp
services.AddDbContextFactory<OperationsDbContext>(options => options.UseSqlServer(connectionString));

services
    .AddAxolotl()
    .UseYamlDefinitions()
    .UseEntityFrameworkStorage<OperationsDbContext>(ef =>
    {
        ef.Entity(entity =>
        {
            // Apply provider-specific mapping here.
        });
    })
    .UseHttp();
```

`OperationsDbContext` is an ordinary application `DbContext`; it does not derive from an Axolotl type and does not expose Axolotl entities. Axolotl uses its own `AxolotlDbContext`, initialized with the provider configuration supplied by the host context. The `ef.Entity(...)` callback configures only Axolotl's persisted definition entity, so it can use Mongo collection mapping, relational tables, indexes, or other provider-specific APIs without making the storage module relational.

Each persisted record contains exactly one operation definition. The default persistent Id is an Axolotl-generated ULID stored through EF as a 16-byte binary value. The logical definition key is separate from that persistent Id and is the value used to resolve an operation. Register exactly one definition storage module for an Axolotl engine instance; registering a second storage fails during composition.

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

## Mapping And Validation Providers

Operation definitions select optional pipeline providers. The core never references the selected implementation.

```yaml
input:
  validation:
    id: customer-input
    provider: buttermorph
    dsl: |
      validate {
        assert gt($source.quantity, 0): "Quantity must be positive"
      }

mapping:
  request:
    id: customer-outbound
    provider: buttermorph
    dsl: |
      target {
        customerName: $source.name
      }
```

For typed code-first pipelines, register explicit OctoMap and Crabalidator bindings. Their identifiers are referenced by the operation definition, while the source and destination types remain C# types:

```csharp
services.AddAxolotl()
    .UseOctoMap(mappings => mappings
        .Configure(registration => registration.AddProfile<CustomerProfile>())
        .Map<CreateCustomerRequest, CrmCustomerRequest>("customer-outbound"))
    .UseCrabalidator(validations => validations
        .Configure(registration => registration.AddValidator<CreateCustomerRequestValidator>())
        .Validate<CreateCustomerRequest>("customer-input"));
```

## Management And WebUI

Management works against the same store and decoder contracts used by execution:

```csharp
services.AddAxolotl()
    .UseYamlDefinitions()
    .UseFileSystemStorage(storage => storage.FromFiles("operations/*.yaml"))
    .UseManagement();
```

For an opt-in browser UI, add the WebUI module and explicitly map it. Host applications remain responsible for access control around this route.

```csharp
services.AddAxolotl()
    .UseYamlDefinitions()
    .UseFileSystemStorage(storage => storage.FromFiles("operations/*.yaml"))
    .UseWebUi();

app.MapAxolotlWebUi("/axolotl");
```

The UI lists, inspects, validates, saves, deletes, and tests operation definitions. The API sample maps it at `/axolotl/`.

## Samples

The console sample executes a code-first operation through dependency injection:

```bash
dotnet run --project samples/Axolotl.Sample/Axolotl.Sample.csproj --configuration Release --framework net8.0
```

The API sample exposes:

- `POST /customers`: code-first request bound by `[AxolotlOperation]`.
- `POST /orders`: definition-first HTTP execution by operation name.
- `POST /customers/lookup-soap`: definition-first SOAP execution by operation name.
- `/axolotl/`: definition management and operation test UI.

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
