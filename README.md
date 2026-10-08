# Axolotl.Mesh

Axolotl.Mesh is a .NET library for defining and executing external operations from application code.

It gives applications a consistent way to describe an operation, validate input, transform payloads, execute a protocol adapter, normalize the result, and return redacted diagnostics.

```text
input -> validate -> transform -> execute adapter -> validate -> transform -> output
```

HTTP is the first adapter, but the library shape should not be tied to HTTP. The contract is the product; protocols are adapters.

## Package

The repository currently builds one package:

```text
Axolotl.Mesh
```

The package targets `net8.0`, `net9.0`, and `net10.0`. XML documentation files are generated for every target framework and are included in the NuGet package.

## Scope

Axolotl.Mesh is a library. It should provide primitives that can be used inside services, workers, APIs, tests, and other Elysium components.

Axolotl.Mesh owns:

- Operation definition models.
- Versioned operation shape.
- A compiled immutable operation model.
- Adapter contracts.
- In-process operation execution.
- Request and response transformation hooks.
- Validation hooks.
- Secret reference and secret resolver abstractions.
- Execution policy models for timeout, retry, backoff, and circuit breaker behavior.
- Normalized execution results.
- Error taxonomy.
- Redacted diagnostics.
- YAML loading as an optional authoring input.

Axolotl.Mesh does not own:

- Application hosting.
- Visual management surfaces.
- Workflow orchestration.
- Gateway routing.
- Broker transport.
- Durable scheduling primitives.
- Inbox/outbox primitives.
- Long-term operation registry ownership.
- External contract ownership.

Those concerns can integrate with Axolotl.Mesh through optional packages, but they are not part of the first library surface.

## Elysium Fit

Axolotl.Mesh should compose with the Elysium ecosystem without absorbing it.

| Elysium piece | Relationship |
| --- | --- |
| ButterMorph | Optional mapping and validation adapter |
| Mule | Optional durable execution integration |
| SquirrelBox | Optional idempotency integration |
| Krackend | Optional orchestration task integration |
| Pigeon | Optional messaging adapter |
| KnOwl | Optional contract reference integration |
| Charon | Stays responsible for routing and gateway concerns |

The core package should remain useful without these integrations.

## Core Concepts

### Operation Definition

A logical operation such as `customers.create`, `tax-regime.lookup`, or `invoice.submit`.

Typical fields:

- `key`
- `name`
- `description`
- `kind`
- `owner`
- `tags`
- `currentVersion`
- `status`

### Operation Version

A versioned operation shape. This is where the operation contract, mappings, adapter configuration, policies, and secret requirements are described.

Typical fields:

- `operationKey`
- `version`
- `status`
- `inputContract`
- `outputContract`
- `requestMapping`
- `responseMapping`
- `validation`
- `adapterConfiguration`
- `executionPolicy`
- `secretRequirements`
- `metadata`

Suggested lifecycle:

```text
Draft -> Ready -> Deprecated -> Archived
```

The lifecycle should stay simple at the library level. Applications can impose stricter review or approval rules around it.

### Compiled Operation

An immutable, serializable execution model created from an operation version.

This is the object the execution pipeline should use. It should contain every value needed to execute the operation except actual secret values.

Contents:

- Operation key and version.
- Operation kind.
- Input and output contract snapshots or references.
- Validation snapshots or references.
- Request and response mapping snapshots or references.
- Adapter configuration.
- Execution policy.
- Required secret references.
- Required capabilities.
- Deterministic checksum.
- Metadata.

### Operation Execution Context

Per-call data provided by application code.

Typical fields:

- Correlation id.
- Causation id.
- Idempotency key.
- Caller metadata.
- Cancellation token.
- Optional execution mode flags.

### Operation Execution Result

The normalized result returned by the library.

Typical fields:

- Status.
- Output payload.
- Adapter status.
- Duration.
- Retry attempts.
- Error code.
- Error classification.
- Redacted diagnostics.

## Adapter Contract

Every protocol or execution type should implement a common adapter contract.

Conceptual shape:

```csharp
public interface IAxolotlOperationAdapter
{
    string Kind { get; }

    ValueTask<AdapterValidationResult> ValidateAsync(
        CompiledOperation operation,
        CancellationToken cancellationToken);

    ValueTask<AdapterExecutionResult> ExecuteAsync(
        AdapterExecutionRequest request,
        CancellationToken cancellationToken);
}
```

Initial operation kinds:

| Kind | Priority | Notes |
| --- | --- | --- |
| `http` | V1 | First adapter |
| `graphql` | Later | Can reuse HTTP transport with GraphQL-specific configuration |
| `grpc` | Later | Unary first |
| `messaging` | Later | Pigeon-backed publish and request/reply |
| `sql` | Later | Parameterized read/write operations |
| `file` | Later | SFTP, blob, local, or S3-style operations |
| `soap` | Later | Legacy integration adapter |
| `plugin` | Later | Controlled extension adapter |

## Execution Pipeline

