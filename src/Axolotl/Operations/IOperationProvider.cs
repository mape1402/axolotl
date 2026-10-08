namespace Axolotl.Mesh;

/// <summary>
/// Provides compiled operations to application code.
/// </summary>
public interface IOperationProvider
{
    /// <summary>
    /// Gets a compiled operation by key and optional version.
    /// </summary>
    /// <param name="operationKey">The operation key.</param>
    /// <param name="version">The optional operation version.</param>
    /// <param name="cancellationToken">A token used to cancel loading.</param>
    /// <returns>The compiled operation, or <see langword="null"/> when it is not found.</returns>
    ValueTask<CompiledOperation?> GetAsync(
        string operationKey,
        string? version = null,
        CancellationToken cancellationToken = default);
}
