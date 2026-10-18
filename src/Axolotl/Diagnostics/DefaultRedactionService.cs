using System.Text.Json.Nodes;

namespace Axolotl.Mesh;

/// <summary>
/// Applies the built-in redaction policy rules.
/// </summary>
public sealed class DefaultRedactionService : IRedactionService
{
    private const string Redacted = "[REDACTED]";

    /// <summary>
    /// Gets the shared default redaction service instance.
    /// </summary>
    public static DefaultRedactionService Instance { get; } = new();

    /// <inheritdoc />
    public OperationDiagnostic[] RedactDiagnostics(
        IEnumerable<OperationDiagnostic> diagnostics,
        RedactionPolicy policy,
        IReadOnlyDictionary<string, string> resolvedSecrets)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(resolvedSecrets);

        return diagnostics
            .Select(diagnostic => diagnostic with
            {
                Message = RedactText(diagnostic.Message, resolvedSecrets),
                Metadata = RedactMetadata(diagnostic.Metadata, policy, resolvedSecrets)
            })
            .ToArray();
    }

    /// <inheritdoc />
    public OperationError RedactError(
        OperationError error,
        RedactionPolicy policy,
        IReadOnlyDictionary<string, string> resolvedSecrets)
    {
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(resolvedSecrets);

        return error with
        {
            Message = RedactText(error.Message, resolvedSecrets) ?? string.Empty,
            Metadata = RedactMetadata(error.Metadata, policy, resolvedSecrets),
            Diagnostics = RedactDiagnostics(error.Diagnostics, policy, resolvedSecrets)
        };
    }

    /// <inheritdoc />
    public JsonNode? RedactPayload(
        JsonNode? payload,
        RedactionPolicy policy,
        IReadOnlyDictionary<string, string> resolvedSecrets)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(resolvedSecrets);

        var clone = payload?.DeepClone();
        if (clone is null)
        {
            return null;
        }

        foreach (var path in policy.BodyPaths)
        {
            RedactJsonPath(clone, path);
        }

        return RedactSecretValues(clone, resolvedSecrets.Values);
    }

    /// <inheritdoc />
    public Dictionary<string, string> RedactHeaders(
        IReadOnlyDictionary<string, string> headers,
        RedactionPolicy policy,
        IReadOnlyDictionary<string, string> resolvedSecrets)
    {
        ArgumentNullException.ThrowIfNull(headers);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(resolvedSecrets);

        var redactedHeaders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var header in headers)
        {
            redactedHeaders[header.Key] = ShouldRedactHeader(header.Key, policy)
                ? Redacted
                : RedactText(header.Value, resolvedSecrets) ?? string.Empty;
        }

        return redactedHeaders;
    }

    /// <inheritdoc />
    public string? RedactText(string? value, IReadOnlyDictionary<string, string> resolvedSecrets)
    {
        ArgumentNullException.ThrowIfNull(resolvedSecrets);

        if (value is null)
        {
            return null;
        }

        var redacted = value;
        foreach (var secretValue in resolvedSecrets.Values.Where(secret => !string.IsNullOrEmpty(secret)))
        {
            redacted = redacted.Replace(secretValue, Redacted, StringComparison.Ordinal);
        }

        return redacted;
    }

    private static Dictionary<string, string> RedactMetadata(
        IReadOnlyDictionary<string, string> metadata,
        RedactionPolicy policy,
        IReadOnlyDictionary<string, string> resolvedSecrets)
    {
        var redacted = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var item in metadata)
        {
            redacted[item.Key] = ShouldRedactMetadataKey(item.Key, policy)
                ? Redacted
                : Instance.RedactText(item.Value, resolvedSecrets) ?? string.Empty;
        }

        return redacted;
    }

    private static bool ShouldRedactMetadataKey(string key, RedactionPolicy policy)
    {
        return policy.Headers.Any(header =>
            key.Equals(header, StringComparison.OrdinalIgnoreCase) ||
            key.EndsWith($".{header}", StringComparison.OrdinalIgnoreCase) ||
            key.Contains($".header.{header}", StringComparison.OrdinalIgnoreCase));
    }

    private static bool ShouldRedactHeader(string key, RedactionPolicy policy)
    {
        return policy.Headers.Any(header => key.Equals(header, StringComparison.OrdinalIgnoreCase));
    }

    private static void RedactJsonPath(JsonNode node, string path)
    {
        if (!path.StartsWith("$.", StringComparison.Ordinal))
        {
            return;
        }

        var segments = path[2..].Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0)
        {
            return;
        }

        var current = node;
        for (var index = 0; index < segments.Length - 1; index++)
        {
            if (current is not JsonObject currentObject ||
                !currentObject.TryGetPropertyValue(segments[index], out var next) ||
                next is null)
            {
                return;
            }

            current = next;
        }

        if (current is JsonObject parent && parent.ContainsKey(segments[^1]))
        {
            parent[segments[^1]] = Redacted;
        }
    }

    private static JsonNode RedactSecretValues(JsonNode node, IEnumerable<string> secretValues)
    {
        switch (node)
        {
            case JsonObject jsonObject:
                foreach (var property in jsonObject.ToArray())
                {
                    if (property.Value is not null)
                    {
                        var redactedValue = RedactSecretValues(property.Value, secretValues);
                        if (!ReferenceEquals(property.Value, redactedValue))
                        {
                            jsonObject[property.Key] = redactedValue;
                        }
                    }
                }

                return jsonObject;

            case JsonArray jsonArray:
                for (var index = 0; index < jsonArray.Count; index++)
                {
                    var item = jsonArray[index];
                    if (item is not null)
                    {
                        var redactedItem = RedactSecretValues(item, secretValues);
                        if (!ReferenceEquals(item, redactedItem))
                        {
                            jsonArray[index] = redactedItem;
                        }
                    }
                }

                return jsonArray;

            case JsonValue jsonValue when jsonValue.TryGetValue<string>(out var text):
                var redacted = text;
                foreach (var secretValue in secretValues.Where(secret => !string.IsNullOrEmpty(secret)))
                {
                    redacted = redacted.Replace(secretValue, Redacted, StringComparison.Ordinal);
                }

                if (!string.Equals(text, redacted, StringComparison.Ordinal))
                {
                    return JsonValue.Create(redacted)!;
                }

                return jsonValue;

            default:
                return node;
        }
    }
}
