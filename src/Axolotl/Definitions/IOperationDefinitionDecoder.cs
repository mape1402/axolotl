namespace Axolotl.Mesh;

/// <summary>
/// Decodes a raw persisted operation definition into an editable operation version.
/// </summary>
public interface IOperationDefinitionDecoder
{
    /// <summary>
    /// Gets the serialized format identifier handled by this decoder.
    /// </summary>
    string Format { get; }

    /// <summary>
    /// Decodes a stored operation definition.
    /// </summary>
    /// <param name="definition">The raw stored definition.</param>
    /// <param name="cancellationToken">A token used to cancel decoding.</param>
    /// <returns>The decoding result.</returns>
    ValueTask<OperationDefinitionDecodeResult> DecodeAsync(
        StoredOperationDefinition definition,
        CancellationToken cancellationToken = default);
}
