namespace Axolotl.Mesh;

/// <summary>
/// Secret resolver that never resolves values.
/// </summary>
public sealed class EmptySecretResolver : ISecretResolver
{
    /// <summary>
    /// Gets the shared empty secret resolver instance.
    /// </summary>
    public static EmptySecretResolver Instance { get; } = new();

    /// <inheritdoc />
    public ValueTask<string?> ResolveAsync(
        SecretReference reference,
        OperationExecutionContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(context);

        return ValueTask.FromResult<string?>(null);
    }
}
