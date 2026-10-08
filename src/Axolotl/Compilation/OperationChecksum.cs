using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Axolotl.Mesh;

/// <summary>
/// Computes deterministic checksums for operation contract objects.
/// </summary>
public static class OperationChecksum
{
    /// <summary>
    /// Computes a SHA-256 checksum over a canonical JSON representation of a value.
    /// </summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="value">The value to checksum.</param>
    /// <returns>A checksum string prefixed with <c>sha256:</c>.</returns>
    public static string Compute<T>(T value)
    {
        var node = JsonSerializer.SerializeToNode(value, AxolotlJson.Options) ?? new JsonObject();

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            WriteCanonical(writer, node);
        }

        var hash = SHA256.HashData(stream.ToArray());
        return $"sha256:{Convert.ToHexString(hash).ToLowerInvariant()}";
    }

    private static void WriteCanonical(Utf8JsonWriter writer, JsonNode? node)
    {
        switch (node)
        {
            case null:
                writer.WriteNullValue();
                break;

            case JsonObject jsonObject:
                writer.WriteStartObject();

                foreach (var property in jsonObject.OrderBy(property => property.Key, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(property.Key);
                    WriteCanonical(writer, property.Value);
                }

                writer.WriteEndObject();
                break;

            case JsonArray jsonArray:
                writer.WriteStartArray();

                foreach (var item in jsonArray)
                {
                    WriteCanonical(writer, item);
                }

                writer.WriteEndArray();
                break;

            default:
                node.WriteTo(writer, AxolotlJson.Options);
                break;
        }
    }
}
