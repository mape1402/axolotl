using System.Text.Json;
using System.Text.Json.Nodes;
using Axolotl.Mesh;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Axolotl.Mesh.Integration.Tests;

/// <summary>
/// Verifies all normalized outcomes exposed by the default execution pipeline.
/// </summary>
[TestClass]
public sealed class ExecutorPipelineCoverageTests
{
    /// <summary>
    /// Verifies definition-first and code-first execution, metadata serialization, typed outputs, and observers.
    /// </summary>
    [TestMethod]
    public async Task ExecutorSupportsDefinitionAndCodeFirstApis()
    {
        var operation = CreateOperation();
        var adapter = new DelegateAdapter("test", (_, _) => ValueTask.FromResult(new AdapterExecutionResult
        {
            Succeeded = true,
            Status = "ok",
            Payload = new JsonObject { ["name"] = "Ada" }
        }));
        var observer = new RecordingObserver();
        var resolver = new StaticResolver(operation);
        var executor = CreateExecutor(adapter, options => options with
        {
            OperationResolver = resolver,
            RequestRegistry = new AxolotlRequestRegistry([typeof(ExecutorPipelineCoverageTests).Assembly]),
            Observers = [observer]
        });

        var definitionResult = await executor.ExecuteAsync("test.operation", new { Id = 7 }, new { Source = "tests" });
        Assert.AreEqual(OperationExecutionStatus.Succeeded, definitionResult.Status);
        Assert.AreEqual("Ada", definitionResult.Output?["name"]?.GetValue<string>());
        Assert.AreEqual(1, resolver.CallCount);
        Assert.AreEqual(1, observer.Started);
        Assert.AreEqual(1, observer.Completed);
        Assert.IsNotNull(observer.LastContext?.CorrelationId);
        Assert.AreEqual("tests", observer.LastContext?.Metadata["source"]);

        var codeFirst = await executor.ExecuteAsync<ResponseModel>(new TypedRequest { Id = 8 });
        Assert.AreEqual(OperationExecutionStatus.Succeeded, codeFirst.Status);
        Assert.AreEqual("Ada", codeFirst.Output?.Name);
        Assert.IsNotNull(codeFirst.RawOutput);

        var codeFirstWithMetadata = await executor.ExecuteAsync<ResponseModel, object>(new TypedRequest { Id = 9 }, new { Source = "metadata" });
        Assert.AreEqual(OperationExecutionStatus.Succeeded, codeFirstWithMetadata.Status);
        Assert.AreEqual("Ada", codeFirstWithMetadata.Output?.Name);

        var untyped = await executor.ExecuteAsync((IAxolotlRequest)new UntypedRequest { Id = 10 }, new { Source = "metadata" });
        Assert.AreEqual(OperationExecutionStatus.Succeeded, untyped.Status);
        Assert.AreEqual(4, resolver.CallCount);

        var withoutResolver = CreateExecutor(adapter);
        var missing = await withoutResolver.ExecuteAsync("missing.operation", new { });
        Assert.AreEqual(OperationErrorCode.OperationNotFound, missing.Error?.Code);
        Assert.ThrowsException<ArgumentException>(() => withoutResolver.ExecuteAsync(" ", new { }).AsTask().GetAwaiter().GetResult());

        var unbound = await withoutResolver.ExecuteAsync((IAxolotlRequest)new UnboundRequest());
        Assert.AreEqual(OperationErrorCode.OperationNotFound, unbound.Error?.Code);
        Assert.ThrowsException<ArgumentNullException>(() => withoutResolver.ExecuteAsync((IAxolotlRequest)null!).AsTask().GetAwaiter().GetResult());
        Assert.ThrowsException<ArgumentNullException>(() => withoutResolver.ExecuteAsync<ResponseModel>((IAxolotlRequest<ResponseModel>)null!).AsTask().GetAwaiter().GetResult());
    }

