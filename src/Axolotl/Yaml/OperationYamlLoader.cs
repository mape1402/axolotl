using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Axolotl.Mesh.Http;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Axolotl.Mesh.Yaml;

/// <summary>
/// Loads operation versions from the supported YAML authoring format.
/// </summary>
public sealed class OperationYamlLoader : IOperationYamlLoader
{
    private static readonly IDeserializer Deserializer = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .IgnoreUnmatchedProperties()
        .Build();

    /// <summary>
    /// Loads an operation version from YAML text.
    /// </summary>
    /// <param name="yaml">The YAML document text.</param>
    /// <returns>The YAML load result.</returns>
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
            return OperationYamlLoadResult.Failure(new OperationError
            {
                Code = OperationErrorCode.AdapterConfigurationInvalid,
                Message = "YAML document could not be parsed.",
                Metadata = new Dictionary<string, string>
                {
                    ["exception.type"] = exception.GetType().Name
                }
            });
        }
    }

    private static OperationYamlLoadResult Convert(YamlOperationDocument document)
    {
        var errors = Validate(document);
        if (errors.Count > 0)
        {
            return OperationYamlLoadResult.Failure([.. errors]);
        }

        var adapterConfiguration = CreateAdapterConfiguration(document);
        if (adapterConfiguration is null)
        {
            return OperationYamlLoadResult.Failure(InvalidConfiguration(
                $"Adapter kind '{document.Kind}' is not supported by the YAML loader."));
        }

        return OperationYamlLoadResult.Success(new OperationVersion
        {
            OperationKey = document.Key!,
            Version = document.Version!,
            Kind = document.Kind!,
            Status = OperationVersionStatus.Ready,
            InputContract = document.Input?.Schema is null
                ? null
                : new OperationContractReference
                {
                    Id = document.Input.Schema,
                    Snapshot = document.Input.Snapshot is null
                        ? null
                        : JsonSerializer.SerializeToNode(document.Input.Snapshot, AxolotlJson.Options)?.AsObject()
                },
            OutputContract = document.Output?.Schema is null
                ? null
                : new OperationContractReference
                {
                    Id = document.Output.Schema,
                    Snapshot = document.Output.Snapshot is null
                        ? null
                        : JsonSerializer.SerializeToNode(document.Output.Snapshot, AxolotlJson.Options)?.AsObject()
                },
            RequestMapping = document.Mapping?.Request is null
                ? null
                : new OperationMappingReference
                {
                    Id = document.Mapping.Request
                },
            ResponseMapping = document.Mapping?.Response is null
                ? null
                : new OperationMappingReference
                {
                    Id = document.Mapping.Response
                },
            Validations = CreateValidationReferences(document),
            AdapterConfiguration = adapterConfiguration,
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
        else
        {
            ValidateAdapter(document.Adapter, errors);
        }

        return errors;
    }

    private static void ValidateAdapter(YamlAdapterDocument adapter, List<OperationError> errors)
    {
        if (adapter.Auth?.Mode is { } mode &&
            !Enum.TryParse<HttpAuthMode>(mode, ignoreCase: true, out _))
        {
            errors.Add(InvalidConfiguration($"HTTP auth mode '{mode}' is not supported."));
        }

        ValidateSecretReference(adapter.Auth?.Token, "HTTP auth token", errors);
        ValidateSecretReference(adapter.Auth?.Username, "HTTP auth username", errors);
        ValidateSecretReference(adapter.Auth?.Password, "HTTP auth password", errors);
    }

    private static void ValidateSecretReference(
        string? expression,
        string name,
        List<OperationError> errors)
    {
        if (!string.IsNullOrWhiteSpace(expression) &&
            !SecretReference.TryParse(expression, out _))
        {
            errors.Add(InvalidConfiguration($"{name} must be a supported secret reference."));
        }
    }

    private static AdapterConfiguration? CreateAdapterConfiguration(YamlOperationDocument document)
    {
        if (!string.Equals(document.Kind, HttpAdapterConfiguration.AdapterKind, StringComparison.Ordinal))
        {
            return null;
        }

        var adapter = document.Adapter!;
        var configuration = new HttpAdapterConfiguration
        {
            Method = adapter.Method ?? string.Empty,
            BaseUrl = adapter.BaseUrl ?? string.Empty,
            Path = adapter.Path ?? string.Empty,
            Query = adapter.Query ?? [],
            Headers = adapter.Headers ?? [],
            BodyTemplate = adapter.Body is null
                ? null
                : JsonSerializer.SerializeToNode(adapter.Body, AxolotlJson.Options),
            ExpectedStatusCodes = adapter.ExpectedStatusCodes ?? [],
            Auth = CreateAuthConfiguration(adapter.Auth),
            RequestBodySizeLimitBytes = adapter.RequestBodySizeLimitBytes,
            ResponseBodySizeLimitBytes = adapter.ResponseBodySizeLimitBytes
        };

        return configuration.ToAdapterConfiguration();
    }

    private static HttpAuthConfiguration? CreateAuthConfiguration(YamlAuthDocument? document)
    {
        if (document is null)
        {
            return null;
        }

        var mode = Enum.TryParse<HttpAuthMode>(document.Mode, ignoreCase: true, out var parsedMode)
            ? parsedMode
            : HttpAuthMode.None;

        return new HttpAuthConfiguration
        {
            Mode = mode,
            Token = ParseOptionalSecretReference(document.Token),
            Username = ParseOptionalSecretReference(document.Username),
            Password = ParseOptionalSecretReference(document.Password),
            HeaderName = document.HeaderName,
            QueryName = document.QueryName
        };
    }

    private static SecretReference? ParseOptionalSecretReference(string? expression)
    {
        return !string.IsNullOrWhiteSpace(expression) && SecretReference.TryParse(expression, out var reference)
            ? reference
            : null;
    }

    private static OperationValidationReference[] CreateValidationReferences(YamlOperationDocument document)
    {
        var validations = new List<OperationValidationReference>();

        if (document.Input?.Validation is not null)
        {
            validations.Add(new OperationValidationReference
            {
                Id = document.Input.Validation,
                Target = OperationValidationTarget.Input.ToString()
            });
        }

        if (document.Output?.Validation is not null)
        {
            validations.Add(new OperationValidationReference
            {
                Id = document.Output.Validation,
                Target = OperationValidationTarget.Output.ToString()
            });
        }

        return [.. validations];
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
        if (string.IsNullOrWhiteSpace(value))
        {
            return RetryBackoffStrategy.None;
        }

        return Enum.TryParse<RetryBackoffStrategy>(value, ignoreCase: true, out var strategy)
            ? strategy
            : RetryBackoffStrategy.None;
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

        public string? Name { get; set; }

        public YamlContractDocument? Input { get; set; }

        public YamlContractDocument? Output { get; set; }

        public YamlMappingDocument? Mapping { get; set; }

        public YamlAdapterDocument? Adapter { get; set; }

        public YamlExecutionDocument? Execution { get; set; }

        public YamlRedactionDocument? Redaction { get; set; }
    }

    private sealed class YamlContractDocument
    {
        public string? Schema { get; set; }

        public string? Validation { get; set; }

        public object? Snapshot { get; set; }
    }

    private sealed class YamlMappingDocument
    {
        public string? Request { get; set; }

        public string? Response { get; set; }
    }

    private sealed class YamlAdapterDocument
    {
        public string? Method { get; set; }

        public string? BaseUrl { get; set; }

        public string? Path { get; set; }

        public Dictionary<string, string>? Query { get; set; }

        public Dictionary<string, string>? Headers { get; set; }

        public object? Body { get; set; }

        public YamlAuthDocument? Auth { get; set; }

        public int[]? ExpectedStatusCodes { get; set; }

        public long? RequestBodySizeLimitBytes { get; set; }

        public long? ResponseBodySizeLimitBytes { get; set; }
    }

    private sealed class YamlAuthDocument
    {
        public string? Mode { get; set; }

        public string? Token { get; set; }

        public string? Username { get; set; }

        public string? Password { get; set; }

        public string? HeaderName { get; set; }

        public string? QueryName { get; set; }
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
