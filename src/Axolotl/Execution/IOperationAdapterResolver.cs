namespace Axolotl.Mesh;

/// <summary>
/// Resolves protocol adapters by operation kind.
/// </summary>
public interface IOperationAdapterResolver
{
    /// <summary>
    /// Resolves an adapter for the supplied kind.
    /// </summary>
    /// <param name="kind">The adapter kind.</param>
    /// <returns>The matching adapter, or <see langword="null"/> when none is registered.</returns>
    IAxolotlOperationAdapter? Resolve(string kind);
}
