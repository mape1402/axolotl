using Axolotl.Mesh;

namespace Axolotl.Mesh.Yaml;

/// <summary>
/// Decodes YAML operation definitions without coupling the core engine to YAML.
/// </summary>
public sealed class YamlOperationDefinitionDecoder : IOperationDefinitionDecoder
{
    private readonly IOperationYamlLoader loader;

    /// <summary>
    /// Initializes a new instance of the <see cref="YamlOperationDefinitionDecoder"/> class.
    /// </summary>
    /// <param name="loader">The YAML operation loader.</param>
    public YamlOperationDefinitionDecoder(IOperationYamlLoader loader)
    {
        this.loader = loader ?? throw new ArgumentNullException(nameof(loader));
    }

    /// <inheritdoc />
    public string Format => OperationDefinitionFormat.Yaml;

    /// <inheritdoc />
    public ValueTask<OperationDefinitionDecodeResult> DecodeAsync(
        StoredOperationDefinition definition,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(definition);
        cancellationToken.ThrowIfCancellationRequested();

        var result = loader.Load(definition.Content);
        return ValueTask.FromResult(result.Succeeded && result.OperationVersion is not null
            ? OperationDefinitionDecodeResult.Success(result.OperationVersion)
            : OperationDefinitionDecodeResult.Failure(result.Errors));
    }
}
