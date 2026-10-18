using System.Text.Json;
using System.Text.Json.Nodes;
using Axolotl.Mesh;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Axolotl.Mesh.Integration.Tests;

/// <summary>
/// Verifies core contracts and failure paths that every Axolotl module relies on.
/// </summary>
[TestClass]
public sealed class CoreAndDefinitionCoverageTests
{
    /// <summary>
    /// Verifies compilation validation, deep copies, secret discovery, and deterministic capabilities.
    /// </summary>
    [TestMethod]
    public void CompilerValidatesAndCreatesIndependentCompiledOperations()
    {
        var compiler = new DefaultOperationCompiler();

        Assert.ThrowsException<ArgumentNullException>(() => compiler.Compile(null!));

        var invalid = compiler.Compile(new OperationVersion
        {
            OperationKey = string.Empty,
            Version = string.Empty,
            Kind = string.Empty,
            AdapterConfiguration = null!
        });

        Assert.IsFalse(invalid.Succeeded);
        Assert.AreEqual(4, invalid.Errors.Length);

        var mismatched = compiler.Compile(CreateVersion() with
        {
            AdapterConfiguration = new AdapterConfiguration
            {
                Kind = "different",
                Settings = new JsonObject()
            }
        });

        Assert.IsFalse(mismatched.Succeeded);
        Assert.AreEqual(OperationErrorCode.AdapterConfigurationInvalid, mismatched.Errors[0].Code);

        var version = CreateVersion() with
        {
            SecretRequirements =
            [
                SecretReference.Parse("${secret.vault.token}"),
                SecretReference.Parse("${secret.vault.token}")
            ],
            AdapterConfiguration = new AdapterConfiguration
            {
                Kind = "test",
                RequiredCapabilities = ["", "test", "alpha", "alpha"],
                Settings = new JsonObject
                {
                    ["nested"] = new JsonArray("${env.VALUE}", new JsonObject
                    {
                        ["config"] = "${config:Settings:Url}"
                    })
                }
            },
            Validations =
            [
                new OperationValidationReference
                {
                    Id = "validation",
                    Provider = "default",
                    Target = "input"
                }
            ],
            Metadata = new Dictionary<string, string>
            {
                ["owner"] = "tests"
            }
        };

        var result = compiler.Compile(version);

        Assert.IsTrue(result.Succeeded);
        Assert.IsNotNull(result.Operation);
        CollectionAssert.AreEqual(new[] { "alpha", "test" }, result.Operation.RequiredCapabilities.ToArray());
        CollectionAssert.AreEqual(
            new[] { "${config:Settings:Url}", "${env.VALUE}", "${secret.vault.token}" },
            result.Operation.RequiredSecrets.Select(reference => reference.Expression).ToArray());
        Assert.AreNotSame(version.AdapterConfiguration.Settings, result.Operation.AdapterConfiguration.Settings);
        Assert.AreNotSame(version.Metadata, result.Operation.Metadata);

        ((JsonObject)version.AdapterConfiguration.Settings)["changed"] = true;
        version.Metadata["owner"] = "changed";

        Assert.IsNull(result.Operation.AdapterConfiguration.Settings["changed"]);
        Assert.AreEqual("tests", result.Operation.Metadata["owner"]);
        Assert.IsTrue(result.Operation.Checksum.StartsWith("sha256:", StringComparison.Ordinal));
    }

