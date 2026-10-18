namespace Axolotl.Mesh.Storage.EntityFrameworkCore;

/// <summary>
/// Represents the opaque persistent identifier assigned to an operation definition.
/// </summary>
public readonly record struct OperationDefinitionId
{
    /// <summary>
    /// Initializes a new instance of the <see cref="OperationDefinitionId"/> struct.
    /// </summary>
    /// <param name="value">The canonical identifier value.</param>
    public OperationDefinitionId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    /// <summary>
    /// Gets the canonical identifier value.
    /// </summary>
    public string Value { get; }

    /// <inheritdoc />
    public override string ToString() => Value;
}
