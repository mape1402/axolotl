namespace Axolotl.Mesh.Management;

/// <summary>
/// Manages persisted operation definitions independently of their storage implementation.
/// </summary>
public interface IOperationDefinitionManagementService
{
    /// <summary>
    /// Lists stored operation definitions with their current validation state.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>An asynchronous sequence of summaries.</returns>
    IAsyncEnumerable<OperationDefinitionSummary> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Inspects an operation definition by storage identifier.
    /// </summary>
    /// <param name="id">The storage-specific identifier.</param>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>The definition inspection, or <see langword="null"/> when the definition does not exist.</returns>
    ValueTask<OperationDefinitionInspection?> GetAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates a raw operation definition without persisting it.
    /// </summary>
    /// <param name="request">The raw definition to validate.</param>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>The definition summary.</returns>
    ValueTask<OperationDefinitionSummary> ValidateAsync(
        OperationDefinitionWriteRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates or replaces an operation definition and invalidates cached dispatch state.
    /// </summary>
    /// <param name="request">The raw definition to persist.</param>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>The persisted definition inspection.</returns>
    ValueTask<OperationDefinitionInspection> SaveAsync(
        OperationDefinitionWriteRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes an operation definition and invalidates cached dispatch state.
    /// </summary>
    /// <param name="id">The storage-specific identifier.</param>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>A value indicating whether a definition was deleted.</returns>
    ValueTask<bool> DeleteAsync(string id, CancellationToken cancellationToken = default);
}
