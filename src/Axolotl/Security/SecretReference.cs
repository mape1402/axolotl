using System.Text.RegularExpressions;

namespace Axolotl.Mesh;

/// <summary>
/// Represents a reference to a secret, environment value, or configuration value.
/// </summary>
public sealed partial record SecretReference
{
    /// <summary>
    /// Gets the kind of secret reference.
    /// </summary>
    public required SecretReferenceKind Kind { get; init; }

    /// <summary>
    /// Gets the secret provider when <see cref="Kind"/> is <see cref="SecretReferenceKind.Secret"/>.
    /// </summary>
    public string? Provider { get; init; }

    /// <summary>
    /// Gets the provider-specific key.
    /// </summary>
    public required string Key { get; init; }

    /// <summary>
    /// Gets the original reference expression.
    /// </summary>
    public required string Expression { get; init; }

    /// <summary>
    /// Parses a complete secret reference expression.
    /// </summary>
    /// <param name="expression">The expression to parse.</param>
    /// <returns>The parsed secret reference.</returns>
    /// <exception cref="ArgumentException">Thrown when the expression is not supported.</exception>
    public static SecretReference Parse(string expression)
    {
        if (TryParse(expression, out var reference))
        {
            return reference;
        }

        throw new ArgumentException($"'{expression}' is not a supported secret reference expression.", nameof(expression));
    }

    /// <summary>
    /// Attempts to parse a complete secret reference expression.
    /// </summary>
    /// <param name="expression">The expression to parse.</param>
    /// <param name="reference">The parsed reference when parsing succeeds.</param>
    /// <returns><see langword="true"/> when parsing succeeds; otherwise, <see langword="false"/>.</returns>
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

    /// <summary>
    /// Extracts all supported secret reference expressions from a string.
    /// </summary>
    /// <param name="value">The string to scan.</param>
    /// <returns>The discovered secret references.</returns>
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

/// <summary>
/// Lists supported secret reference kinds.
/// </summary>
public enum SecretReferenceKind
{
    /// <summary>
    /// A reference to a named secret provider.
    /// </summary>
    Secret,

    /// <summary>
    /// A reference to an environment variable.
    /// </summary>
    Environment,

    /// <summary>
    /// A reference to a configuration value.
    /// </summary>
    Configuration
}
