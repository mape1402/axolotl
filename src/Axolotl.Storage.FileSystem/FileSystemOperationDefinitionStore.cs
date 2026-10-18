using System.Runtime.CompilerServices;

namespace Axolotl.Mesh.Storage.FileSystem;

/// <summary>
/// Reads and writes raw operation definitions from the local file system.
/// </summary>
public sealed class FileSystemOperationDefinitionStore : IOperationDefinitionStore
{
    private readonly FileSystemOperationDefinitionStoreOptions options;

    /// <summary>
    /// Initializes a new instance of the <see cref="FileSystemOperationDefinitionStore"/> class.
    /// </summary>
    /// <param name="options">The file system store options.</param>
    public FileSystemOperationDefinitionStore(FileSystemOperationDefinitionStoreOptions options)
    {
        this.options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<StoredOperationDefinition> ReadAsync(
        OperationDefinitionFilter? filter = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var filePath in ResolveFilePaths())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!seen.Add(filePath))
            {
                continue;
            }

            var content = await File.ReadAllTextAsync(filePath, cancellationToken).ConfigureAwait(false);
            var file = new FileInfo(filePath);
            yield return new StoredOperationDefinition
            {
                Id = ResolveDefinitionId(filePath),
                Format = ResolveFormat(file.Extension),
                Content = content,
                Revision = file.LastWriteTimeUtc.Ticks,
                UpdatedAtUtc = new DateTimeOffset(file.LastWriteTimeUtc, TimeSpan.Zero),
                Metadata = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["file.path"] = filePath
                }
            };
        }
    }

    /// <inheritdoc />
    public async ValueTask<StoredOperationDefinition> UpsertAsync(
        OperationDefinitionWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Id);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Format);

        var path = ResolveWritablePath(request.Id);
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await File.WriteAllTextAsync(path, request.Content, cancellationToken).ConfigureAwait(false);
        var file = new FileInfo(path);

        return new StoredOperationDefinition
        {
            Id = ResolveDefinitionId(path),
            Format = request.Format,
            Content = request.Content,
            Revision = file.LastWriteTimeUtc.Ticks,
            UpdatedAtUtc = new DateTimeOffset(file.LastWriteTimeUtc, TimeSpan.Zero),
            Metadata = new Dictionary<string, string>(request.Metadata, StringComparer.Ordinal)
            {
                ["file.path"] = path
            }
        };
    }

    /// <inheritdoc />
    public ValueTask<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        cancellationToken.ThrowIfCancellationRequested();

        var path = ResolveWritablePath(id);
        if (!File.Exists(path))
        {
            return ValueTask.FromResult(false);
        }

        File.Delete(path);
        return ValueTask.FromResult(true);
    }

    private IEnumerable<string> ResolveFilePaths()
    {
        foreach (var pattern in options.FilePatterns)
        {
            var fullPattern = Path.GetFullPath(pattern);
            var directory = Path.GetDirectoryName(fullPattern);
            var searchPattern = Path.GetFileName(fullPattern);
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            {
                continue;
            }

            foreach (var filePath in Directory.EnumerateFiles(
                         directory,
                         string.IsNullOrWhiteSpace(searchPattern) ? "*" : searchPattern,
                         SearchOption.TopDirectoryOnly))
            {
                yield return Path.GetFullPath(filePath);
            }
        }
    }

    private string ResolveWritablePath(string id)
    {
        var root = Path.GetFullPath(options.RootDirectory);
        var path = Path.GetFullPath(Path.IsPathRooted(id) ? id : Path.Combine(root, id));
        var rootWithSeparator = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : string.Concat(root, Path.DirectorySeparatorChar);

        if (!path.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(path, root, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The definition path must be inside the configured root directory.");
        }

        return path;
    }

    private static string ResolveFormat(string extension)
    {
        return extension.Equals(".yml", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".yaml", StringComparison.OrdinalIgnoreCase)
            ? OperationDefinitionFormat.Yaml
            : extension.TrimStart('.');
    }

    private string ResolveDefinitionId(string path)
    {
        var root = Path.GetFullPath(options.RootDirectory);
        return Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/');
    }
}
