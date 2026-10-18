# Changelog

All notable changes to Axolotl will be documented in this file.

## [Unreleased]

### Added

- Added storage-agnostic operation definition contracts, compiled operation resolution, and cache invalidation.
- Added file system and provider-neutral Entity Framework Core operation definition storage modules.
- Added YAML definition decoder registration separate from definition storage.
- Added mapping and validation provider registries plus optional ButterMorph, OctoMap, and Crabalidator modules.
- Added OpenTelemetry-compatible execution tracing and metrics through an optional observer module.
- Added operation definition management services and an opt-in WebUI with definition and test APIs.
- Added integration coverage for storage, resolution, management, ButterMorph, OctoMap, Crabalidator, observability, and WebUI.
- Added an enforced 100% line and branch coverage gate for authored source code.

- Added Iteration 0 library contracts for operation definitions, versions, compiled operations, execution context/results, errors, policies, and redaction.
- Added adapter contracts, adapter execution/validation result models, and adapter capability primitives.
- Added secret reference parsing/extraction plus the `ISecretResolver` abstraction.
- Added deterministic operation compilation with checksum, required capability collection, and secret reference collection.
- Added the initial HTTP adapter configuration draft.
- Added a `customers.create` YAML sample and contract tests for the Iteration 0 acceptance criteria.
- Added XML documentation generation and summaries for the public contract surface.
- Added an initial library-first work plan for the Axolotl.Mesh contract spike.
- Added in-process execution through `IAxolotlExecutor`, `DefaultOperationExecutor`, adapter resolution, and normalized execution results.
- Added mapping and validation extension points with pass-through defaults.
- Added HTTP operation execution through `HttpOperationAdapter`.
- Added YAML loading through `OperationYamlLoader`.
- Added retry execution, retry exhaustion handling, redaction services, and HTTP diagnostics.
- Added package readiness documentation and quickstart examples.
- Added a runnable `Axolotl.Sample` console project that verifies YAML loading, compilation, HTTP execution, normalized output, and diagnostic redaction.
- Added dependency injection registration helpers for core Axolotl.Mesh services and the HTTP adapter.
- Added HTTP template expansion for paths, query parameters, headers, and JSON body templates.
- Added HTTP authentication support for bearer, basic, API key header, and API key query modes.
- Added HTTP response normalization for JSON, text, and empty responses with request and response body size limits.
- Added configurable HTTP client registration through the dependency injection helper.
- Added the clean `AddAxolotl().Use...` builder composition API.
- Added default resolution for `${config:...}` and `${env...}` references.
- Added a more complete `Axolotl.Sample.Api` project that exposes HTTP endpoints and consumes configured operations through Axolotl.
- Added the default operation payload serializer for converting application models into the internal payload representation.
- Added `IAxolotlExecutor`, `IAxolotlRequest<TResponse>`, and `AxolotlOperationAttribute` for code-first operation execution.
- Added definition-first execution through `IAxolotlExecutor.ExecuteAsync(string operationName, object? payload, ...)`.
- Added request assembly scanning through `UseRequests(...).FromAssembly(...)`.
- Added SOAP operation execution through `SoapOperationAdapter`.
- Added `UseSoap(...)` builder registration with configurable `HttpClient` setup.
- Added SOAP operation definitions with adapter-owned endpoint, action, namespaces, envelope, auth, expected status code, and body size limit settings.
- Added a SOAP definition-first sample endpoint in `Axolotl.Sample.Api`.

### Changed

- Split the library into the `Axolotl.Mesh` core package plus optional Configuration, YAML, HTTP, and SOAP modules.
- Changed the core package to depend only on dependency-injection abstractions; it no longer references configuration, YAML, HTTP, SOAP, or adapter-specific packages.
- Changed YAML loading to preserve adapter-neutral configuration and defer its interpretation to the selected adapter module.
- Changed request discovery to `UseRequests(...)` and YAML source registration to `UseYamlDefinitions(...)`.
- Refocused the README on Axolotl.Mesh as a .NET library instead of a platform surface.
- Changed XML documentation coverage from convention to enforced build rule for public APIs.
- Changed the runnable sample to exercise dependency-injected HTTP configuration with path, query, header, body, and auth templating.
- Changed samples and documentation to compose `AddAxolotl()` with request discovery, definition decoding, definition storage, and adapters.
- Changed the samples to demonstrate one code-first operation and one definition-first operation.
- Removed the temporary `OperationRequest<TInput>` execution API from the public path.
- Changed HTTP and SOAP template rendering to share the same input, metadata, context, and secret resolution rules.
- Changed Entity Framework Core definition storage to use `IDbContextFactory<TDbContext>` so it remains compatible with singleton engine services.
- Changed file-system definition identifiers to be root-relative so management and WebUI round trips use stable IDs.
- Removed the legacy operation-provider path in favor of the storage, decoder, and resolver pipeline.

## [v0.1.0] - 2026-10-07

### Added

- Added the initial Axolotl solution scaffold with one packable library project.
- Added build and release automation adapted from Mule.
- Added the release marker, changelog, README, shared build properties, and repository hygiene files.
- Kept the package project intentionally empty so no implementation code is carried over.
