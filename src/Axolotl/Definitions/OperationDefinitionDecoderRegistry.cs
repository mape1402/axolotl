namespace Axolotl.Mesh;

/// <summary>
/// Resolves registered operation definition decoders by format.
/// </summary>
public sealed class OperationDefinitionDecoderRegistry : IOperationDefinitionDecoderResolver
{
    private readonly IReadOnlyDictionary<string, IOperationDefinitionDecoder> decoders;

    /// <summary>
    /// Initializes a new instance of the <see cref="OperationDefinitionDecoderRegistry"/> class.
    /// </summary>
    /// <param name="decoders">The registered decoders.</param>
    public OperationDefinitionDecoderRegistry(IEnumerable<IOperationDefinitionDecoder> decoders)
    {
        ArgumentNullException.ThrowIfNull(decoders);
        this.decoders = decoders.ToDictionary(
            decoder => decoder.Format,
            StringComparer.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public IOperationDefinitionDecoder? Resolve(string format)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(format);
        return decoders.GetValueOrDefault(format);
    }
}
