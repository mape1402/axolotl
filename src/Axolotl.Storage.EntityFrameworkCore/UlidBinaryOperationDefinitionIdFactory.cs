using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Axolotl.Mesh.Storage.EntityFrameworkCore;

/// <summary>
/// Generates ULID identifiers and persists them as 16-byte binary values.
/// </summary>
public sealed class UlidBinaryOperationDefinitionIdFactory : IOperationDefinitionIdFactory
{
    /// <inheritdoc />
    public OperationDefinitionId Create() => new(Ulid.NewUlid().ToString());

    /// <inheritdoc />
    public ValueConverter CreateConverter()
    {
        return new ValueConverter<OperationDefinitionId, byte[]>(
            identifier => Ulid.Parse(identifier.Value).ToByteArray(),
            value => new OperationDefinitionId(new Ulid(value).ToString()));
    }
}
