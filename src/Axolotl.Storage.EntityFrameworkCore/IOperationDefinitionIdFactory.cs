using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Axolotl.Mesh.Storage.EntityFrameworkCore;

/// <summary>
/// Generates persistent operation definition identifiers and supplies their Entity Framework Core conversion.
/// </summary>
public interface IOperationDefinitionIdFactory
{
    /// <summary>
    /// Creates a new persistent operation definition identifier.
    /// </summary>
    /// <returns>A newly generated identifier.</returns>
    OperationDefinitionId Create();

    /// <summary>
    /// Creates the converter used to persist identifiers through Entity Framework Core.
    /// </summary>
    /// <returns>The provider-neutral identifier converter.</returns>
    ValueConverter CreateConverter();
}
