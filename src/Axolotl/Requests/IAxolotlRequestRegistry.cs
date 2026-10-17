namespace Axolotl.Mesh;

/// <summary>
/// Provides operation bindings for code-first request model types.
/// </summary>
public interface IAxolotlRequestRegistry
{
    /// <summary>
    /// Attempts to get the operation binding for a request type.
    /// </summary>
    /// <param name="requestType">The request model type.</param>
    /// <param name="descriptor">The discovered request descriptor.</param>
    /// <returns><see langword="true"/> when the request type is bound; otherwise, <see langword="false"/>.</returns>
    bool TryGet(Type requestType, out AxolotlRequestDescriptor descriptor);
}
