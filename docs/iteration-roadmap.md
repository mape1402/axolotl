# Delivery Roadmap

Axolotl.Mesh is a modular .NET operation-execution library. This completed roadmap records the ten implementation iterations that form the current package set. It is deliberately technology-neutral at the core: protocols, storage, mapping, validation, observability, and user interfaces are opt-in modules.

## Architecture Rules

- `Axolotl.Mesh` owns only execution contracts, compilation, dispatch, proxy APIs, policies, and extension points.
- Operation definitions are raw documents until a decoder turns them into an `OperationVersion`.
- The engine dispatches a compiled operation through an adapter selected by `kind`; it has no protocol-specific behavior.
- Storage, decoders, adapters, mappers, validators, secret resolvers, and observers are replaceable dependency-injection services.
- Typed public APIs remain typed. JSON is an internal interchange representation for generic execution only.
- Every public API has XML documentation, and every package emits XML documentation files.
- Definitions retain secret references only. Resolved secret values are redacted from errors and diagnostics.

## Iteration 1: Core Contracts

**Status:** Complete.

- Added operation definitions, compiled operations, execution contexts, results, errors, policies, capabilities, checksums, and redaction contracts.
- Added compiler validation, deterministic checksum generation, required-capability discovery, and secret-reference discovery.
- Added adapter, mapping, validation, template rendering, secret resolution, and observer abstractions.

## Iteration 2: Engine And Proxy API

**Status:** Complete.

- Added the adapter-agnostic execution engine and normalized execution result model.
- Added code-first request discovery through `IAxolotlRequest<TResponse>` and `AxolotlOperationAttribute`.
- Added definition-first and typed proxy overloads with optional typed or untyped metadata.
- Added retry, timeout, cancellation, mapping, validation, redaction, and observer pipeline behavior.

## Iteration 3: Definition Decoding

**Status:** Complete.

- Added the `IOperationDefinitionDecoder` abstraction and decoder registry.
- Added `Axolotl.Mesh.Yaml`, which translates YAML into neutral operation models without understanding adapter schemas.
- Added definition validation diagnostics for malformed YAML and missing universal fields.

## Iteration 4: Definition Storage And Resolution

**Status:** Complete.

- Added storage-agnostic read, write, and deletion contracts for raw definitions.
- Added the compiled-operation resolver with decoder selection, revision-aware caching, and invalidation.
- Added the file-system storage module and provider-neutral Entity Framework Core storage module.
- Ensured the Entity Framework Core module creates short-lived Axolotl-owned contexts so singleton engine services never capture a scoped context or modify the host context model.

## Iteration 5: HTTP Adapter

**Status:** Complete.

- Added an HTTP adapter as an optional module, with templated endpoints, query parameters, headers, bodies, authentication, response limits, expected-status handling, and redacted diagnostics.
- Kept HTTP configuration entirely inside the HTTP module and operation definition.

## Iteration 6: SOAP Adapter

**Status:** Complete.

- Added an optional SOAP 1.1 and SOAP 1.2 adapter module.
- Added endpoint, action, namespace, envelope, authentication, status, body-limit, and fault handling within the SOAP boundary.
- Preserved raw XML output so output transformation remains a pluggable mapping concern.

## Iteration 7: Mapping And Validation Providers

**Status:** Complete.

- Added provider registries and mapping/validation references in operation definitions.
- Added optional ButterMorph support for definition-driven transformations and validation.
- Added optional OctoMap and Crabalidator support for typed code-first transformations and validation.
- Kept all provider selections behind core contracts; applications install only the providers they need.

## Iteration 8: Observability And Diagnostics

**Status:** Complete.

- Added an opt-in OpenTelemetry-compatible observer module for execution traces and metrics.
- Hardened diagnostics, retry reporting, and redaction to prevent secret disclosure.
- Added deterministic execution and failure tests for pipeline stages and policy behavior.

## Iteration 9: Management And WebUI

**Status:** Complete.

- Added a management module for listing, inspecting, validating, saving, deleting, and invalidating operation definitions.
- Added an opt-in WebUI module that maps management and operation-test endpoints only when the host explicitly calls `MapAxolotlWebUi`.
- Kept authorization, hosting, persistence choice, and business semantics under application ownership.

## Iteration 10: Delivery Hardening

**Status:** Complete.

- Added console and API samples that compose modules through dependency injection.
- Added package metadata, release automation, XML documentation generation, and NuGet packing checks.
- Added complete line and branch coverage verification through `eng/verify-coverage.ps1` and the build workflow.
- Verified builds, tests, samples, package output, and coverage before the final delivery commit.

## Verification

Run the full delivery gate from the repository root:

```powershell
./eng/verify-coverage.ps1
dotnet pack Axolotl.sln --configuration Release --no-build --output ./nupkgs
```

The coverage gate excludes only compiler-generated `*.g.cs` files and fails unless line and branch coverage are both exactly 100%.
