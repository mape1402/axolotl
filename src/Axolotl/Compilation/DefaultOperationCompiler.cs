using System.Text.Json;
using System.Text.Json.Nodes;

namespace Axolotl.Mesh;

/// <summary>
/// Default implementation of <see cref="IOperationCompiler"/>.
/// </summary>
public sealed class DefaultOperationCompiler : IOperationCompiler
{
    /// <inheritdoc />
    public OperationCompileResult Compile(OperationVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);

        var errors = Validate(version);
        if (errors.Count > 0)
        {
            return OperationCompileResult.Failure([.. errors]);
        }

        var requiredSecrets = CollectSecretReferences(version);
        var requiredCapabilities = CollectCapabilities(version);

        var compiledWithoutChecksum = new CompiledOperation
        {
            OperationKey = version.OperationKey,
            Version = version.Version,
            Kind = version.Kind,
            InputContract = Clone(version.InputContract),
            OutputContract = Clone(version.OutputContract),
            RequestMapping = Clone(version.RequestMapping),
            ResponseMapping = Clone(version.ResponseMapping),
            Validations = CloneArray(version.Validations),
            AdapterConfiguration = Clone(version.AdapterConfiguration)!,
            ExecutionPolicy = Clone(version.ExecutionPolicy)!,
            RequiredSecrets = [.. requiredSecrets],
            RequiredCapabilities = [.. requiredCapabilities],
            RedactionPolicy = Clone(version.RedactionPolicy)!,
            Metadata = new Dictionary<string, string>(version.Metadata, StringComparer.Ordinal),
            Checksum = string.Empty
        };

        var checksum = OperationChecksum.Compute(compiledWithoutChecksum);

        return OperationCompileResult.Success(compiledWithoutChecksum with
        {
            Checksum = checksum
        });
    }

    private static List<OperationError> Validate(OperationVersion version)
    {
        var errors = new List<OperationError>();

        if (string.IsNullOrWhiteSpace(version.OperationKey))
        {
            errors.Add(InvalidConfiguration("Operation key is required."));
        }

        if (string.IsNullOrWhiteSpace(version.Version))
        {
            errors.Add(InvalidConfiguration("Operation version is required."));
        }

        if (string.IsNullOrWhiteSpace(version.Kind))
        {
            errors.Add(InvalidConfiguration("Operation kind is required."));
        }

        if (version.AdapterConfiguration is null)
        {
            errors.Add(InvalidConfiguration("Adapter configuration is required."));
        }
        else if (!string.Equals(version.Kind, version.AdapterConfiguration.Kind, StringComparison.Ordinal))
        {
            errors.Add(InvalidConfiguration("Operation kind must match adapter configuration kind."));
        }

        return errors;
    }

    private static OperationError InvalidConfiguration(string message)
    {
        return new OperationError
        {
            Code = OperationErrorCode.AdapterConfigurationInvalid,
            Message = message
        };
    }

    private static IReadOnlyList<SecretReference> CollectSecretReferences(OperationVersion version)
    {
        var references = new Dictionary<string, SecretReference>(StringComparer.Ordinal);

        foreach (var reference in version.SecretRequirements)
        {
            references.TryAdd(reference.Expression, reference);
        }

        CollectSecretReferences(version.AdapterConfiguration.Settings, references);

        return references.Values
            .OrderBy(reference => reference.Expression, StringComparer.Ordinal)
            .ToArray();
    }

    private static void CollectSecretReferences(JsonNode? node, IDictionary<string, SecretReference> references)
    {
        switch (node)
        {
            case JsonObject jsonObject:
                foreach (var property in jsonObject)
                {
                    CollectSecretReferences(property.Value, references);
                }

                break;

            case JsonArray jsonArray:
                foreach (var item in jsonArray)
                {
                    CollectSecretReferences(item, references);
                }

                break;

            case JsonValue jsonValue when jsonValue.TryGetValue<string>(out var value):
                foreach (var reference in SecretReference.Extract(value))
                {
                    references.TryAdd(reference.Expression, reference);
                }

                break;
        }
    }

    private static IReadOnlyList<string> CollectCapabilities(OperationVersion version)
    {
        return version.AdapterConfiguration.RequiredCapabilities
            .Append(version.Kind)
            .Where(capability => !string.IsNullOrWhiteSpace(capability))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(capability => capability, StringComparer.Ordinal)
            .ToArray();
    }

    private static T? Clone<T>(T? value)
    {
        if (value is null)
        {
            return default;
        }

        var json = JsonSerializer.Serialize(value, AxolotlJson.Options);
        return JsonSerializer.Deserialize<T>(json, AxolotlJson.Options);
    }

    private static T[] CloneArray<T>(IReadOnlyCollection<T> values)
    {
        if (values.Count == 0)
        {
            return [];
        }

        var json = JsonSerializer.Serialize(values, AxolotlJson.Options);
        return JsonSerializer.Deserialize<T[]>(json, AxolotlJson.Options) ?? [];
    }
}
