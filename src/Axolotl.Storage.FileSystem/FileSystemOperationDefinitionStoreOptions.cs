namespace Axolotl.Mesh.Storage.FileSystem;

/// <summary>
/// Configures file system operation definition storage.
/// </summary>
public sealed class FileSystemOperationDefinitionStoreOptions
{
    /// <summary>
    /// Gets or sets the root directory used for write operations.
    /// </summary>
    public string RootDirectory { get; set; } = Directory.GetCurrentDirectory();

    /// <summary>
    /// Gets configured file patterns used for read operations.
    /// </summary>
    public List<string> FilePatterns { get; } = [];
}
