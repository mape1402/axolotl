using Axolotl.Mesh.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Axolotl.Mesh.Management.DependencyInjection;

/// <summary>
/// Provides operation definition management registration helpers for Axolotl.Mesh.
/// </summary>
public static class ManagementServiceCollectionExtensions
{
    /// <summary>
    /// Registers services used to administer operation definitions.
    /// </summary>
    /// <param name="builder">The Axolotl builder.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IAxolotlBuilder UseManagement(this IAxolotlBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.TryAddSingleton<IOperationDefinitionManagementService, OperationDefinitionManagementService>();
        return builder;
    }
}
