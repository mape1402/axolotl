using System.Text.Json;
using System.Text.Json.Nodes;
using Axolotl.Mesh;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Axolotl.Mesh.Yaml;

/// <summary>
/// Loads adapter-neutral operation versions from YAML authoring documents.
/// </summary>
public sealed class OperationYamlLoader : IOperationYamlLoader
{
    private static readonly IDeserializer Deserializer = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .IgnoreUnmatchedProperties()
        .Build();

    /// <inheritdoc />
    public OperationYamlLoadResult Load(string yaml)
    {
        if (string.IsNullOrWhiteSpace(yaml))
        {
            return OperationYamlLoadResult.Failure(InvalidConfiguration("YAML content is required."));
        }

        try
        {
            var document = Deserializer.Deserialize<YamlOperationDocument>(yaml);
            return document is null
                ? OperationYamlLoadResult.Failure(InvalidConfiguration("YAML document is empty."))
                : Convert(document);
        }
        catch (YamlDotNet.Core.YamlException exception)
        {
            return OperationYamlLoadResult.Failure(ParseFailure(exception));
        }
        catch (JsonException exception)
        {
            return OperationYamlLoadResult.Failure(ParseFailure(exception));
        }
        catch (NotSupportedException exception)
        {
            return OperationYamlLoadResult.Failure(ParseFailure(exception));
        }
    }

    private static OperationYamlLoadResult Convert(YamlOperationDocument document)
    {
        var errors = Validate(document);
        if (errors.Count > 0)
        {
            return OperationYamlLoadResult.Failure([.. errors]);
        }

        var settings = JsonSerializer.SerializeToNode(document.Adapter, AxolotlJson.Options) as JsonObject;
        if (settings is null)
        {
            return OperationYamlLoadResult.Failure(InvalidConfiguration("Adapter configuration must be an object."));
        }

        return OperationYamlLoadResult.Success(new OperationVersion
        {
            OperationKey = document.Key!,
            Version = document.Version!,
            Kind = document.Kind!,
            Status = OperationVersionStatus.Ready,
            InputContract = CreateContractReference(document.Input),
            OutputContract = CreateContractReference(document.Output),
            RequestMapping = CreateMappingReference(document.Mapping?.Request),
            ResponseMapping = CreateMappingReference(document.Mapping?.Response),
            Validations = CreateValidationReferences(document),
            AdapterConfiguration = new AdapterConfiguration
            {
                Kind = document.Kind!,
                Settings = settings,
                RequiredCapabilities = [document.Kind!]
            },
            ExecutionPolicy = CreateExecutionPolicy(document.Execution),
            RedactionPolicy = new RedactionPolicy
            {
                Headers = document.Redaction?.Headers ?? [],
                BodyPaths = document.Redaction?.BodyPaths ?? []
            }
        });
    }

    private static List<OperationError> Validate(YamlOperationDocument document)
    {
        var errors = new List<OperationError>();

        if (string.IsNullOrWhiteSpace(document.Key))
        {
            errors.Add(InvalidConfiguration("Operation key is required."));
        }

        if (string.IsNullOrWhiteSpace(document.Version))
        {
            errors.Add(InvalidConfiguration("Operation version is required."));
        }

        if (string.IsNullOrWhiteSpace(document.Kind))
        {
            errors.Add(InvalidConfiguration("Operation kind is required."));
        }

        if (document.Adapter is null)
        {
            errors.Add(InvalidConfiguration("Adapter configuration is required."));
        }

        return errors;
    }

    private static OperationContractReference? CreateContractReference(YamlContractDocument? document)
    {
        if (document?.Schema is null)
        {
            return null;
        }

        return new OperationContractReference
        {
            Id = document.Schema,
            Snapshot = document.Snapshot is null
                ? null
                : JsonSerializer.SerializeToNode(document.Snapshot, AxolotlJson.Options)?.AsObject()
        };
    }

    private static OperationMappingReference? CreateMappingReference(object? value)
    {
        if (value is null)
        {
            return null;
        }

        if (value is string id)
        {
            return new OperationMappingReference { Id = id };
        }

        var snapshot = JsonSerializer.SerializeToNode(value, AxolotlJson.Options)?.AsObject();
        if (snapshot is null)
        {
            return null;
        }

        return new OperationMappingReference
        {
            Id = snapshot["id"]?.GetValue<string>() ?? "inline",
            Provider = snapshot["provider"]?.GetValue<string>() ?? "default",
            Version = snapshot["version"]?.GetValue<string>(),
            Snapshot = snapshot
        };
    }

