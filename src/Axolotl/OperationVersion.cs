namespace Axolotl.Mesh;

/// <summary>
/// Describes a versioned operation shape that can be compiled for execution.
/// </summary>
public sealed record OperationVersion
{
    /// <summary>
    /// Gets the stable operation key.
    /// </summary>
    public required string OperationKey { get; init; }

    /// <summary>
    /// Gets the operation version.
    /// </summary>
    public required string Version { get; init; }

    /// <summary>
    /// Gets the version status.
    /// </summary>
    public OperationVersionStatus Status { get; init; } = OperationVersionStatus.Draft;

    /// <summary>
    /// Gets the adapter kind used by this version.
    /// </summary>
    public required string Kind { get; init; }

    /// <summary>
    /// Gets the input contract reference or snapshot.
    /// </summary>
    public OperationContractReference? InputContract { get; init; }

    /// <summary>
    /// Gets the output contract reference or snapshot.
    /// </summary>
    public OperationContractReference? OutputContract { get; init; }

    /// <summary>
    /// Gets the request mapping reference or snapshot.
    /// </summary>
    public OperationMappingReference? RequestMapping { get; init; }

    /// <summary>
    /// Gets the response mapping reference or snapshot.
    /// </summary>
    public OperationMappingReference? ResponseMapping { get; init; }

    /// <summary>
    /// Gets validation references or snapshots.
    /// </summary>
    public OperationValidationReference[] Validations { get; init; } = [];

    /// <summary>
    /// Gets the adapter-specific configuration.
    /// </summary>
    public required AdapterConfiguration AdapterConfiguration { get; init; }

    /// <summary>
    /// Gets the execution policy.
    /// </summary>
    public ExecutionPolicy ExecutionPolicy { get; init; } = new();

    /// <summary>
    /// Gets explicitly declared secret requirements.
    /// </summary>
    public SecretReference[] SecretRequirements { get; init; } = [];

    /// <summary>
    /// Gets the redaction policy used for diagnostics.
    /// </summary>
    public RedactionPolicy RedactionPolicy { get; init; } = new();

    /// <summary>
    /// Gets operation version metadata.
    /// </summary>
    public Dictionary<string, string> Metadata { get; init; } = [];
}

/// <summary>
/// Lists statuses for operation versions.
/// </summary>
public enum OperationVersionStatus
{
    /// <summary>
    /// The operation version is being drafted.
    /// </summary>
    Draft,

    /// <summary>
    /// The operation version is ready for use.
    /// </summary>
    Ready,

    /// <summary>
    /// The operation version is deprecated.
    /// </summary>
    Deprecated,

    /// <summary>
    /// The operation version is archived.
    /// </summary>
    Archived
}
