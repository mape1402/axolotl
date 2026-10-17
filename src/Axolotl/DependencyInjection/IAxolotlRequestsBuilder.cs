using System.Reflection;

namespace Axolotl.Mesh.DependencyInjection;

/// <summary>
/// Configures code-first request bindings for Axolotl.
/// </summary>
public interface IAxolotlRequestsBuilder
{
    /// <summary>
    /// Adds an assembly scanned for code-first request bindings.
    /// </summary>
    /// <param name="assembly">The assembly to scan.</param>
    /// <returns>The same builder for chaining.</returns>
    IAxolotlRequestsBuilder FromAssembly(Assembly assembly);

    /// <summary>
    /// Adds the assembly that contains the specified type for code-first request bindings.
    /// </summary>
    /// <typeparam name="T">A type contained in the assembly to scan.</typeparam>
    /// <returns>The same builder for chaining.</returns>
    IAxolotlRequestsBuilder FromAssemblyContaining<T>();
}
