# Iteration Roadmap

This roadmap keeps Axolotl.Mesh scoped as a .NET library. The goal is to move faster by slicing work into small, testable iterations that can be reviewed independently.

Status: implemented on the `docs/library-first-iteration-0` branch.

## Standing Rules

- Axolotl.Mesh remains a library package.
- No hosting, visual management, gateway, broker, scheduling, or administrative ownership is added to the core package.
- Every public type and public member must include XML documentation summaries.
- The package must generate XML documentation files for every target framework.
- Each iteration must include focused tests for the behavior it introduces.
- Secret values must never be stored in definitions, compiled operations, diagnostics, or test fixtures.
- The core package must not reference YAML, configuration, protocols, transports, or concrete adapter packages.
- Adapter-specific behavior must stay behind adapter contracts and configuration types in separate modules.
- Public APIs should be conservative until the first package contract is ready to stabilize.

## Iteration 1: In-Process Execution Abstractions

Goal: define the smallest execution surface that can invoke an adapter from a compiled operation and return a normalized result.

Status: implemented.

Deliverables:

- `IAxolotlExecutor` contract.
- Operation execution request model that carries a compiled operation, input payload, and context.
- Default executor skeleton that validates adapter kind, creates an adapter request, invokes the adapter, and maps adapter output into `OperationExecutionResult`.
- Adapter registry abstraction or resolver function for locating adapters by kind.
- Tests for successful execution, missing adapter, adapter validation failure, adapter execution failure, and cancellation.

Acceptance criteria:

- A compiled operation can be executed in-process through a fake adapter.
- Missing or mismatched adapter kinds return a normalized failure result.
- No HTTP-specific behavior is required for this iteration.
- All new public APIs have XML summaries and are emitted in XML docs.

## Iteration 2: HTTP Adapter Execution

Goal: implement the first real adapter while keeping HTTP isolated from the core operation model.

Status: implemented.

Deliverables:

- `HttpOperationAdapter`.
- Request construction from `HttpAdapterConfiguration`.
- Support for method, base URL, path, query parameters, headers, JSON body payload, and expected status codes.
- Secret resolution for HTTP base URL and headers.
- Timeout handling using `ExecutionPolicy`.
- Normalized adapter result with status code, response body, response headers, elapsed time, and redacted diagnostics.
- Tests using an in-memory or local HTTP handler.

Acceptance criteria:

- The `customers.create` sample can execute against a local test handler.
- Expected status codes produce success.
- Unexpected status codes produce `UnexpectedStatusCode`.
- Timeouts produce `Timeout`.
- Secret values do not appear in operation models, compiled operations, results, or diagnostics.

## Iteration 3: YAML Definition Source Module

Goal: make YAML a supported authoring input without forcing YAML dependencies or adapter schemas into unrelated consumers.

Decision: YAML lives in `Axolotl.Mesh.Yaml`. It retains `kind` and the raw `adapter` object as neutral configuration; it does not switch on or validate concrete adapter kinds.

Status: implemented.

Deliverables:

- `Axolotl.Mesh.Yaml` package with the YAML loader API for operation versions.
- Mapping from `docs/samples/customers.create.yaml` into existing C# models.
- Validation errors for malformed documents and missing universal fields.
- Adapter-neutral preservation of arbitrary adapter configuration.
- Tests for valid sample loading and invalid YAML diagnostics.

Acceptance criteria:

- The sample YAML loads into `OperationVersion`.
- Loaded YAML compiles into `CompiledOperation`.
- YAML parsing errors are structured and testable.
- YAML can load an adapter kind that is not known to the YAML module.

## Iteration 4: Mapping And Validation Extension Points

Goal: add library-owned extension points for validation and payload transformation without choosing a mapping engine yet.

Status: implemented.

Deliverables:

- Input validation abstraction.
- Output validation abstraction.
- Request mapping abstraction.
- Response mapping abstraction.
- Pass-through default implementations.
- Execution pipeline integration points.
- Tests proving each extension point can alter or reject the operation flow.

Acceptance criteria:

- The execution path supports validate-transform-execute-transform-validate.
- Mapping and validation failures return stable error codes.
- The default path remains usable without external Elysium integrations.
- Integrations such as ButterMorph can be added later without changing core execution contracts.

## Iteration 5: Policies, Redaction, And Diagnostics Hardening

