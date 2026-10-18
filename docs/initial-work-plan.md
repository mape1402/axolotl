# Initial Work Plan

This document preserves the design decisions that guided the first Axolotl.Mesh implementation. The completed delivery sequence is recorded in [Delivery Roadmap](iteration-roadmap.md).

## Product Boundary

Axolotl.Mesh is a library that executes operations. It does not impose business names, hosting infrastructure, persistence providers, protocol choices, authorization, scheduling, or application ownership models.

An application may use Axolotl for an external call, an internal action, or any other executable operation. Those semantics belong to the application; Axolotl resolves a definition, compiles it, applies configured pipeline services, and dispatches it to an adapter.

## Core Flow

```text
Proxy request -> operation resolver -> raw definition store -> format decoder
    -> compiler -> execution pipeline -> adapter -> normalized result
```

The code-first proxy selects an operation through an attribute on a typed request. The definition-first proxy selects an operation by name. Both paths converge before adapter dispatch.

## Module Boundaries

- **Core:** contracts, compiler, resolver, executor, policies, templating, redaction, and extension points.
- **Definition decoding:** formats such as YAML.
- **Storage:** raw document persistence such as file system or provider-neutral Entity Framework Core.
- **Adapters:** protocol or capability implementations such as HTTP and SOAP.
- **Mapping and validation:** optional provider modules such as ButterMorph, OctoMap, and Crabalidator.
- **Observability:** optional tracing and metrics observer.
- **Management and WebUI:** optional definition administration services and explicit host-mapped UI.

No optional module is referenced by the core package, and adapter modules never depend on another adapter module.

## Safety And Performance Decisions

- Definitions store references to secrets, never resolved secret values.
- Diagnostics are redacted before they reach callers or observers.
- The resolver caches compiled operations and invalidates them after managed writes or deletes.
- Entity Framework Core storage creates short-lived Axolotl-owned contexts from the provider configuration registered for the host context. The host context does not inherit from an Axolotl context or contain Axolotl entities.
- The public execution API is typed where application code is typed; generic payload handling is confined to the engine boundary.
- Request discovery occurs during service registration rather than through per-execution reflection.

## Completion Criteria

The initial scope is complete when the solution builds, all samples run through dependency injection, packages pack successfully, every public API produces XML documentation, and all authored lines and branches are covered by tests.
