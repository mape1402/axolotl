using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Axolotl.Mesh.Http;

internal static partial class HttpTemplateRenderer
{
    public static bool ContainsTemplate(string value)
    {
        return TemplateExpressionRegex().IsMatch(value);
    }

    public static string RenderString(
        string template,
        JsonNode? input,
        OperationExecutionContext context,
        IReadOnlyDictionary<string, string> resolvedSecrets)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(resolvedSecrets);

        return TemplateExpressionRegex().Replace(template, match =>
        {
            var value = Resolve(match.Groups["inner"].Value, match.Value, input, context, resolvedSecrets);
            return ToTemplateString(value);
        });
    }

    public static JsonNode? RenderNode(
        JsonNode? template,
        JsonNode? input,
        OperationExecutionContext context,
        IReadOnlyDictionary<string, string> resolvedSecrets)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(resolvedSecrets);

        return template switch
        {
            null => null,
            JsonObject jsonObject => RenderObject(jsonObject, input, context, resolvedSecrets),
            JsonArray jsonArray => RenderArray(jsonArray, input, context, resolvedSecrets),
            JsonValue jsonValue => RenderValue(jsonValue, input, context, resolvedSecrets),
            _ => template.DeepClone()
        };
    }

    private static JsonObject RenderObject(
        JsonObject template,
        JsonNode? input,
        OperationExecutionContext context,
        IReadOnlyDictionary<string, string> resolvedSecrets)
    {
        var rendered = new JsonObject();
        foreach (var property in template)
        {
            rendered[property.Key] = RenderNode(property.Value, input, context, resolvedSecrets);
        }

        return rendered;
    }

    private static JsonArray RenderArray(
        JsonArray template,
        JsonNode? input,
        OperationExecutionContext context,
        IReadOnlyDictionary<string, string> resolvedSecrets)
    {
        var rendered = new JsonArray();
        foreach (var item in template)
        {
            rendered.Add(RenderNode(item, input, context, resolvedSecrets));
        }

        return rendered;
    }

    private static JsonNode? RenderValue(
        JsonValue template,
        JsonNode? input,
        OperationExecutionContext context,
        IReadOnlyDictionary<string, string> resolvedSecrets)
    {
        if (!template.TryGetValue<string>(out var value) || !ContainsTemplate(value))
        {
            return template.DeepClone();
        }

        var match = TemplateExpressionRegex().Match(value);
        if (match.Success && match.Index == 0 && match.Length == value.Length)
        {
            return Resolve(match.Groups["inner"].Value, match.Value, input, context, resolvedSecrets);
        }

        return JsonValue.Create(RenderString(value, input, context, resolvedSecrets));
    }

    private static JsonNode Resolve(
        string expression,
        string originalExpression,
        JsonNode? input,
        OperationExecutionContext context,
        IReadOnlyDictionary<string, string> resolvedSecrets)
    {
        if (expression.StartsWith("secret.", StringComparison.Ordinal) ||
            expression.StartsWith("env.", StringComparison.Ordinal) ||
            expression.StartsWith("config:", StringComparison.Ordinal))
        {
            if (resolvedSecrets.TryGetValue(originalExpression, out var secretValue))
            {
                return JsonValue.Create(secretValue)!;
            }

            throw new HttpTemplateException($"Template expression '{originalExpression}' could not be resolved from secrets.");
        }

        if (expression.StartsWith("input.", StringComparison.Ordinal))
        {
            var path = expression["input.".Length..];
            if (TryGetJsonPath(input, path, out var value))
            {
                return value?.DeepClone() ?? JsonValue.Create((string?)null)!;
            }

            throw new HttpTemplateException($"Template expression '{originalExpression}' could not be resolved from input.");
        }

        if (expression.StartsWith("context.", StringComparison.Ordinal))
        {
            return ResolveContextValue(expression["context.".Length..], originalExpression, context);
        }

        if (expression.StartsWith("metadata.", StringComparison.Ordinal))
        {
            var key = expression["metadata.".Length..];
            if (context.Metadata.TryGetValue(key, out var metadataValue))
            {
                return JsonValue.Create(metadataValue)!;
            }

            throw new HttpTemplateException($"Template expression '{originalExpression}' could not be resolved from metadata.");
        }

        throw new HttpTemplateException($"Template expression '{originalExpression}' is not supported.");
    }

    private static JsonNode ResolveContextValue(
        string path,
        string originalExpression,
        OperationExecutionContext context)
    {
        var value = path switch
        {
            "correlationId" => context.CorrelationId,
            "causationId" => context.CausationId,
            "idempotencyKey" => context.IdempotencyKey,
            _ when path.StartsWith("metadata.", StringComparison.Ordinal) &&
                context.Metadata.TryGetValue(path["metadata.".Length..], out var metadataValue) => metadataValue,
            _ => null
        };

        return value is not null
            ? JsonValue.Create(value)!
            : throw new HttpTemplateException($"Template expression '{originalExpression}' could not be resolved from context.");
    }

    private static bool TryGetJsonPath(JsonNode? node, string path, out JsonNode? value)
    {
        value = node;

        foreach (var segment in path.Split('.', StringSplitOptions.RemoveEmptyEntries))
        {
            switch (value)
            {
                case JsonObject jsonObject when jsonObject.TryGetPropertyValue(segment, out var next):
                    value = next;
                    break;

                case JsonArray jsonArray when int.TryParse(segment, out var index) &&
                    index >= 0 &&
                    index < jsonArray.Count:
                    value = jsonArray[index];
                    break;

                default:
                    value = null;
                    return false;
            }
        }

        return true;
    }

    private static string ToTemplateString(JsonNode value)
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

    [GeneratedRegex(@"\$\{(?<inner>[^}]+)\}", RegexOptions.CultureInvariant)]
    private static partial Regex TemplateExpressionRegex();
}