    /// <summary>
    /// Verifies the serializer preserves typed, JSON, metadata, and output conversion semantics.
    /// </summary>
    [TestMethod]
    public void PayloadSerializerSupportsEveryPublicPayloadShape()
    {
        var serializer = new DefaultOperationPayloadSerializer();
        var node = new JsonObject { ["value"] = "original" };

        Assert.IsNull(serializer.SerializeInput<string?>(null));
        var clonedNode = serializer.SerializeInput(node)!;
        node["value"] = "changed";
        Assert.AreEqual("original", clonedNode["value"]?.GetValue<string>());

        var modelNode = serializer.SerializeInput(new PayloadModel
        {
            Name = "Ada",
            Active = true
        });
        Assert.AreEqual("Ada", modelNode?["name"]?.GetValue<string>());

        CollectionAssert.AreEqual(
            new[] { "one" },
            serializer.SerializeMetadata(new Dictionary<string, string> { ["key"] = "one" }).Values.ToArray());
        var objectMetadata = serializer.SerializeMetadata(new Dictionary<string, object?>
        {
            ["number"] = 7,
            ["removed"] = null
        });
        Assert.AreEqual("7", objectMetadata["number"]);
        Assert.IsFalse(objectMetadata.ContainsKey("removed"));
        Assert.AreEqual(0, serializer.SerializeMetadata<string>("not-an-object").Count);

        var modelMetadata = serializer.SerializeMetadata(new
        {
            Name = "Ada",
            Active = true,
            Count = 2,
            Value = new[] { 1, 2 }
        });
        Assert.AreEqual("Ada", modelMetadata["name"]);
        Assert.AreEqual("true", modelMetadata["active"]);
        Assert.AreEqual("2", modelMetadata["count"]);
        Assert.AreEqual("[1,2]", modelMetadata["value"]);
        Assert.AreEqual(0, serializer.SerializeMetadata<object?>(null).Count);

        var jsonOutput = serializer.DeserializeOutput<JsonNode>(new JsonObject { ["value"] = 1 });
        Assert.AreEqual(1, jsonOutput?["value"]?.GetValue<int>());
        var typedOutput = serializer.DeserializeOutput<PayloadModel>(new JsonObject
        {
            ["name"] = "Grace",
            ["active"] = false
        });
        Assert.AreEqual("Grace", typedOutput?.Name);
        Assert.IsFalse(typedOutput?.Active ?? true);
        Assert.IsNull(serializer.DeserializeOutput<PayloadModel>(null));
    }

    /// <summary>
    /// Verifies redaction applies header, metadata, JSON-path, and secret-value rules without mutating input.
    /// </summary>
    [TestMethod]
    public void RedactionServiceCoversHeadersMetadataAndPayloads()
    {
        var service = DefaultRedactionService.Instance;
        var policy = new RedactionPolicy
        {
            Headers = ["Authorization", "X-Secret"],
            BodyPaths = ["$.credentials.password", "$.missing", "not-a-path", "$.empty"]
        };
        var secrets = new Dictionary<string, string>
        {
            ["token"] = "token-value",
            ["empty"] = string.Empty
        };

        Assert.IsNull(service.RedactPayload(null, policy, secrets));
        Assert.IsNull(service.RedactText(null, secrets));
        Assert.AreEqual("ordinary", service.RedactText("ordinary", secrets));
        Assert.AreEqual("[REDACTED]", service.RedactText("token-value", secrets));

        var headers = service.RedactHeaders(new Dictionary<string, string>
        {
            ["Authorization"] = "Bearer token-value",
            ["Accept"] = "token-value"
        }, policy, secrets);
        Assert.AreEqual("[REDACTED]", headers["Authorization"]);
        Assert.AreEqual("[REDACTED]", headers["Accept"]);

        var payload = new JsonObject
        {
            ["credentials"] = new JsonObject { ["password"] = "plain" },
            ["empty"] = "value",
            ["array"] = new JsonArray("token-value", null, new JsonObject { ["nested"] = "token-value" })
        };
        var redactedPayload = service.RedactPayload(payload, policy, secrets)!.AsObject();
        Assert.AreEqual("[REDACTED]", redactedPayload["credentials"]?["password"]?.GetValue<string>());
        Assert.AreEqual("[REDACTED]", redactedPayload["array"]?[0]?.GetValue<string>());
        Assert.AreEqual("[REDACTED]", redactedPayload["array"]?[2]?["nested"]?.GetValue<string>());
        Assert.AreEqual("plain", payload["credentials"]?["password"]?.GetValue<string>());

        var diagnostic = service.RedactDiagnostics(
        [
            new OperationDiagnostic
            {
                Name = "test",
                Message = "token-value",
                Metadata = new Dictionary<string, string>
                {
                    ["Authorization"] = "visible",
                    ["http.response.header.X-Secret"] = "visible",
                    ["other"] = "token-value"
                }
            }
        ], policy, secrets).Single();
        Assert.AreEqual("[REDACTED]", diagnostic.Message);
        Assert.AreEqual("[REDACTED]", diagnostic.Metadata["Authorization"]);
        Assert.AreEqual("[REDACTED]", diagnostic.Metadata["http.response.header.X-Secret"]);
        Assert.AreEqual("[REDACTED]", diagnostic.Metadata["other"]);

        var error = service.RedactError(new OperationError
        {
            Code = OperationErrorCode.AdapterExecutionFailed,
            Message = "token-value",
            Metadata = new Dictionary<string, string> { ["suffix.Authorization"] = "visible" },
            Diagnostics = [diagnostic]
        }, policy, secrets);
        Assert.AreEqual("[REDACTED]", error.Message);
        Assert.AreEqual("[REDACTED]", error.Metadata["suffix.Authorization"]);
    }

