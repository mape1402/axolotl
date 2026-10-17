using Microsoft.Extensions.Configuration;
using Axolotl.Mesh;

namespace Axolotl.Mesh.Configuration;

/// <summary>
/// Resolves configuration and environment references without storing secret values in operations.
/// </summary>
public sealed class DefaultSecretResolver : ISecretResolver
{
    private readonly IConfiguration? configuration;

    /// <summary>
    /// Initializes a new instance of the <see cref="DefaultSecretResolver"/> class.
    /// </summary>
    /// <param name="configuration">The optional application configuration source.</param>
    public DefaultSecretResolver(IConfiguration? configuration)
    {
        this.configuration = configuration;
    }

    /// <inheritdoc />
    public ValueTask<string?> ResolveAsync(
        SecretReference reference,
        OperationExecutionContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(context);

        var value = reference.Kind switch
        {
            SecretReferenceKind.Configuration => configuration?[reference.Key],
            SecretReferenceKind.Environment => Environment.GetEnvironmentVariable(reference.Key),
            _ => null
        };

        return ValueTask.FromResult(value);
    }
}
