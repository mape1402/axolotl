namespace Axolotl.Mesh;

/// <summary>
/// Provides an empty definition store until an application attaches a storage module.
/// </summary>
public sealed class EmptyOperationDefinitionStore : IOperationDefinitionStore
{
    /// <summary>
    /// Gets the singleton empty store instance.
    /// </summary>
    public static EmptyOperationDefinitionStore Instance { get; } = new();

    private EmptyOperationDefinitionStore()
    {
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<StoredOperationDefinition> ReadAsync(
        OperationDefinitionFilter? filter = null,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask.ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        yield break;
    }

    /// <inheritdoc />
    public ValueTask<StoredOperationDefinition> UpsertAsync(
        OperationDefinitionWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        throw new NotSupportedException("No operation definition storage module is configured.");
    }

    /// <inheritdoc />
    public ValueTask<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        throw new NotSupportedException("No operation definition storage module is configured.");
    }
}
