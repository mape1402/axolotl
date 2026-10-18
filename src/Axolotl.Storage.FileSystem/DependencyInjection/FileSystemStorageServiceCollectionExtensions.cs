using Axolotl.Mesh.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace Axolotl.Mesh.Storage.FileSystem.DependencyInjection;

/// <summary>
/// Provides file system storage registration helpers for Axolotl.Mesh.
/// </summary>
public static class FileSystemStorageServiceCollectionExtensions
{
    /// <summary>
    /// Registers file system storage for raw operation definitions.
    /// </summary>
    /// <param name="builder">The Axolotl builder.</param>
    /// <param name="configure">The file system storage configuration callback.</param>
    /// <returns>The same builder for chaining.</returns>
    public static IAxolotlBuilder UseFileSystemStorage(
        this IAxolotlBuilder builder,
        Action<IFileSystemOperationDefinitionStoreBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        var options = new FileSystemOperationDefinitionStoreOptions();
        configure(new FileSystemOperationDefinitionStoreBuilder(options));
        builder.Services.AddSingleton(options);
        return builder.UseOperationDefinitionStore<FileSystemOperationDefinitionStore>();
    }
}