Goal: make failures predictable and safe before expanding adapter coverage.

Status: implemented.

Decision: circuit breaker settings remain model-only in this slice. Retry and timeout behavior are executable now; circuit state management can be added later without changing the model.

Deliverables:

- Retry policy execution for retryable adapter failures.
- Backoff strategy calculation with deterministic test hooks.
- Circuit breaker model decision: model-only for now or executable behavior in this package.
- Redaction service for headers, metadata, and JSON body paths.
- Diagnostic model refinements for request, response, retry attempts, and elapsed time.
- Tests for retries, retry exhaustion, redacted diagnostics, and non-retryable failures.

Acceptance criteria:

- Retry behavior is deterministic under tests.
- Redacted fields are never returned in diagnostics.
- Retry exhaustion returns `RetryExhausted`.
- Public diagnostics are useful without leaking secrets.

## Iteration 6: Package Readiness

Goal: prepare the first usable prerelease package.

Status: implemented.

Deliverables:

- Public API review.
- README update with installed package usage.
- Minimal quickstart for C# model execution.
- Minimal quickstart for YAML loading if included.
- Changelog entries grouped by iteration.
- Package metadata review.
- XML documentation verification as part of the package checklist.

Acceptance criteria:

- `dotnet build`, `dotnet test`, and `dotnet pack` pass.
- The package includes XML docs for every target framework.
- The README shows one complete in-process example.
- The package is usable without any external infrastructure.
- Remaining known limitations are documented.

## Iteration 7: SOAP Adapter Capability

Goal: add a second adapter capability so operation execution is not shaped only around HTTP REST calls.

Status: implemented.

Deliverables:

- `SoapAdapterConfiguration` and `SoapOperationAdapter`.
- SOAP 1.1 and SOAP 1.2 request construction through the existing adapter contract.
- SOAP operation definitions that the YAML module preserves and the SOAP adapter interprets: endpoint, action, namespaces, envelope templates, auth, expected status codes, and body size limits.
- Builder registration through `AddAxolotl().UseSoap(...)`.
- Tests for envelope rendering, SOAP 1.1 headers, SOAP 1.2 content type, fault handling, YAML loading, validation, and dependency injection.
- API sample endpoint that executes a SOAP definition-first operation.

Acceptance criteria:

- SOAP execution uses the same executor and operation provider path as other operation kinds.
- SOAP-specific details stay inside the SOAP adapter configuration and implementation.
- The response is returned as raw XML for this slice; XML mapping can be introduced later through extension points.
- Public SOAP APIs have XML summaries and are emitted in XML docs.

## Iteration 8: Microkernel Module Boundaries

Goal: enforce Axolotl.Mesh as the core engine and keep all optional capabilities outside it.

Status: implemented.

Deliverables:

- `Axolotl.Mesh` contains only engine contracts, execution, request discovery, templating, and extension points.
- `Axolotl.Mesh.Configuration`, `Axolotl.Mesh.Yaml`, `Axolotl.Mesh.Http`, and `Axolotl.Mesh.Soap` are independently packable modules.
- Builder chaining composes modules through `AddAxolotl().UseRequests(...).UseConfiguration(...).UseYamlOperations(...).UseHttp().UseSoap()`.
- Adapter registration and template rendering dependencies are injected rather than reached through module-specific static paths.
- Focused test projects cover the core and each optional module, with the existing suite retained for cross-module integration behavior.

Acceptance criteria:

- The core project has no references to configuration, YAML, HTTP, SOAP, or concrete adapter packages.
- Each adapter module references the core only, never another adapter module.
- YAML remains neutral when presented with a new adapter kind.
- Build, tests, package generation, and both runnable samples succeed.

## Faster Work Strategy

To move faster without losing shape, keep iterations small and allow overlap only where contracts are already clear:

- Iteration 1 must land before Iteration 2.
- Iteration 2 and Iteration 3 can overlap after the executor request/result shape is stable.
- Iteration 4 can start once Iteration 1 exposes clear extension points.
- Iteration 5 should follow real HTTP execution so diagnostics are based on actual behavior.
- Iteration 6 should remain last and should mostly package, document, and stabilize what already exists.

Recommended commit cadence:

- One commit for contracts.
- One commit for implementation behavior.
- One commit for tests and documentation updates when the change is large.
- Keep commits smaller if public API review becomes difficult.
