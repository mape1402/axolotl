namespace Axolotl.Mesh;

internal sealed class EmptyOperationProvider : IOperationProvider
{
    public static EmptyOperationProvider Instance { get; } = new();

    public ValueTask<CompiledOperation?> GetAsync(
        string operationKey,
        string? version = null,
        CancellationToken cancellationToken = default)
    {
        return ValueTask.FromResult<CompiledOperation?>(null);
    }
}
