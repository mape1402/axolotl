namespace Axolotl.Mesh;

public sealed record CompiledOperation
{
    public required string OperationKey { get; init; }

    public required string Version { get; init; }

    public required string Kind { get; init; }

    public OperationContractReference? InputContract { get; init; }

    public OperationContractReference? OutputContract { get; init; }

    public OperationMappingReference? RequestMapping { get; init; }

    public OperationMappingReference? ResponseMapping { get; init; }

    public OperationValidationReference[] Validations { get; init; } = [];

    public required AdapterConfiguration AdapterConfiguration { get; init; }

    public ExecutionPolicy ExecutionPolicy { get; init; } = new();

    public SecretReference[] RequiredSecrets { get; init; } = [];

    public string[] RequiredCapabilities { get; init; } = [];

    public RedactionPolicy RedactionPolicy { get; init; } = new();

    public Dictionary<string, string> Metadata { get; init; } = [];

    public required string Checksum { get; init; }
}
