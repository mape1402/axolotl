namespace Axolotl.Mesh;

internal static class SecretTemplate
{
    public static string ReplaceSecrets(string value, IReadOnlyDictionary<string, string> resolvedSecrets)
    {
        var result = value;
        foreach (var reference in SecretReference.Extract(value))
        {
            if (resolvedSecrets.TryGetValue(reference.Expression, out var resolvedValue))
            {
                result = result.Replace(reference.Expression, resolvedValue, StringComparison.Ordinal);
            }
        }

        return result;
    }
}
