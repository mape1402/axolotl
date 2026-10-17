using System.Text.Json;
using System.Text.Json.Nodes;

namespace Axolotl.Mesh;

/// <summary>
/// Serializes typed operation models into the internal JSON payload representation.
/// </summary>
public interface IOperationPayloadSerializer
{
    /// <summary>
    /// Serializes an input model into a JSON payload.
    /// </summary>
    /// <typeparam name="TInput">The input model type.</typeparam>
    /// <param name="input">The input model.</param>
    /// <returns>The serialized JSON payload.</returns>
    JsonNode? SerializeInput<TInput>(TInput input);

    /// <summary>
    /// Serializes a metadata model into execution metadata.
    /// </summary>
    /// <typeparam name="TMetadata">The metadata model type.</typeparam>
    /// <param name="metadata">The metadata model.</param>
    /// <returns>The serialized metadata dictionary.</returns>
    Dictionary<string, string> SerializeMetadata<TMetadata>(TMetadata metadata);

    /// <summary>
    /// Deserializes an operation output payload into a typed model.
    /// </summary>
    /// <typeparam name="TOutput">The output model type.</typeparam>
    /// <param name="output">The output payload.</param>
    /// <returns>The deserialized output model.</returns>
    TOutput? DeserializeOutput<TOutput>(JsonNode? output);
}

/// <summary>
/// Default System.Text.Json-backed implementation of <see cref="IOperationPayloadSerializer"/>.
/// </summary>
public sealed class DefaultOperationPayloadSerializer : IOperationPayloadSerializer
{
    /// <inheritdoc />
    public JsonNode? SerializeInput<TInput>(TInput input)
    {
        if (input is null)
        {
            return null;
        }

        return input is JsonNode node
            ? node.DeepClone()
            : JsonSerializer.SerializeToNode(input, AxolotlJson.Options);
    }

    /// <inheritdoc />
    public Dictionary<string, string> SerializeMetadata<TMetadata>(TMetadata metadata)
    {
        if (metadata is null)
        {
            return [];
        }

        if (metadata is IEnumerable<KeyValuePair<string, string>> stringPairs)
        {
            return new Dictionary<string, string>(stringPairs, StringComparer.Ordinal);
        }

        if (metadata is IEnumerable<KeyValuePair<string, object?>> objectPairs)
        {
            return objectPairs
                .Where(pair => pair.Value is not null)
                .ToDictionary(
                    pair => pair.Key,
                    pair => pair.Value?.ToString() ?? string.Empty,
                    StringComparer.Ordinal);
        }

        var node = SerializeInput(metadata);
        if (node is not JsonObject jsonObject)
        {
            return [];
        }

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var property in jsonObject)
        {
            if (property.Value is not null)
            {
                values[property.Key] = ToMetadataString(property.Value);
            }
        }

        return values;
    }

    /// <inheritdoc />
    public TOutput? DeserializeOutput<TOutput>(JsonNode? output)
    {
        if (output is null)
        {
            return default;
        }

        if (typeof(JsonNode).IsAssignableFrom(typeof(TOutput)))
        {
            return (TOutput)(object)output.DeepClone();
        }

        return output.Deserialize<TOutput>(AxolotlJson.Options);
    }

    private static string ToMetadataString(JsonNode value)
    {
        if (value is JsonValue jsonValue)
        {
            if (jsonValue.TryGetValue<string>(out var stringValue))
            {
                return stringValue;
            }

            if (jsonValue.TryGetValue<bool>(out var boolValue))
            {
                return boolValue ? "true" : "false";
            }
        }

        return value.ToJsonString(AxolotlJson.Options);
    }
}
