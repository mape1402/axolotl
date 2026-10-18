namespace Axolotl.Mesh.Storage.FileSystem;

/// <summary>
/// Default implementation of <see cref="IFileSystemOperationDefinitionStoreBuilder"/>.
/// </summary>
public sealed class FileSystemOperationDefinitionStoreBuilder : IFileSystemOperationDefinitionStoreBuilder
{
    private readonly FileSystemOperationDefinitionStoreOptions options;

    /// <summary>
    /// Initializes a new instance of the <see cref="FileSystemOperationDefinitionStoreBuilder"/> class.
    /// </summary>
    /// <param name="options">The options to configure.</param>
    public FileSystemOperationDefinitionStoreBuilder(FileSystemOperationDefinitionStoreOptions options)
    {
        this.options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <inheritdoc />
    public IFileSystemOperationDefinitionStoreBuilder InDirectory(string rootDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        options.RootDirectory = Path.GetFullPath(rootDirectory);
        return this;
    }

    /// <inheritdoc />
    public IFileSystemOperationDefinitionStoreBuilder FromFiles(params string[] patterns)
    {
        ArgumentNullException.ThrowIfNull(patterns);

        options.FilePatterns.AddRange(patterns.Where(pattern => !string.IsNullOrWhiteSpace(pattern)));
        return this;
    }
}