    /// <summary>
    /// Verifies all supported template sources, JSON node forms, and unresolved-expression failures.
    /// </summary>
    [TestMethod]
    public void TemplateRendererSupportsAndRejectsExpectedExpressions()
    {
        var renderer = new DefaultOperationTemplateRenderer();
        var context = new OperationExecutionContext
        {
            CorrelationId = "corr",
            CausationId = "cause",
            IdempotencyKey = "idem",
            Metadata = new Dictionary<string, string>
            {
                ["source"] = "metadata",
                ["inner"] = "context-metadata"
            }
        };
        var input = new JsonObject
        {
            ["name"] = "Ada",
            ["flag"] = true,
            ["nested"] = new JsonObject { ["value"] = 7 },
            ["items"] = new JsonArray("first", null)
        };
        var secrets = new Dictionary<string, string>
        {
            ["${secret.vault.token}"] = "secret",
            ["${env.VALUE}"] = "environment",
            ["${config:Service:Url}"] = "configuration"
        };

        Assert.IsTrue(renderer.ContainsTemplate("${input.name}"));
        Assert.IsFalse(renderer.ContainsTemplate("plain"));
        Assert.AreEqual("prefix-Ada-true", renderer.RenderString("prefix-${input.name}-${input.flag}", input, context, secrets));
        Assert.AreEqual("secret|environment|configuration", renderer.RenderString(
            "${secret.vault.token}|${env.VALUE}|${config:Service:Url}", input, context, secrets));
        Assert.AreEqual("corr/cause/idem/context-metadata/metadata", renderer.RenderString(
            "${context.correlationId}/${context.causationId}/${context.idempotencyKey}/${context.metadata.inner}/${metadata.source}",
            input,
            context,
            secrets));

        var rendered = renderer.RenderNode(new JsonObject
        {
            ["exactNumber"] = "${input.nested.value}",
            ["arrayItem"] = "${input.items.0}",
            ["nullItem"] = "${input.items.1}",
            ["embedded"] = "name-${input.name}",
            ["plain"] = 3,
            ["values"] = new JsonArray("${input.name}", true)
        }, input, context, secrets)!.AsObject();
        Assert.AreEqual(7, rendered["exactNumber"]?.GetValue<int>());
        Assert.AreEqual("first", rendered["arrayItem"]?.GetValue<string>());
        Assert.IsNull(rendered["nullItem"]);
        Assert.AreEqual("name-Ada", rendered["embedded"]?.GetValue<string>());
        Assert.AreEqual(3, rendered["plain"]?.GetValue<int>());
        Assert.AreEqual("Ada", rendered["values"]?[0]?.GetValue<string>());
        Assert.IsNull(renderer.RenderNode(null, input, context, secrets));

        Assert.ThrowsException<OperationTemplateException>(() => renderer.RenderString("${input.missing}", input, context, secrets));
        Assert.ThrowsException<OperationTemplateException>(() => renderer.RenderString("${input.items.bad}", input, context, secrets));
        Assert.ThrowsException<OperationTemplateException>(() => renderer.RenderString("${context.unknown}", input, context, secrets));
        Assert.ThrowsException<OperationTemplateException>(() => renderer.RenderString("${metadata.unknown}", input, context, secrets));
        Assert.ThrowsException<OperationTemplateException>(() => renderer.RenderString("${unknown.value}", input, context, secrets));
        Assert.ThrowsException<OperationTemplateException>(() => renderer.RenderString("${secret.vault.missing}", input, context, secrets));
        Assert.ThrowsException<ArgumentNullException>(() => renderer.RenderString(null!, input, context, secrets));
        Assert.ThrowsException<ArgumentNullException>(() => renderer.RenderString("value", input, null!, secrets));
        Assert.ThrowsException<ArgumentNullException>(() => renderer.RenderNode(input, input, context, null!));
    }

