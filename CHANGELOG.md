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

### Changed

- Changed the package identity to `Axolotl.Mesh` while keeping the existing single project structure.
- Refocused the README on Axolotl.Mesh as a .NET library instead of a platform surface.

## [v0.1.0] - 2026-10-07

### Added

- Added the initial Axolotl solution scaffold with one packable library project.
- Added build and release automation adapted from Mule.
- Added the release marker, changelog, README, shared build properties, and repository hygiene files.
- Kept the package project intentionally empty so no implementation code is carried over.
