namespace Axolotl.Mesh;

public interface ISecretResolver
{
    ValueTask<string?> ResolveAsync(
        SecretReference reference,
        OperationExecutionContext context,
        CancellationToken cancellationToken);
}