    /// <summary>
    /// Verifies resolution caching, decoder selection, invalidation, and invalid raw definitions.
    /// </summary>
    [TestMethod]
    public async Task ResolverCachesOnlyValidDefinitionsAndSupportsInvalidation()
    {
        var version = CreateVersion();
        var store = new InMemoryDefinitionStore(
        [
            CreateStored("unsupported", "other", "ignored"),
            CreateStored("invalid", "test", "invalid"),
            CreateStored("wrong-key", "test", "wrong-key"),
            CreateStored("valid", "test", "valid")
        ]);
        var decoder = new ControlledDecoder("test", version);
        var resolver = new DefaultOperationResolver(
            store,
            new OperationDefinitionDecoderRegistry([decoder]),
            new DefaultOperationCompiler());

        Assert.ThrowsException<ArgumentException>(() => resolver.ResolveAsync(string.Empty).AsTask().GetAwaiter().GetResult());
        Assert.ThrowsException<ArgumentException>(() => resolver.Invalidate(" "));
        Assert.ThrowsException<ArgumentNullException>(() => new DefaultOperationResolver(null!, new OperationDefinitionDecoderRegistry([]), new DefaultOperationCompiler()));
        Assert.ThrowsException<ArgumentNullException>(() => new DefaultOperationResolver(store, null!, new DefaultOperationCompiler()));
        Assert.ThrowsException<ArgumentNullException>(() => new DefaultOperationResolver(store, new OperationDefinitionDecoderRegistry([]), null!));

        var first = await resolver.ResolveAsync("test.operation");
        var second = await resolver.ResolveAsync("test.operation");
        Assert.IsNotNull(first);
        Assert.AreSame(first, second);
        Assert.AreEqual(1, store.ReadCount);

        resolver.Invalidate("test.operation");
        var third = await resolver.ResolveAsync("test.operation");
        Assert.IsNotNull(third);
        Assert.AreEqual(2, store.ReadCount);

        resolver.InvalidateAll();
        await resolver.ResolveAsync("test.operation", "1.0.0");
        Assert.AreEqual(3, store.ReadCount);

        var missing = await resolver.ResolveAsync("missing");
        Assert.IsNull(missing);
        Assert.AreEqual(4, store.ReadCount);
    }

