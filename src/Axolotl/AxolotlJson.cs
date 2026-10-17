using System.Text.Json;
using System.Text.Json.Serialization;

namespace Axolotl.Mesh;

/// <summary>
/// Provides the JSON serialization options used by Axolotl operation models.
/// </summary>
public static class AxolotlJson
{
    /// <summary>
    /// Gets the shared JSON serialization options.
    /// </summary>
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            WriteIndented = false
        };

        options.Converters.Add(new JsonStringEnumConverter());
        options.Converters.Add(new SecretReferenceJsonConverter());

        return options;
    }
}

internal sealed class SecretReferenceJsonConverter : JsonConverter<SecretReference>
{
    public override SecretReference? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        if (reader.TokenType == JsonTokenType.String)
        {
            var expression = reader.GetString();
            return expression is null
                ? null
                : SecretReference.Parse(expression);
        }

        if (reader.TokenType == JsonTokenType.StartObject)
        {
            using var document = JsonDocument.ParseValue(ref reader);
            if (document.RootElement.TryGetProperty("expression", out var expression) &&
                expression.ValueKind == JsonValueKind.String &&
                expression.GetString() is { } value)
            {
                return SecretReference.Parse(value);
            }
        }

        throw new JsonException("A secret reference must be a supported expression string.");
    }

    public override void Write(Utf8JsonWriter writer, SecretReference value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.Expression);
    }
}
