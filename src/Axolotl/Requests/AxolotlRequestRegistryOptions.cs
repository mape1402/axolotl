using System.Reflection;

namespace Axolotl.Mesh;

/// <summary>
/// Configures assemblies scanned for code-first request bindings.
/// </summary>
public sealed class AxolotlRequestRegistryOptions
{
    /// <summary>
    /// Gets assemblies scanned for request types decorated with <see cref="AxolotlOperationAttribute"/>.
    /// </summary>
    public List<Assembly> Assemblies { get; } = [];
}