Recommended in-process pipeline:

```text
1. Receive compiled operation and input
2. Create execution context
3. Validate input
4. Transform input into adapter request
5. Resolve secrets
6. Validate adapter request
7. Execute adapter through policy
8. Capture adapter result
9. Validate adapter response
10. Transform response into output
11. Validate output
12. Return normalized result
```

Pipeline extension points:

- Before input validation.
- After input validation.
- Before adapter execution.
- After adapter execution.
- Before result return.
- On failure.
- On retry.

The default executor now exposes the first in-process execution path through:

- `IOperationExecutor`
- `DefaultOperationExecutor`
- `IOperationAdapterResolver`
- `OperationAdapterRegistry`
- `IOperationPayloadMapper`
- `IOperationPayloadValidator`
- `IRedactionService`
- `IRetryDelayStrategy`

The default mapper and validator are pass-through implementations, so applications can start with the built-in path and add stricter behavior only where needed.

Applications should consume these services through interfaces. `Axolotl.Mesh` includes one composition entry point and capability methods:

```csharp
services
    .AddAxolotl()
    .UseOperations(operations => operations.FromYamlFiles("operations/*.yaml"))
    .UseButterMorph()
    .UseHttp();
```

`UseHttp()` registers the HTTP capability only. Operation URLs, paths, headers, auth, config values, and secrets belong in operation configuration, not in the HTTP service registration.

`UseButterMorph()` is the composition hook for ButterMorph-backed mapper and validator bridges. The core package keeps mapping and validation behind `IOperationPayloadMapper` and `IOperationPayloadValidator` so ButterMorph can own contract interpretation without forcing Axolotl to implement that logic itself.

The HTTP adapter supports templated URLs, query parameters, headers, and JSON request bodies. Templates can read from input payloads, execution context, caller metadata, and resolved secret references:

```text
${input.customerId}
${context.correlationId}
${metadata.source}
${secret.provider.key}
```

Built-in HTTP authentication modes include bearer token, basic authentication, API key header, and API key query parameter. Response handling normalizes JSON, text, and empty bodies while enforcing optional request and response size limits.

## Security And Secrets

Secret references should use explicit expressions:

```text
${secret.provider.key}
${env.NAME}
${config:path}
```

Rules:

- Operation definitions may contain secret references, never secret values.
- Compiled operations may contain secret references, never secret values.
- Secret resolution happens at execution time.
- `${config:path}` resolves from `IConfiguration` when configuration is registered in the application service collection.
- `${env.NAME}` resolves from environment variables.
- Logs and diagnostics must redact configured headers and JSON paths.
- Secret providers should be pluggable.

## Error Taxonomy

Initial error groups:

- `ValidationFailed`
- `MappingFailed`
- `SecretResolutionFailed`
- `AdapterConfigurationInvalid`
- `AdapterExecutionFailed`
- `Timeout`
- `RetryExhausted`
- `CircuitOpen`
- `UnexpectedStatusCode`
- `ResponseParsingFailed`
- `OutputValidationFailed`
- `CapabilityMissing`

Each error should expose:

- Stable code.
- Message.
- Retryable flag.
- Metadata.
- Redacted diagnostics.

## Iteration 0: Library Contract Spike

Goal: define the smallest stable library surface before implementing HTTP execution.

Deliverables:

- Operation definition model draft.
- Operation version model draft.
- Compiled operation model draft.
- Operation execution context draft.
- Operation execution result draft.
- Adapter interface draft.
- HTTP adapter configuration draft.
- Secret reference model draft.
- Execution policy model draft.
- Error taxonomy draft.
- One sample operation represented as YAML and C#.

Acceptance criteria:

- A complete sample operation can be represented as YAML.
- The same sample can be represented as C# models.
- The C# model can be converted into a compiled operation.
- The compiled operation has a deterministic checksum.
- Secret values are never stored in definitions or compiled operations.
- Adapter-specific configuration is isolated from the core model.
- The library scope is clear and does not require external infrastructure.

## Recommended First Slice

The first executable slice is now implemented:

1. Define a YAML operation.
2. Load it into C# models.
3. Compile it into an immutable operation.
4. Execute it through an HTTP adapter.
5. Return a normalized result.
6. Redact sensitive diagnostics.
7. Test it against a local HTTP test server.

Sample scenario:

```text
Input customer payload -> transform -> POST /customers -> transform response -> output customer id
```

## Quickstart

Create and execute an HTTP operation through the Axolotl builder:

