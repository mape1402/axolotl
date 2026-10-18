using Axolotl.Mesh.DependencyInjection;
using Axolotl.Mesh.Management.DependencyInjection;

namespace Axolotl.Mesh.WebUI.DependencyInjection;

/// <summary>
/// Provides WebUI service registration helpers for Axolotl.Mesh.
/// </summary>
public static class WebUiServiceCollectionExtensions
{
    /// <summary>
    /// Registers services required by the opt-in Axolotl WebUI.
    /// </summary>
    /// <param name="builder">The Axolotl builder.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IAxolotlBuilder UseWebUi(this IAxolotlBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.UseManagement();
    }
}