    private static OperationValidationReference[] CreateValidationReferences(YamlOperationDocument document)
    {
        var validations = new List<OperationValidationReference>();

        AddValidation(validations, document.Input?.Validation, OperationValidationTarget.Input);
        AddValidation(validations, document.Output?.Validation, OperationValidationTarget.Output);

        return [.. validations];
    }

    private static void AddValidation(
        ICollection<OperationValidationReference> validations,
        object? value,
        OperationValidationTarget target)
    {
        if (value is null)
        {
            return;
        }

        if (value is string id)
        {
            validations.Add(new OperationValidationReference
            {
                Id = id,
                Target = target.ToString()
            });
            return;
        }

        var snapshot = JsonSerializer.SerializeToNode(value, AxolotlJson.Options)?.AsObject();
        if (snapshot is null)
        {
            return;
        }

        validations.Add(new OperationValidationReference
        {
            Id = snapshot["id"]?.GetValue<string>() ?? "inline",
            Provider = snapshot["provider"]?.GetValue<string>() ?? "default",
            Version = snapshot["version"]?.GetValue<string>(),
            Target = target.ToString(),
            Snapshot = snapshot
        });
    }

    private static ExecutionPolicy CreateExecutionPolicy(YamlExecutionDocument? document)
    {
        return new ExecutionPolicy
        {
            TimeoutMs = document?.TimeoutMs,
            Retry = document?.Retry is null
                ? new RetryPolicy()
                : new RetryPolicy
                {
                    Attempts = document.Retry.Attempts,
                    Strategy = ParseRetryStrategy(document.Retry.Strategy),
                    InitialDelayMs = document.Retry.InitialDelayMs,
                    MaxDelayMs = document.Retry.MaxDelayMs,
                    JitterRatio = document.Retry.JitterRatio
                }
        };
    }

    private static RetryBackoffStrategy ParseRetryStrategy(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? RetryBackoffStrategy.None
            : Enum.TryParse<RetryBackoffStrategy>(value, ignoreCase: true, out var strategy)
                ? strategy
                : RetryBackoffStrategy.None;
    }

    private static OperationError ParseFailure(Exception exception)
    {
        return new OperationError
        {
            Code = OperationErrorCode.AdapterConfigurationInvalid,
            Message = "YAML document could not be parsed.",
            Metadata = new Dictionary<string, string>
            {
                ["exception.type"] = exception.GetType().Name
            }
        };
    }

    private static OperationError InvalidConfiguration(string message)
    {
        return new OperationError
        {
            Code = OperationErrorCode.AdapterConfigurationInvalid,
            Message = message
        };
    }

    private sealed class YamlOperationDocument
    {
        public string? Key { get; set; }

        public string? Version { get; set; }

        public string? Kind { get; set; }

        public YamlContractDocument? Input { get; set; }

        public YamlContractDocument? Output { get; set; }

        public YamlMappingDocument? Mapping { get; set; }

        public Dictionary<string, object>? Adapter { get; set; }

        public YamlExecutionDocument? Execution { get; set; }

        public YamlRedactionDocument? Redaction { get; set; }
    }

    private sealed class YamlContractDocument
    {
        public string? Schema { get; set; }

        public object? Validation { get; set; }

        public object? Snapshot { get; set; }
    }

    private sealed class YamlMappingDocument
    {
        public object? Request { get; set; }

        public object? Response { get; set; }
    }

    private sealed class YamlExecutionDocument
    {
        public int? TimeoutMs { get; set; }

        public YamlRetryDocument? Retry { get; set; }
    }

    private sealed class YamlRetryDocument
    {
        public int Attempts { get; set; }

        public string? Strategy { get; set; }

        public int? InitialDelayMs { get; set; }

        public int? MaxDelayMs { get; set; }

        public double? JitterRatio { get; set; }
    }

    private sealed class YamlRedactionDocument
    {
        public string[]? Headers { get; set; }

        public string[]? BodyPaths { get; set; }
    }
}
