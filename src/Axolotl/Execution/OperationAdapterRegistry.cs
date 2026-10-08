namespace Axolotl.Mesh;

/// <summary>
/// Resolves adapters from an in-memory adapter collection.
/// </summary>
public sealed class OperationAdapterRegistry : IOperationAdapterResolver
{
    private readonly Dictionary<string, IAxolotlOperationAdapter> adapters;

    /// <summary>
    /// Initializes a new instance of the <see cref="OperationAdapterRegistry"/> class.
    /// </summary>
    /// <param name="adapters">The adapters to register.</param>
    public OperationAdapterRegistry(IEnumerable<IAxolotlOperationAdapter> adapters)
    {
        ArgumentNullException.ThrowIfNull(adapters);

        this.adapters = adapters.ToDictionary(
            adapter => adapter.Kind,
            adapter => adapter,
            StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public IAxolotlOperationAdapter? Resolve(string kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);

        return adapters.TryGetValue(kind, out var adapter) ? adapter : null;
    }
}
