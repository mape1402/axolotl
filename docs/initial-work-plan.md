# Initial Work Plan

This plan keeps Axolotl.Mesh scoped as a .NET library. The first goal is to define a stable contract surface before implementing any adapter behavior.

Status: Iteration 0 and the accelerated execution roadmap are implemented. The library now includes in-process execution, HTTP adapter execution, YAML loading, extension points, retry behavior, redaction, and package readiness documentation.

## Principles

- Build library primitives first.
- Keep the first package usable without Elysium integrations.
- Treat HTTP as the first adapter, not as the product.
- Keep protocol-specific configuration outside the core model.
- Store secret references only; never store secret values.
- Return normalized results and redacted diagnostics from the start.
- Avoid infrastructure assumptions in the core library.

## Phase 0.1: Package Identity

Decision to make before code:

- Keep the current project/package name as `Axolotl`.
- Rename the first package to `Axolotl.Mesh`.
- Keep `Axolotl` as the repo/solution name and create `Axolotl.Mesh` as the library package.

Recommended direction: keep the repository as `axolotl`, but make the first public library package `Axolotl.Mesh` before implementation starts.

## Phase 0.2: Core Models

Create the first model set:

- `OperationDefinition`
- `OperationVersion`
- `CompiledOperation`
- `OperationExecutionContext`
- `OperationExecutionResult`
- `OperationExecutionStatus`
- `OperationError`
- `SecretReference`
- `ExecutionPolicy`
- `RedactionPolicy`

Done when:

- The models can represent the `customers.create` sample.
- The models are serializable without custom infrastructure.
- The model names clearly communicate library behavior.

## Phase 0.3: Adapter Contracts

Create the adapter abstraction:

- `IAxolotlOperationAdapter`
- `AdapterExecutionRequest`
- `AdapterExecutionResult`
- `AdapterValidationResult`
- `AdapterCapability`

Done when:

- HTTP can be modeled as one adapter kind.
- Future adapters do not require changing the core operation model.
- Adapter validation can report structured errors.

## Phase 0.4: Compilation

Define how an editable operation version becomes a compiled operation.

Create:

- `IOperationCompiler`
- `OperationCompileResult`
- Deterministic checksum generation.
- Capability requirement collection.
- Secret requirement collection.

Done when:

- The same input produces the same checksum.
- Secret references remain references.
- Adapter configuration is preserved without leaking into unrelated core fields.

## Phase 0.5: HTTP Configuration Draft

Define the first HTTP adapter configuration model:

- Method.
- Base URL.
- Path.
- Query parameters.
- Headers.
- Body mapping reference.
- Expected status codes.
- Auth reference shape.
- Request and response limits.

Done when:

- The YAML sample can be represented in C#.
- Sensitive headers can be redacted by policy.
- Expected status code handling can be described without executing HTTP yet.

## Phase 0.6: YAML Sample

Add a sample definition for `customers.create`.

Done when:

- The sample reads as a real external operation.
- It includes secret references, mappings, validation references, policy, and redaction.
- It does not imply any hosting or administrative surface.

## Phase 0.7: Tests

Start with contract tests only:

- Model serialization.
- YAML parse shape.
- Compile result.
- Checksum stability.
- Secret redaction.
- Error taxonomy values.

Done when:

- Tests prove the contract can support the first HTTP slice.
- No network calls are required.

## First Implementation Slice

After Iteration 0, build the first executable slice:

```text
YAML definition -> C# model -> compiled operation -> HTTP adapter -> normalized result
```

This slice should stay in-process and library-owned. Applications decide where and when to call it.

## Next Roadmap

The accelerated multi-iteration plan lives in [iteration-roadmap.md](iteration-roadmap.md). It breaks the post-Iteration 0 work into small library-only increments for execution abstractions, HTTP adapter behavior, YAML loading, mapping and validation extension points, diagnostics hardening, and package readiness.
