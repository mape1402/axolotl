namespace Axolotl.Mesh;

/// <summary>
/// Provides storage-agnostic access to raw operation definitions.
/// </summary>
public interface IOperationDefinitionStore
{
    /// <summary>
    /// Reads operation definitions from the store.
    /// </summary>
    /// <param name="filter">The optional storage filter.</param>
    /// <param name="cancellationToken">A token used to cancel the read.</param>
    /// <returns>An asynchronous sequence of stored definitions.</returns>
    IAsyncEnumerable<StoredOperationDefinition> ReadAsync(
        OperationDefinitionFilter? filter = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates or replaces an operation definition.
    /// </summary>
    /// <param name="request">The definition to persist.</param>
    /// <param name="cancellationToken">A token used to cancel the write.</param>
    /// <returns>The stored definition.</returns>
    ValueTask<StoredOperationDefinition> UpsertAsync(
        OperationDefinitionWriteRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes an operation definition by its storage-specific identifier.
    /// </summary>
    /// <param name="id">The storage-specific identifier.</param>
    /// <param name="cancellationToken">A token used to cancel the deletion.</param>
    /// <returns>A value indicating whether a definition was deleted.</returns>
    ValueTask<bool> DeleteAsync(string id, CancellationToken cancellationToken = default);
}