```csharp
using System.Text.Json.Nodes;
using Axolotl.Mesh;
using Axolotl.Mesh.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

IServiceCollection services = new ServiceCollection();

services
    .AddAxolotl()
    .UseOperations(operations => operations.FromYamlFiles("operations/*.yaml"))
    .UseButterMorph()
    .UseHttp();

using var serviceProvider = services.BuildServiceProvider();

IOperationProvider operationProvider = serviceProvider.GetRequiredService<IOperationProvider>();
IOperationExecutor executor = serviceProvider.GetRequiredService<IOperationExecutor>();

CompiledOperation operation = await operationProvider.GetAsync("customers.create")
    ?? throw new InvalidOperationException("Operation was not found.");

var result = await executor.ExecuteAsync(new OperationExecutionRequest
{
    Operation = operation,
    Context = new OperationExecutionContext
    {
        CorrelationId = "sample-correlation",
        Metadata = new Dictionary<string, string>
        {
            ["source"] = "quickstart"
        }
    },
    Input = new JsonObject
    {
        ["id"] = "cust-001",
        ["name"] = "Ada"
    }
});
```

Applications can replace `ISecretResolver`, `IOperationPayloadMapper`, and `IOperationPayloadValidator` through dependency injection or through the ButterMorph builder hook.


## YAML Draft

Example HTTP operation:

```yaml
key: customers.create
version: 1.0.0
kind: http
name: Create customer

input:
  schema: customers.create.input.v1
  validation: customers.create.input-validation.v1

output:
  schema: customers.create.output.v1
  validation: customers.create.output-validation.v1

mapping:
  request: customers.create.request-map.v1
  response: customers.create.response-map.v1

adapter:
  method: POST
  baseUrl: ${config:ExternalApis:Crm:BaseUrl}
  path: /external/crm/customers/${input.id}
  query:
    source: ${metadata.source}
    trace: ${context.correlationId}
  headers:
    Content-Type: application/json
    X-Correlation-Id: ${context.correlationId}
  body:
    externalId: ${input.id}
    name: ${input.name}
    source: ${metadata.source}
    correlationId: ${context.correlationId}
  auth:
    mode: bearer
    token: ${config:ExternalApis:Crm:AccessToken}
  expectedStatusCodes: [200, 201]
  requestBodySizeLimitBytes: 4096
  responseBodySizeLimitBytes: 4096

execution:
  timeoutMs: 10000
  retry:
    attempts: 3
    strategy: exponential
    initialDelayMs: 250
    maxDelayMs: 5000
    jitterRatio: 0.1

redaction:
  headers:
    - Authorization
  bodyPaths:
    - $.password
    - $.token
```

## Current Repository State

This repository currently contains the Iteration 0 library contract spike:

```text
src/
  Axolotl/
    OperationDefinition.cs
    OperationVersion.cs
    CompiledOperation.cs
    OperationExecutionContext.cs
    OperationExecutionResult.cs
    Security/
    Adapters/
    Compilation/
    Http/
    Operations/
    DependencyInjection/
tests/
  Axolotl.Tests/
samples/
  Axolotl.Sample/
  Axolotl.Sample.Api/
docs/
  samples/
    customers.create.yaml
```

The project builds a single package, `Axolotl.Mesh`, from the existing `src/Axolotl` project. The current code includes contract models, deterministic compilation, in-process execution, operation loading, HTTP adapter execution, YAML loading, mapping and validation extension points, retry policy execution, and redacted diagnostics.

## Build

```bash
dotnet restore Axolotl.sln
dotnet build Axolotl.sln --configuration Release
dotnet test Axolotl.sln --configuration Release
dotnet pack Axolotl.sln --configuration Release --output ./nupkgs
```

## Sample

The repository includes a console sample at `samples/Axolotl.Sample`.

The sample loads `docs/samples/customers.create.yaml`, compiles it, executes it through the HTTP adapter with a local deterministic handler, validates the normalized output, and verifies that secret values are redacted from diagnostics. It uses dependency injection from startup and consumes Axolotl.Mesh through interfaces.

```bash
dotnet run --project samples/Axolotl.Sample/Axolotl.Sample.csproj --configuration Release --framework net8.0
```

The repository also includes a more complete API sample at `samples/Axolotl.Sample.Api`.

The API sample exposes `/customers` and `/orders`, loads operations from `operations/*.yaml`, resolves external HTTP settings from `appsettings.json`, and uses Axolotl to call local fake CRM endpoints under `/external/crm/...`.

```bash
dotnet run --project samples/Axolotl.Sample.Api/Axolotl.Sample.Api.csproj --configuration Release --framework net8.0 --urls http://localhost:5088
```

Example request:

```bash
curl -X POST http://localhost:5088/customers \
  -H "Content-Type: application/json" \
  -d "{\"customerId\":\"cust-100\",\"name\":\"Ada Lovelace\"}"
```

## Current Limitations

- Circuit breaker settings are model-only in this prerelease slice; retry and timeout behavior are executable.
- The built-in mapper and validator are pass-through defaults. Applications can replace them through the builder or through dependency injection.
- YAML loading is included in the single package for now. A separate YAML package can be reconsidered before a stable release.

## Release

1. Add release notes under a version heading in `CHANGELOG.md`.
2. Update `.release` with the matching tag, such as `v0.1.0`.
3. Merge the change to `main`.

The workflow creates a release branch, tags the commit, publishes the GitHub release, and pushes the NuGet package when trusted publishing is configured.
