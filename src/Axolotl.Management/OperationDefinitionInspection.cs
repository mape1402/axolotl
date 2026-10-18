namespace Axolotl.Mesh.Management;

/// <summary>
/// Represents a full stored operation definition and its current validation state.
/// </summary>
public sealed record OperationDefinitionInspection
{
    /// <summary>
    /// Gets the raw stored definition.
    /// </summary>
    public required StoredOperationDefinition Definition { get; init; }

    /// <summary>
    /// Gets the management-safe summary.
    /// </summary>
    public required OperationDefinitionSummary Summary { get; init; }
}
