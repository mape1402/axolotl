namespace Axolotl.Mesh;

/// <summary>
/// Resolves secret references at operation execution time.
/// </summary>
public interface ISecretResolver
{
    /// <summary>
    /// Resolves a secret reference for an operation execution.
    /// </summary>
    /// <param name="reference">The secret reference to resolve.</param>
    /// <param name="context">The operation execution context.</param>
    /// <param name="cancellationToken">A token used to cancel resolution.</param>
    /// <returns>The resolved secret value, or <see langword="null"/> when it cannot be resolved.</returns>
    ValueTask<string?> ResolveAsync(
        SecretReference reference,
        OperationExecutionContext context,
        CancellationToken cancellationToken);
}
