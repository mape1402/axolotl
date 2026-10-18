namespace Axolotl.Mesh;

/// <summary>
/// Resolves definition decoders by serialized format identifier.
/// </summary>
public interface IOperationDefinitionDecoderResolver
{
    /// <summary>
    /// Resolves a decoder for the supplied serialized format.
    /// </summary>
    /// <param name="format">The serialized format identifier.</param>
    /// <returns>The matching decoder, or <see langword="null"/> when none is registered.</returns>
    IOperationDefinitionDecoder? Resolve(string format);
}