    /// <summary>
    /// Verifies constructor guards and all early pipeline failure categories.
    /// </summary>
    [TestMethod]
    public async Task ExecutorNormalizesEveryEarlyPipelineFailure()
    {
        var operation = CreateOperation() with
        {
            RequiredSecrets = [SecretReference.Parse("${secret.vault.token}")]
        };
        var adapter = new DelegateAdapter("test", (_, _) => ValueTask.FromResult(new AdapterExecutionResult { Succeeded = true }));
        var baseOptions = new OperationExecutorOptions { AdapterResolver = new OperationAdapterRegistry([adapter]) };
        Assert.ThrowsException<ArgumentNullException>(() => new DefaultOperationExecutor(null!));
        Assert.ThrowsException<ArgumentNullException>(() => new DefaultOperationExecutor(baseOptions with { RequestRegistry = null! }));
        Assert.ThrowsException<ArgumentNullException>(() => new DefaultOperationExecutor(baseOptions with { AdapterResolver = null! }));
        Assert.ThrowsException<ArgumentNullException>(() => new DefaultOperationExecutor(baseOptions with { PayloadSerializer = null! }));
        Assert.ThrowsException<ArgumentNullException>(() => new DefaultOperationExecutor(baseOptions with { SecretResolver = null! }));
        Assert.ThrowsException<ArgumentNullException>(() => new DefaultOperationExecutor(baseOptions with { Mapper = null! }));
        Assert.ThrowsException<ArgumentNullException>(() => new DefaultOperationExecutor(baseOptions with { Validator = null! }));
        Assert.ThrowsException<ArgumentNullException>(() => new DefaultOperationExecutor(baseOptions with { RedactionService = null! }));
        Assert.ThrowsException<ArgumentNullException>(() => new DefaultOperationExecutor(baseOptions with { RetryDelayStrategy = null! }));

        var missingAdapter = CreateExecutor(new DelegateAdapter("other", (_, _) => ValueTask.FromResult(new AdapterExecutionResult { Succeeded = true })));
        Assert.AreEqual(OperationErrorCode.CapabilityMissing, (await missingAdapter.ExecuteAsync(CreateRequest(operation))).Error?.Code);

        var invalidAdapter = new DelegateAdapter("test", (_, _) => ValueTask.FromResult(new AdapterExecutionResult { Succeeded = true }))
        {
            Validation = AdapterValidationResult.Failure(new OperationError
            {
                Code = OperationErrorCode.AdapterConfigurationInvalid,
                Message = "Invalid"
            })
        };
        Assert.AreEqual(OperationErrorCode.AdapterConfigurationInvalid, (await CreateExecutor(invalidAdapter).ExecuteAsync(CreateRequest(operation))).Error?.Code);

        var inputValidator = new DelegateValidator(_ => ValidationFailure());
        Assert.AreEqual(OperationErrorCode.ValidationFailed, (await CreateExecutor(adapter, options => options with { Validator = inputValidator }).ExecuteAsync(CreateRequest(operation))).Error?.Code);

        var inputMapper = new DelegateMapper(stage => stage == OperationMappingStage.Request
            ? MappingFailure()
            : OperationMappingResult.Success(null));
        Assert.AreEqual(OperationErrorCode.MappingFailed, (await CreateExecutor(adapter, options => options with { Mapper = inputMapper }).ExecuteAsync(CreateRequest(operation))).Error?.Code);

        var missingSecret = CreateExecutor(adapter, options => options with { SecretResolver = new DelegateSecretResolver(_ => null) });
        Assert.AreEqual(OperationErrorCode.SecretResolutionFailed, (await missingSecret.ExecuteAsync(CreateRequest(operation))).Error?.Code);
    }

