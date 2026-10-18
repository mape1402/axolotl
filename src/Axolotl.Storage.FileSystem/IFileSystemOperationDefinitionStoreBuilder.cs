namespace Axolotl.Mesh.Storage.FileSystem;

/// <summary>
/// Configures the file system operation definition store.
/// </summary>
public interface IFileSystemOperationDefinitionStoreBuilder
{
    /// <summary>
    /// Sets the root directory used for write operations.
    /// </summary>
    /// <param name="rootDirectory">The root directory.</param>
    /// <returns>The same builder for chaining.</returns>
    IFileSystemOperationDefinitionStoreBuilder InDirectory(string rootDirectory);

    /// <summary>
    /// Adds file patterns used to read definitions.
    /// </summary>
    /// <param name="patterns">The file patterns.</param>
    /// <returns>The same builder for chaining.</returns>
    IFileSystemOperationDefinitionStoreBuilder FromFiles(params string[] patterns);
}
