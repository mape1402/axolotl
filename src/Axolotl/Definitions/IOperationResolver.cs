namespace Axolotl.Mesh;

/// <summary>
/// Resolves persisted operation definitions into immutable executable operations.
/// </summary>
public interface IOperationResolver
{
    /// <summary>
    /// Resolves an operation by key and optional version.
    /// </summary>
    /// <param name="operationKey">The stable operation key.</param>
    /// <param name="version">The optional operation version.</param>
    /// <param name="cancellationToken">A token used to cancel resolution.</param>
    /// <returns>The resolved operation, or <see langword="null"/> when it is not found or cannot be compiled.</returns>
    ValueTask<CompiledOperation?> ResolveAsync(
        string operationKey,
        string? version = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a previously resolved operation from the resolver cache.
    /// </summary>
    /// <param name="operationKey">The stable operation key.</param>
    /// <param name="version">The optional operation version.</param>
    void Invalidate(string operationKey, string? version = null);

    /// <summary>
    /// Removes all resolved operations from the resolver cache.
    /// </summary>
    void InvalidateAll();
}
