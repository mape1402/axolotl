using System.Text.RegularExpressions;

namespace Axolotl.Mesh;

public sealed partial record SecretReference
{
    public required SecretReferenceKind Kind { get; init; }

    public string? Provider { get; init; }

    public required string Key { get; init; }

    public required string Expression { get; init; }

    public static SecretReference Parse(string expression)
    {
        if (TryParse(expression, out var reference))
        {
            return reference;
        }

        throw new ArgumentException($"'{expression}' is not a supported secret reference expression.", nameof(expression));
    }

    public static bool TryParse(string expression, out SecretReference reference)
    {
        reference = default!;

        var match = SecretExpressionRegex().Match(expression);
        if (!match.Success || match.Value.Length != expression.Length)
        {
            return false;
        }

        return TryParseInner(match.Groups["inner"].Value, match.Value, out reference);
    }

    public static IReadOnlyList<SecretReference> Extract(string value)
    {
        var references = new List<SecretReference>();

        foreach (Match match in SecretExpressionRegex().Matches(value))
        {
            if (TryParseInner(match.Groups["inner"].Value, match.Value, out var reference))
            {
                references.Add(reference);
            }
        }

        return references;
    }

    private static bool TryParseInner(string inner, string expression, out SecretReference reference)
    {
        reference = default!;

        if (inner.StartsWith("env.", StringComparison.Ordinal))
        {
            var key = inner["env.".Length..];
            if (string.IsNullOrWhiteSpace(key))
            {
                return false;
            }

            reference = new SecretReference
            {
                Kind = SecretReferenceKind.Environment,
                Key = key,
                Expression = expression
            };

            return true;
        }

        if (inner.StartsWith("config:", StringComparison.Ordinal))
        {
            var key = inner["config:".Length..];
            if (string.IsNullOrWhiteSpace(key))
            {
                return false;
            }

            reference = new SecretReference
            {
                Kind = SecretReferenceKind.Configuration,
                Key = key,
                Expression = expression
            };

            return true;
        }

        if (inner.StartsWith("secret.", StringComparison.Ordinal))
        {
            var keyStart = "secret.".Length;
            var separator = inner.IndexOf('.', keyStart);
            if (separator < 0 || separator == keyStart || separator == inner.Length - 1)
            {
                return false;
            }

            reference = new SecretReference
            {
                Kind = SecretReferenceKind.Secret,
                Provider = inner[keyStart..separator],
                Key = inner[(separator + 1)..],
                Expression = expression
            };

            return true;
        }

        return false;
    }

    [GeneratedRegex(@"\$\{(?<inner>[^}]+)\}", RegexOptions.CultureInvariant)]
    private static partial Regex SecretExpressionRegex();
}

public enum SecretReferenceKind
{
    Secret,
    Environment,
    Configuration
}
