namespace Axolotl.Mesh;

/// <summary>
/// Represents an immutable operation shape that is ready for in-process execution.
/// </summary>
public sealed record CompiledOperation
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
    /// Gets the adapter kind used by the operation.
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
    /// Gets validation references or snapshots used by the operation.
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
    /// Gets secret references required by the operation.
    /// </summary>
    public SecretReference[] RequiredSecrets { get; init; } = [];

    /// <summary>
    /// Gets capabilities required to execute the operation.
    /// </summary>
    public string[] RequiredCapabilities { get; init; } = [];

    /// <summary>
    /// Gets the redaction policy used for diagnostics.
    /// </summary>
    public RedactionPolicy RedactionPolicy { get; init; } = new();

    /// <summary>
    /// Gets operation metadata.
    /// </summary>
    public Dictionary<string, string> Metadata { get; init; } = [];

    /// <summary>
    /// Gets the deterministic checksum of the compiled operation content.
    /// </summary>
    public required string Checksum { get; init; }
}
