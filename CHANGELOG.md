# Changelog

All notable changes to Axolotl will be documented in this file.

## [Unreleased]

### Added

- Added Iteration 0 library contracts for operation definitions, versions, compiled operations, execution context/results, errors, policies, and redaction.
- Added adapter contracts, adapter execution/validation result models, and adapter capability primitives.
- Added secret reference parsing/extraction plus the `ISecretResolver` abstraction.
- Added deterministic operation compilation with checksum, required capability collection, and secret reference collection.
- Added the initial HTTP adapter configuration draft.
- Added a `customers.create` YAML sample and contract tests for the Iteration 0 acceptance criteria.
- Added XML documentation generation and summaries for the public contract surface.
- Added an initial library-first work plan for the Axolotl.Mesh contract spike.
- Added in-process execution through `IOperationExecutor`, `DefaultOperationExecutor`, adapter resolution, and normalized execution results.
- Added mapping and validation extension points with pass-through defaults.
- Added HTTP operation execution through `HttpOperationAdapter`.
- Added YAML loading through `OperationYamlLoader`.
- Added retry execution, retry exhaustion handling, redaction services, and HTTP diagnostics.
- Added package readiness documentation and quickstart examples.
- Added a runnable `Axolotl.Sample` console project that verifies YAML loading, compilation, HTTP execution, normalized output, and diagnostic redaction.
- Added dependency injection registration helpers for core Axolotl.Mesh services and the HTTP adapter.

### Changed

- Changed the package identity to `Axolotl.Mesh` while keeping the existing single project structure.
- Refocused the README on Axolotl.Mesh as a .NET library instead of a platform surface.
- Changed XML documentation coverage from convention to enforced build rule for public APIs.

## [v0.1.0] - 2026-10-07

### Added

- Added the initial Axolotl solution scaffold with one packable library project.
- Added build and release automation adapted from Mule.
- Added the release marker, changelog, README, shared build properties, and repository hygiene files.
- Kept the package project intentionally empty so no implementation code is carried over.