    /// <summary>
    /// Verifies provider registries, the empty store, retry delays, and secret JSON edge cases.
    /// </summary>
    [TestMethod]
    public async Task RegistriesAndSupportingContractsHandleSuccessAndFailurePaths()
    {
        var operation = Compile(CreateVersion());
        var mapper = new CapturingMapper("custom");
        var mapperRegistry = new OperationPayloadMapperRegistry([mapper]);
        var mapped = await mapperRegistry.MapAsync(new OperationMappingRequest
        {
            Operation = operation,
            Stage = OperationMappingStage.Request,
            Mapping = new OperationMappingReference { Id = "map", Provider = "custom" },
            Payload = new JsonObject()
        }, CancellationToken.None);
        Assert.IsTrue(mapped.Succeeded);
        Assert.AreEqual(1, mapper.CallCount);

        var missingMapper = await mapperRegistry.MapAsync(new OperationMappingRequest
        {
            Operation = operation,
            Stage = OperationMappingStage.Response,
            Mapping = new OperationMappingReference { Id = "map", Provider = "missing" }
        }, CancellationToken.None);
        Assert.IsFalse(missingMapper.Succeeded);
        Assert.AreEqual(OperationErrorCode.MappingFailed, missingMapper.Error?.Code);
        Assert.ThrowsException<ArgumentNullException>(() => new OperationPayloadMapperRegistry(null!));

        var validator = new CapturingValidator("custom", fail: true);
        var validatorRegistry = new OperationPayloadValidatorRegistry([new CapturingValidator("default", fail: false), validator]);
        var validation = await validatorRegistry.ValidateAsync(new OperationValidationRequest
        {
            Operation = operation,
            Target = OperationValidationTarget.Input,
            Validations =
            [
                new OperationValidationReference { Id = "one", Provider = "custom" },
                new OperationValidationReference { Id = "two", Provider = "missing" }
            ]
        }, CancellationToken.None);
        Assert.IsFalse(validation.Succeeded);
        Assert.AreEqual(2, validation.Errors.Length);
        Assert.AreEqual(1, validator.CallCount);
        var defaultValidation = await validatorRegistry.ValidateAsync(new OperationValidationRequest
        {
            Operation = operation,
            Target = OperationValidationTarget.Output
        }, CancellationToken.None);
        Assert.IsTrue(defaultValidation.Succeeded);
        Assert.ThrowsException<ArgumentNullException>(() => new OperationPayloadValidatorRegistry(null!));

        var emptyStore = EmptyOperationDefinitionStore.Instance;
        var definitions = new List<StoredOperationDefinition>();
        await foreach (var definition in emptyStore.ReadAsync())
        {
            definitions.Add(definition);
        }

        Assert.AreEqual(0, definitions.Count);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in emptyStore.ReadAsync(cancellationToken: cancellation.Token))
            {
            }
        });
        await Assert.ThrowsExceptionAsync<NotSupportedException>(async () => await emptyStore.UpsertAsync(new OperationDefinitionWriteRequest
        {
            Id = "id",
            Format = "test",
            Content = "content"
        }));
        await Assert.ThrowsExceptionAsync<NotSupportedException>(async () => await emptyStore.DeleteAsync("id"));
        await Assert.ThrowsExceptionAsync<ArgumentException>(async () => await emptyStore.DeleteAsync(" "));

        var delays = DefaultRetryDelayStrategy.Instance;
        Assert.AreEqual(TimeSpan.Zero, delays.GetDelay(new RetryPolicy { Strategy = RetryBackoffStrategy.None }, 1));
        Assert.AreEqual(TimeSpan.Zero, delays.GetDelay(new RetryPolicy { Strategy = RetryBackoffStrategy.Fixed }, 0));
        Assert.AreEqual(TimeSpan.FromMilliseconds(3), delays.GetDelay(new RetryPolicy { Strategy = RetryBackoffStrategy.Fixed, InitialDelayMs = 3 }, 1));
        Assert.AreEqual(TimeSpan.FromMilliseconds(6), delays.GetDelay(new RetryPolicy { Strategy = RetryBackoffStrategy.Linear, InitialDelayMs = 3 }, 2));
        Assert.AreEqual(TimeSpan.FromMilliseconds(12), delays.GetDelay(new RetryPolicy { Strategy = RetryBackoffStrategy.Exponential, InitialDelayMs = 3 }, 3));
        Assert.AreEqual(TimeSpan.FromMilliseconds(5), delays.GetDelay(new RetryPolicy { Strategy = RetryBackoffStrategy.Exponential, InitialDelayMs = 3, MaxDelayMs = 5 }, 3));
        var jittered = delays.GetDelay(new RetryPolicy { Strategy = RetryBackoffStrategy.Fixed, InitialDelayMs = 100, JitterRatio = 1.5 }, 1);
        Assert.IsTrue(jittered >= TimeSpan.Zero && jittered <= TimeSpan.FromMilliseconds(200));
        Assert.ThrowsException<ArgumentNullException>(() => delays.GetDelay(null!, 1));

        Assert.IsFalse(SecretReference.TryParse("invalid", out _));
        Assert.IsFalse(SecretReference.TryParse("${env.}", out _));
        Assert.IsFalse(SecretReference.TryParse("${config:}", out _));
        Assert.IsFalse(SecretReference.TryParse("${secret.provider}", out _));
        Assert.IsFalse(SecretReference.TryParse("${secret..key}", out _));
        Assert.AreEqual(0, SecretReference.Extract("${unknown.value}").Count);
        Assert.ThrowsException<ArgumentException>(() => SecretReference.Parse("invalid"));
        Assert.IsNull(JsonSerializer.Deserialize<SecretReference>("null", AxolotlJson.Options));
        Assert.AreEqual("${env.VALUE}", JsonSerializer.Deserialize<SecretReference>("\"${env.VALUE}\"", AxolotlJson.Options)?.Expression);
        Assert.AreEqual("${config:Section:Value}", JsonSerializer.Deserialize<SecretReference>("{\"expression\":\"${config:Section:Value}\"}", AxolotlJson.Options)?.Expression);
        Assert.ThrowsException<JsonException>(() => JsonSerializer.Deserialize<SecretReference>("{}", AxolotlJson.Options));
        Assert.ThrowsException<JsonException>(() => JsonSerializer.Deserialize<SecretReference>("42", AxolotlJson.Options));

        var emptyResolver = EmptySecretResolver.Instance;
        Assert.IsNull(await emptyResolver.ResolveAsync(SecretReference.Parse("${env.VALUE}"), new OperationExecutionContext(), CancellationToken.None));
        await Assert.ThrowsExceptionAsync<ArgumentNullException>(async () => await emptyResolver.ResolveAsync(null!, new OperationExecutionContext(), CancellationToken.None));
        await Assert.ThrowsExceptionAsync<ArgumentNullException>(async () => await emptyResolver.ResolveAsync(SecretReference.Parse("${env.VALUE}"), null!, CancellationToken.None));

        var capability = new AdapterCapability { Name = "test", Version = "1.0" };
        Assert.AreEqual("test", capability.Name);
        Assert.AreEqual("1.0", capability.Version);
        Assert.AreNotEqual(OperationChecksum.Compute(new[] { 1, 2 }), OperationChecksum.Compute(new[] { 2, 1 }));
    }

    private static OperationVersion CreateVersion()
    {
        return new OperationVersion
        {
            OperationKey = "test.operation",
            Version = "1.0.0",
            Kind = "test",
            AdapterConfiguration = new AdapterConfiguration
            {
                Kind = "test",
                Settings = new JsonObject()
            }
        };
    }

    private static CompiledOperation Compile(OperationVersion version)
    {
        var result = new DefaultOperationCompiler().Compile(version);
        Assert.IsTrue(result.Succeeded);
        Assert.IsNotNull(result.Operation);
        return result.Operation;
    }

    private static StoredOperationDefinition CreateStored(string id, string format, string content)
    {
        return new StoredOperationDefinition
        {
            Id = id,
            Format = format,
            Content = content,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };
    }

    private sealed class PayloadModel
    {
        public required string Name { get; init; }

        public bool Active { get; init; }
    }

    private sealed class InMemoryDefinitionStore : IOperationDefinitionStore
    {
        private readonly IReadOnlyCollection<StoredOperationDefinition> definitions;

        public InMemoryDefinitionStore(IReadOnlyCollection<StoredOperationDefinition> definitions)
        {
            this.definitions = definitions;
        }

        public int ReadCount { get; private set; }

        public async IAsyncEnumerable<StoredOperationDefinition> ReadAsync(
            OperationDefinitionFilter? filter = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            ReadCount++;
            await Task.CompletedTask;
            foreach (var definition in definitions)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return definition;
            }
        }

        public ValueTask<StoredOperationDefinition> UpsertAsync(OperationDefinitionWriteRequest request, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public ValueTask<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class ControlledDecoder : IOperationDefinitionDecoder
    {
        private readonly OperationVersion validVersion;

        public ControlledDecoder(string format, OperationVersion validVersion)
        {
            Format = format;
            this.validVersion = validVersion;
        }

        public string Format { get; }

        public ValueTask<OperationDefinitionDecodeResult> DecodeAsync(
            StoredOperationDefinition definition,
            CancellationToken cancellationToken = default)
        {
            return definition.Content switch
            {
                "invalid" => ValueTask.FromResult(OperationDefinitionDecodeResult.Failure(new OperationError
                {
                    Code = OperationErrorCode.AdapterConfigurationInvalid,
                    Message = "Invalid"
                })),
                "wrong-key" => ValueTask.FromResult(OperationDefinitionDecodeResult.Success(validVersion with
                {
                    OperationKey = "another.operation"
                })),
                _ => ValueTask.FromResult(OperationDefinitionDecodeResult.Success(validVersion))
            };
        }
    }

    private sealed class CapturingMapper : IOperationPayloadMapper
    {
        public CapturingMapper(string provider)
        {
            Provider = provider;
        }

        public string Provider { get; }

        public int CallCount { get; private set; }

        public ValueTask<OperationMappingResult> MapAsync(OperationMappingRequest request, CancellationToken cancellationToken)
        {
            CallCount++;
            return ValueTask.FromResult(OperationMappingResult.Success(request.Payload));
        }
    }

    private sealed class CapturingValidator : IOperationPayloadValidator
    {
        private readonly bool fail;

        public CapturingValidator(string provider, bool fail)
        {
            Provider = provider;
            this.fail = fail;
        }

        public string Provider { get; }

        public int CallCount { get; private set; }

        public ValueTask<OperationValidationResult> ValidateAsync(OperationValidationRequest request, CancellationToken cancellationToken)
        {
            CallCount++;
            return ValueTask.FromResult(fail
                ? OperationValidationResult.Failure(new OperationError
                {
                    Code = OperationErrorCode.ValidationFailed,
                    Message = "Rejected"
                })
                : OperationValidationResult.Success);
        }
    }
}