    /// <summary>
    /// Verifies adapter result, mapping, validation, resolver-provider, cancellation, and retry outcomes.
    /// </summary>
    [TestMethod]
    public async Task ExecutorNormalizesLaterPipelineFailuresAndRetryOutcomes()
    {
        var operation = CreateOperation();
        var errorlessFailure = new DelegateAdapter("test", (_, _) => ValueTask.FromResult(new AdapterExecutionResult
        {
            Succeeded = false,
            Status = "failed"
        }));
        var failed = await CreateExecutor(errorlessFailure).ExecuteAsync(CreateRequest(operation));
        Assert.AreEqual(OperationErrorCode.AdapterExecutionFailed, failed.Error?.Code);
        Assert.AreEqual("failed", failed.AdapterStatus);

        var responseMapper = new DelegateMapper(stage => stage == OperationMappingStage.Response
            ? MappingFailure()
            : OperationMappingResult.Success(null));
        var responseMapFailure = await CreateExecutor(SuccessAdapter(), options => options with { Mapper = responseMapper }).ExecuteAsync(CreateRequest(operation));
        Assert.AreEqual(OperationErrorCode.MappingFailed, responseMapFailure.Error?.Code);

        var outputValidator = new DelegateValidator(target => target.Target == OperationValidationTarget.Output
            ? ValidationFailure()
            : OperationValidationResult.Success);
        var outputValidationFailure = await CreateExecutor(SuccessAdapter(), options => options with { Validator = outputValidator }).ExecuteAsync(CreateRequest(operation));
        Assert.AreEqual(OperationErrorCode.ValidationFailed, outputValidationFailure.Error?.Code);

        var mappedByResolver = new DelegateMapper(_ => OperationMappingResult.Success(new JsonObject { ["mapped"] = true }));
        var validatedByResolver = new DelegateValidator(_ => OperationValidationResult.Success);
        var resolverResult = await CreateExecutor(SuccessAdapter(), options => options with
        {
            MapperResolver = new OperationPayloadMapperRegistry([mappedByResolver]),
            ValidatorResolver = new OperationPayloadValidatorRegistry([validatedByResolver])
        }).ExecuteAsync(CreateRequest(operation));
        Assert.AreEqual(OperationExecutionStatus.Succeeded, resolverResult.Status);
        Assert.IsTrue(mappedByResolver.CallCount >= 2);
        Assert.IsTrue(validatedByResolver.CallCount >= 2);

        var retryOperation = operation with
        {
            ExecutionPolicy = new ExecutionPolicy
            {
                Retry = new RetryPolicy { Attempts = 1, Strategy = RetryBackoffStrategy.Fixed, InitialDelayMs = 1 }
            }
        };
        var retryAdapter = new DelegateAdapter("test", new Queue<Func<AdapterExecutionRequest, CancellationToken, ValueTask<AdapterExecutionResult>>>(
        [
            (_, _) => ValueTask.FromResult(Failure(retryable: true)),
            (_, _) => ValueTask.FromResult(new AdapterExecutionResult { Succeeded = true, Status = "recovered" })
        ]));
        var retried = await CreateExecutor(retryAdapter).ExecuteAsync(CreateRequest(retryOperation));
        Assert.AreEqual(OperationExecutionStatus.Succeeded, retried.Status);
        Assert.AreEqual(1, retried.RetryAttempts);
        Assert.IsTrue(retried.Diagnostics.Any(diagnostic => diagnostic.Name == "retry"));

        var nonRetryable = await CreateExecutor(new DelegateAdapter("test", (_, _) => ValueTask.FromResult(Failure(retryable: false))))
            .ExecuteAsync(CreateRequest(retryOperation));
        Assert.AreEqual(OperationErrorCode.AdapterExecutionFailed, nonRetryable.Error?.Code);
        Assert.AreEqual(0, nonRetryable.RetryAttempts);

        var exhausted = await CreateExecutor(new DelegateAdapter("test", (_, _) => ValueTask.FromResult(Failure(retryable: true))))
            .ExecuteAsync(CreateRequest(retryOperation));
        Assert.AreEqual(OperationErrorCode.RetryExhausted, exhausted.Error?.Code);

        var timeoutOperation = operation with { ExecutionPolicy = new ExecutionPolicy { TimeoutMs = 1 } };
        var timeout = await CreateExecutor(new DelegateAdapter("test", async (_, cancellationToken) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
            return new AdapterExecutionResult { Succeeded = true };
        })).ExecuteAsync(CreateRequest(timeoutOperation));
        Assert.AreEqual(OperationErrorCode.Timeout, timeout.Error?.Code);

        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var cancelled = await CreateExecutor(new DelegateAdapter("test", async (_, cancellationToken) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
            return new AdapterExecutionResult { Succeeded = true };
        })).ExecuteAsync(CreateRequest(operation) with { CancellationToken = cancellation.Token });
        Assert.AreEqual(OperationExecutionStatus.Cancelled, cancelled.Status);
    }

    /// <summary>
    /// Verifies typed output conversion errors preserve raw output and return stable mapping failures.
    /// </summary>
    [TestMethod]
    public async Task ExecutorNormalizesTypedOutputConversionFailures()
    {
        var operation = CreateOperation();
        var resolver = new StaticResolver(operation);
        var jsonFailure = await CreateExecutor(SuccessAdapter(new JsonObject { ["name"] = 7 }), options => options with
        {
            OperationResolver = resolver,
            RequestRegistry = new AxolotlRequestRegistry([typeof(ExecutorPipelineCoverageTests).Assembly])
        })
            .ExecuteAsync<ResponseModel>(new TypedRequest { Id = 1 });
        Assert.AreEqual(OperationExecutionStatus.MappingFailed, jsonFailure.Status);
        Assert.AreEqual(OperationErrorCode.MappingFailed, jsonFailure.Error?.Code);
        Assert.IsNotNull(jsonFailure.RawOutput);

        var unsupportedSerializer = new ThrowingOutputSerializer();
        var unsupported = await CreateExecutor(SuccessAdapter(), options => options with
        {
            OperationResolver = resolver,
            PayloadSerializer = unsupportedSerializer,
            RequestRegistry = new AxolotlRequestRegistry([typeof(ExecutorPipelineCoverageTests).Assembly])
        }).ExecuteAsync<ResponseModel>(new TypedRequest { Id = 1 });
        Assert.AreEqual(OperationExecutionStatus.MappingFailed, unsupported.Status);
        Assert.AreEqual(nameof(NotSupportedException), unsupported.Error?.Metadata["exception.type"]);
    }

    /// <summary>
    /// Verifies versioned request misses, target-neutral validations, and retryable timeout recovery.
    /// </summary>
    [TestMethod]
    public async Task ExecutorHandlesVersionedBindingsAndRetryableTimeouts()
    {
        var operation = CreateOperation() with
        {
            Validations =
            [
                new OperationValidationReference { Id = "all" },
                new OperationValidationReference { Id = "input", Target = "Input" },
                new OperationValidationReference { Id = "output", Target = "Output" }
            ]
        };
        var observedTargets = new List<(OperationValidationTarget Target, int Count)>();
        var validator = new DelegateValidator(request =>
        {
            observedTargets.Add((request.Target, request.Validations.Length));
            return OperationValidationResult.Success;
        });
        var timeoutThenSuccess = new DelegateAdapter("test", new Queue<Func<AdapterExecutionRequest, CancellationToken, ValueTask<AdapterExecutionResult>>>(
        [
            (_, _) => throw new OperationCanceledException(),
            (_, _) => ValueTask.FromResult(new AdapterExecutionResult { Succeeded = true, Status = "recovered" })
        ]));
        var retryOperation = operation with
        {
            ExecutionPolicy = new ExecutionPolicy
            {
                Retry = new RetryPolicy { Attempts = 1, Strategy = RetryBackoffStrategy.None }
            }
        };

        var result = await CreateExecutor(timeoutThenSuccess, options => options with { Validator = validator })
            .ExecuteAsync(CreateRequest(retryOperation));
        Assert.AreEqual(OperationExecutionStatus.Succeeded, result.Status);
        Assert.AreEqual(1, result.RetryAttempts);
        CollectionAssert.AreEqual(
            new[]
            {
                (OperationValidationTarget.Input, 2),
                (OperationValidationTarget.Output, 2)
            },
            observedTargets);

        var versionedMiss = await CreateExecutor(SuccessAdapter(), options => options with
        {
            RequestRegistry = new AxolotlRequestRegistry([typeof(ExecutorPipelineCoverageTests).Assembly])
        }).ExecuteAsync((IAxolotlRequest)new VersionedRequest());
        Assert.AreEqual(OperationErrorCode.OperationNotFound, versionedMiss.Error?.Code);
        Assert.AreEqual("2.0.0", versionedMiss.Error?.Metadata["operation.version"]);

        var typedMiss = await CreateExecutor(SuccessAdapter(), options => options with
        {
            RequestRegistry = new AxolotlRequestRegistry([typeof(ExecutorPipelineCoverageTests).Assembly])
        }).ExecuteAsync<ResponseModel>(new TypedRequest { Id = 10 });
        Assert.AreEqual(OperationExecutionStatus.Failed, typedMiss.Status);
        Assert.IsNull(typedMiss.Output);

        var requiredSecretOperation = operation with
        {
            RequiredSecrets = [SecretReference.Parse("${secret.vault.token}")]
        };
        var secretResult = await CreateExecutor(SuccessAdapter(), options => options with
        {
            SecretResolver = new DelegateSecretResolver(_ => "resolved")
        }).ExecuteAsync(CreateRequest(requiredSecretOperation));
        Assert.AreEqual(OperationExecutionStatus.Succeeded, secretResult.Status);

        var exhaustedTimeout = await CreateExecutor(new DelegateAdapter("test", (_, _) => throw new OperationCanceledException()))
            .ExecuteAsync(CreateRequest(retryOperation));
        Assert.AreEqual(OperationErrorCode.RetryExhausted, exhaustedTimeout.Error?.Code);
    }

    private static DefaultOperationExecutor CreateExecutor(
        IAxolotlOperationAdapter adapter,
        Func<OperationExecutorOptions, OperationExecutorOptions>? configure = null)
    {
        var options = new OperationExecutorOptions
        {
            AdapterResolver = new OperationAdapterRegistry([adapter])
        };
        return new DefaultOperationExecutor(configure?.Invoke(options) ?? options);
    }

    private static CompiledOperation CreateOperation()
    {
        return new CompiledOperation
        {
            OperationKey = "test.operation",
            Version = "1.0.0",
            Kind = "test",
            AdapterConfiguration = new AdapterConfiguration { Kind = "test", Settings = new JsonObject() },
            ExecutionPolicy = new ExecutionPolicy(),
            RedactionPolicy = new RedactionPolicy(),
            Checksum = "test"
        };
    }

    private static OperationExecutionRequest CreateRequest(CompiledOperation operation)
    {
        return new OperationExecutionRequest
        {
            Operation = operation,
            Context = new OperationExecutionContext(),
            Input = new JsonObject { ["value"] = "input" }
        };
    }

    private static DelegateAdapter SuccessAdapter(JsonNode? payload = null)
    {
        return new DelegateAdapter("test", (_, _) => ValueTask.FromResult(new AdapterExecutionResult
        {
            Succeeded = true,
            Status = "ok",
            Payload = payload ?? new JsonObject { ["name"] = "Ada" }
        }));
    }

    private static AdapterExecutionResult Failure(bool retryable)
    {
        return new AdapterExecutionResult
        {
            Succeeded = false,
            Error = new OperationError
            {
                Code = OperationErrorCode.AdapterExecutionFailed,
                Message = "Failed",
                Retryable = retryable
            }
        };
    }

    private static OperationMappingResult MappingFailure()
    {
        return OperationMappingResult.Failure(new OperationError
        {
            Code = OperationErrorCode.MappingFailed,
            Message = "Mapping failed."
        });
    }

    private static OperationValidationResult ValidationFailure()
    {
        return OperationValidationResult.Failure(new OperationError
        {
            Code = OperationErrorCode.ValidationFailed,
            Message = "Validation failed."
        });
    }

    private sealed class DelegateAdapter : IAxolotlOperationAdapter
    {
        private readonly Func<AdapterExecutionRequest, CancellationToken, ValueTask<AdapterExecutionResult>> execute;

        public DelegateAdapter(
            string kind,
            Func<AdapterExecutionRequest, CancellationToken, ValueTask<AdapterExecutionResult>> execute)
        {
            Kind = kind;
            this.execute = execute;
        }

        public DelegateAdapter(
            string kind,
            Queue<Func<AdapterExecutionRequest, CancellationToken, ValueTask<AdapterExecutionResult>>> scripted)
        {
            Kind = kind;
            execute = (request, cancellationToken) => scripted.Dequeue()(request, cancellationToken);
        }

        public string Kind { get; }

        public AdapterValidationResult Validation { get; init; } = AdapterValidationResult.Success;

        public ValueTask<AdapterValidationResult> ValidateAsync(CompiledOperation operation, CancellationToken cancellationToken)
        {
            return ValueTask.FromResult(Validation);
        }

        public ValueTask<AdapterExecutionResult> ExecuteAsync(AdapterExecutionRequest request, CancellationToken cancellationToken)
        {
            return execute(request, cancellationToken);
        }
    }

    private sealed class StaticResolver : IOperationResolver
    {
        private readonly CompiledOperation operation;

        public StaticResolver(CompiledOperation operation)
        {
            this.operation = operation;
        }

        public int CallCount { get; private set; }

        public ValueTask<CompiledOperation?> ResolveAsync(string operationKey, string? version = null, CancellationToken cancellationToken = default)
        {
            CallCount++;
            return ValueTask.FromResult<CompiledOperation?>(operation);
        }

        public void Invalidate(string operationKey, string? version = null)
        {
        }

        public void InvalidateAll()
        {
        }
    }

    private sealed class RecordingObserver : IOperationExecutionObserver
    {
        public int Started { get; private set; }

        public int Completed { get; private set; }

        public OperationExecutionContext? LastContext { get; private set; }

        public ValueTask OnStartedAsync(OperationExecutionStarted execution, CancellationToken cancellationToken)
        {
            Started++;
            LastContext = execution.Context;
            return ValueTask.CompletedTask;
        }

        public ValueTask OnCompletedAsync(OperationExecutionCompleted execution, CancellationToken cancellationToken)
        {
            Completed++;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class DelegateMapper : IOperationPayloadMapper
    {
        private readonly Func<OperationMappingStage, OperationMappingResult> map;

        public DelegateMapper(Func<OperationMappingStage, OperationMappingResult> map)
        {
            this.map = map;
        }

        public string Provider => "default";

        public int CallCount { get; private set; }

        public ValueTask<OperationMappingResult> MapAsync(OperationMappingRequest request, CancellationToken cancellationToken)
        {
            CallCount++;
            return ValueTask.FromResult(map(request.Stage));
        }
    }

    private sealed class DelegateValidator : IOperationPayloadValidator
    {
        private readonly Func<OperationValidationRequest, OperationValidationResult> validate;

        public DelegateValidator(Func<OperationValidationRequest, OperationValidationResult> validate)
        {
            this.validate = validate;
        }

        public string Provider => "default";

        public int CallCount { get; private set; }

        public ValueTask<OperationValidationResult> ValidateAsync(OperationValidationRequest request, CancellationToken cancellationToken)
        {
            CallCount++;
            return ValueTask.FromResult(validate(request));
        }
    }

    private sealed class DelegateSecretResolver : ISecretResolver
    {
        private readonly Func<SecretReference, string?> resolve;

        public DelegateSecretResolver(Func<SecretReference, string?> resolve)
        {
            this.resolve = resolve;
        }

        public ValueTask<string?> ResolveAsync(SecretReference reference, OperationExecutionContext context, CancellationToken cancellationToken)
        {
            return ValueTask.FromResult(resolve(reference));
        }
    }

    private sealed class ThrowingOutputSerializer : IOperationPayloadSerializer
    {
        private readonly DefaultOperationPayloadSerializer serializer = new();

        public JsonNode? SerializeInput<TInput>(TInput input) => serializer.SerializeInput(input);

        public Dictionary<string, string> SerializeMetadata<TMetadata>(TMetadata metadata) => serializer.SerializeMetadata(metadata);

        public TOutput? DeserializeOutput<TOutput>(JsonNode? output)
        {
            throw new NotSupportedException("Not supported.");
        }
    }

    [AxolotlOperation("test.operation")]
    private sealed class TypedRequest : IAxolotlRequest<ResponseModel>
    {
        public int Id { get; init; }
    }

    [AxolotlOperation("test.operation")]
    private sealed class UntypedRequest : IAxolotlRequest
    {
        public int Id { get; init; }
    }

    private sealed class UnboundRequest : IAxolotlRequest
    {
    }

    [AxolotlOperation("test.operation", Version = "2.0.0")]
    private sealed class VersionedRequest : IAxolotlRequest
    {
    }

    private sealed class ResponseModel
    {
        public required string Name { get; init; }
    }
}
