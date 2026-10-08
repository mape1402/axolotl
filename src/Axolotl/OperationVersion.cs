namespace Axolotl.Mesh;

public sealed record OperationVersion
{
    public required string OperationKey { get; init; }

    public required string Version { get; init; }

    public OperationVersionStatus Status { get; init; } = OperationVersionStatus.Draft;

    public required string Kind { get; init; }

    public OperationContractReference? InputContract { get; init; }

    public OperationContractReference? OutputContract { get; init; }

    public OperationMappingReference? RequestMapping { get; init; }

    public OperationMappingReference? ResponseMapping { get; init; }

    public OperationValidationReference[] Validations { get; init; } = [];

    public required AdapterConfiguration AdapterConfiguration { get; init; }

    public ExecutionPolicy ExecutionPolicy { get; init; } = new();

    public SecretReference[] SecretRequirements { get; init; } = [];

    public RedactionPolicy RedactionPolicy { get; init; } = new();

    public Dictionary<string, string> Metadata { get; init; } = [];
}

public enum OperationVersionStatus
{
    Draft,
    Ready,
    Deprecated,
    Archived
}
