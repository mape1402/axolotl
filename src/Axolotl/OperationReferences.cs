using System.Text.Json.Nodes;

namespace Axolotl.Mesh;

/// <summary>
/// References or snapshots an operation contract.
/// </summary>
public sealed record OperationContractReference
{
    /// <summary>
    /// Gets the contract identifier.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Gets the optional contract version.
    /// </summary>
    public string? Version { get; init; }

    /// <summary>
    /// Gets an optional embedded contract snapshot.
    /// </summary>
    public JsonObject? Snapshot { get; init; }
}

/// <summary>
/// References or snapshots a mapping document.
/// </summary>
public sealed record OperationMappingReference
{
    /// <summary>
    /// Gets the mapping provider identifier.
    /// </summary>
    public string Provider { get; init; } = "default";

    /// <summary>
    /// Gets the mapping identifier.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Gets the optional mapping version.
    /// </summary>
    public string? Version { get; init; }

    /// <summary>
    /// Gets an optional embedded mapping snapshot.
    /// </summary>
    public JsonObject? Snapshot { get; init; }
}

/// <summary>
/// References or snapshots a validation document.
/// </summary>
public sealed record OperationValidationReference
{
    /// <summary>
    /// Gets the validation provider identifier.
    /// </summary>
    public string Provider { get; init; } = "default";

    /// <summary>
    /// Gets the validation identifier.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Gets the optional validation version.
    /// </summary>
    public string? Version { get; init; }

    /// <summary>
    /// Gets the validation target, such as input or output.
    /// </summary>
    public string? Target { get; init; }

    /// <summary>
    /// Gets an optional embedded validation snapshot.
    /// </summary>
    public JsonObject? Snapshot { get; init; }
}
