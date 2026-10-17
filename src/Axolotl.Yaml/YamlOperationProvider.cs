using Axolotl.Mesh;

namespace Axolotl.Mesh.Yaml;

/// <summary>
/// Loads compiled operations from YAML files.
/// </summary>
public sealed class YamlOperationProvider : IOperationProvider
{
    private readonly YamlOperationProviderOptions options;
    private readonly IOperationYamlLoader yamlLoader;
    private readonly IOperationCompiler compiler;
    private readonly Lazy<IReadOnlyList<CompiledOperation>> operations;

    /// <summary>
    /// Initializes a new instance of the <see cref="YamlOperationProvider"/> class.
    /// </summary>
    /// <param name="options">The YAML operation provider options.</param>
    /// <param name="yamlLoader">The YAML loader.</param>
    /// <param name="compiler">The operation compiler.</param>
    public YamlOperationProvider(
        YamlOperationProviderOptions options,
        IOperationYamlLoader yamlLoader,
        IOperationCompiler compiler)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(yamlLoader);
        ArgumentNullException.ThrowIfNull(compiler);

        this.options = options;
        this.yamlLoader = yamlLoader;
        this.compiler = compiler;
        operations = new Lazy<IReadOnlyList<CompiledOperation>>(LoadOperations);
    }

    /// <inheritdoc />
    public ValueTask<CompiledOperation?> GetAsync(
        string operationKey,
        string? version = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationKey);

        cancellationToken.ThrowIfCancellationRequested();

        var matches = operations.Value
            .Where(operation => operation.OperationKey.Equals(operationKey, StringComparison.Ordinal))
            .ToArray();

        var operation = version is null
            ? matches.OrderByDescending(match => match.Version, StringComparer.Ordinal).FirstOrDefault()
            : matches.FirstOrDefault(match => match.Version.Equals(version, StringComparison.Ordinal));

        return ValueTask.FromResult(operation);
    }

    private IReadOnlyList<CompiledOperation> LoadOperations()
    {
        var compiledOperations = new List<CompiledOperation>();

        foreach (var pattern in options.FilePatterns)
        {
            foreach (var file in ResolveFiles(pattern))
            {
                var yaml = File.ReadAllText(file);
                var loadResult = yamlLoader.Load(yaml);
                if (!loadResult.Succeeded)
                {
                    throw CreateLoadException(file, loadResult.Errors);
                }

                var compileResult = compiler.Compile(loadResult.OperationVersion!);
                if (!compileResult.Succeeded)
                {
                    throw CreateLoadException(file, compileResult.Errors);
                }

                compiledOperations.Add(compileResult.Operation!);
            }
        }

        return compiledOperations;
    }

    private static IEnumerable<string> ResolveFiles(string pattern)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pattern);

        var normalized = pattern.Replace('\\', Path.DirectorySeparatorChar);
        var rootedPattern = Path.IsPathRooted(normalized)
            ? normalized
            : Path.Combine(AppContext.BaseDirectory, normalized);
        var directory = Path.GetDirectoryName(rootedPattern);
        var searchPattern = Path.GetFileName(rootedPattern);

        if (string.IsNullOrWhiteSpace(directory) ||
            string.IsNullOrWhiteSpace(searchPattern) ||
            !Directory.Exists(directory))
        {
            return [];
        }

        return Directory
            .GetFiles(directory, searchPattern, SearchOption.TopDirectoryOnly)
            .OrderBy(file => file, StringComparer.Ordinal);
    }

    private static InvalidOperationException CreateLoadException(
        string file,
        IReadOnlyCollection<OperationError> errors)
    {
        var messages = errors.Count == 0
            ? "Unknown operation load error."
            : string.Join(" ", errors.Select(error => error.Message));

        return new InvalidOperationException($"Operation file '{file}' could not be loaded. {messages}");
    }
}
