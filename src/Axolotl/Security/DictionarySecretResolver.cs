namespace Axolotl.Mesh;

/// <summary>
/// Resolves secret references from an in-memory dictionary keyed by reference expression.
/// </summary>
public sealed class DictionarySecretResolver : ISecretResolver
{
    private readonly IReadOnlyDictionary<string, string> values;

    /// <summary>
    /// Initializes a new instance of the <see cref="DictionarySecretResolver"/> class.
    /// </summary>
    /// <param name="values">The values keyed by full secret reference expression.</param>
    public DictionarySecretResolver(IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        this.values = values;
    }

    /// <inheritdoc />
    public ValueTask<string?> ResolveAsync(
        SecretReference reference,
        OperationExecutionContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(context);

        return ValueTask.FromResult(values.TryGetValue(reference.Expression, out var value) ? value : null);
    }
}
