using System.Diagnostics;
using System.Text.Json;

namespace Axolotl.Mesh;

/// <summary>
/// Default in-process implementation of <see cref="IAxolotlExecutor"/>.
/// </summary>
public sealed class DefaultOperationExecutor : IAxolotlExecutor
{
    private readonly OperationExecutorOptions options;

    /// <summary>
    /// Initializes a new instance of the <see cref="DefaultOperationExecutor"/> class.
    /// </summary>
    /// <param name="options">The executor options.</param>
    public DefaultOperationExecutor(OperationExecutorOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(options.RequestRegistry);
        ArgumentNullException.ThrowIfNull(options.AdapterResolver);
        ArgumentNullException.ThrowIfNull(options.PayloadSerializer);
        ArgumentNullException.ThrowIfNull(options.SecretResolver);
        ArgumentNullException.ThrowIfNull(options.Mapper);
        ArgumentNullException.ThrowIfNull(options.Validator);
        ArgumentNullException.ThrowIfNull(options.RedactionService);
        ArgumentNullException.ThrowIfNull(options.RetryDelayStrategy);

        this.options = options;
    }

    /// <inheritdoc />
    public ValueTask<OperationExecutionResult> ExecuteAsync(
        IAxolotlRequest request,
        CancellationToken cancellationToken = default)
    {
        return ExecuteCodeFirstAsync(request, metadata: null, cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask<OperationExecutionResult> ExecuteAsync<TMetadata>(
        IAxolotlRequest request,
        TMetadata metadata,
        CancellationToken cancellationToken = default)
    {
        return ExecuteCodeFirstAsync(request, metadata, cancellationToken);
    }

    /// <inheritdoc />
    public async ValueTask<OperationExecutionResult<TResponse>> ExecuteAsync<TResponse>(
        IAxolotlRequest<TResponse> request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var result = await ExecuteCodeFirstAsync(request, metadata: null, cancellationToken).ConfigureAwait(false);
        return ToTypedResult<TResponse>(result);
    }

    /// <inheritdoc />
    public async ValueTask<OperationExecutionResult<TResponse>> ExecuteAsync<TResponse, TMetadata>(
        IAxolotlRequest<TResponse> request,
        TMetadata metadata,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var result = await ExecuteCodeFirstAsync(request, metadata, cancellationToken).ConfigureAwait(false);
        return ToTypedResult<TResponse>(result);
    }

    /// <inheritdoc />
    public ValueTask<OperationExecutionResult> ExecuteAsync(
        string operationName,
        object? payload,
        CancellationToken cancellationToken = default)
    {
        return ExecuteDefinitionAsync(operationName, version: null, payload, metadata: null, cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask<OperationExecutionResult> ExecuteAsync(
        string operationName,
        object? payload,
        object? metadata,
        CancellationToken cancellationToken = default)
    {
        return ExecuteDefinitionAsync(operationName, version: null, payload, metadata, cancellationToken);
    }

    private ValueTask<OperationExecutionResult> ExecuteCodeFirstAsync(
        object request,
        object? metadata,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var requestType = request.GetType();
        if (!options.RequestRegistry.TryGet(requestType, out var descriptor))
        {
            return ValueTask.FromResult(RequestBindingNotFound(requestType));
        }

        return ExecuteDefinitionAsync(
            descriptor.OperationName,
            descriptor.Version,
            request,
            metadata,
            cancellationToken);
    }

    private async ValueTask<OperationExecutionResult> ExecuteDefinitionAsync(
        string operationName,
        string? version,
        object? payload,
        object? metadata,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationName);

        var operation = options.OperationResolver is null
            ? await options.OperationProvider.GetAsync(operationName, version, cancellationToken).ConfigureAwait(false)
            : await options.OperationResolver.ResolveAsync(operationName, version, cancellationToken).ConfigureAwait(false);

        if (operation is null)
        {
            return OperationNotFound(operationName, version);
        }

        return await ExecuteAsync(new OperationExecutionRequest
        {
            Operation = operation,
            Context = CreateContext(metadata),
            Input = options.PayloadSerializer.SerializeInput(payload),
            InputModel = payload,
            CancellationToken = cancellationToken
        }).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask<OperationExecutionResult> ExecuteAsync(OperationExecutionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Operation);
        ArgumentNullException.ThrowIfNull(request.Context);

        await NotifyStartedAsync(request).ConfigureAwait(false);
        var result = await ExecuteCoreAsync(request).ConfigureAwait(false);
        await NotifyCompletedAsync(request, result).ConfigureAwait(false);
        return result;
    }

    private async ValueTask<OperationExecutionResult> ExecuteCoreAsync(OperationExecutionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Operation);
        ArgumentNullException.ThrowIfNull(request.Context);

        var stopwatch = Stopwatch.StartNew();
        var resolvedSecrets = new Dictionary<string, string>(StringComparer.Ordinal);
        var diagnostics = new List<OperationDiagnostic>();

        try
        {
            var adapter = options.AdapterResolver.Resolve(request.Operation.Kind);
            if (adapter is null)
            {
                return Failure(
                    OperationExecutionStatus.Failed,
                    CapabilityMissing($"No adapter is registered for kind '{request.Operation.Kind}'."),
                    stopwatch.Elapsed,
                    0,
                    diagnostics,
                    request.Operation,
                    resolvedSecrets);
            }

            var adapterValidation = await adapter.ValidateAsync(request.Operation, request.CancellationToken)
                .ConfigureAwait(false);
            if (!adapterValidation.Succeeded)
            {
                return Failure(
                    OperationExecutionStatus.Failed,
                    adapterValidation.Errors.FirstOrDefault() ?? AdapterConfigurationInvalid("Adapter validation failed."),
                    stopwatch.Elapsed,
                    0,
                    diagnostics,
                    request.Operation,
                    resolvedSecrets);
            }

            var inputValidation = await ValidateAsync(
                    new OperationValidationRequest
                    {
                        Operation = request.Operation,
                        Context = request.Context,
                        Target = OperationValidationTarget.Input,
                        Validations = SelectValidations(request.Operation, OperationValidationTarget.Input),
                        Payload = request.Input,
                        SourceModel = request.InputModel ?? request.Input
                    },
                    request.CancellationToken)
                .ConfigureAwait(false);

            if (!inputValidation.Succeeded)
            {
                return Failure(
                    OperationExecutionStatus.ValidationFailed,
                    inputValidation.Errors.FirstOrDefault() ?? ValidationFailed("Input validation failed."),
                    stopwatch.Elapsed,
                    0,
                    diagnostics,
                    request.Operation,
                    resolvedSecrets);
            }

            var requestMapping = await MapAsync(
                    new OperationMappingRequest
                    {
                        Operation = request.Operation,
                        Context = request.Context,
                        Stage = OperationMappingStage.Request,
                        Mapping = request.Operation.RequestMapping,
                        Payload = request.Input,
                        SourceModel = request.InputModel ?? request.Input
                    },
                    request.CancellationToken)
                .ConfigureAwait(false);

            if (!requestMapping.Succeeded)
            {
                return Failure(
                    OperationExecutionStatus.MappingFailed,
                    requestMapping.Error ?? MappingFailed("Request mapping failed."),
                    stopwatch.Elapsed,
                    0,
                    diagnostics,
                    request.Operation,
                    resolvedSecrets);
            }

            var secretError = await ResolveSecretsAsync(request, resolvedSecrets).ConfigureAwait(false);
            if (secretError is not null)
            {
                return Failure(
                    OperationExecutionStatus.Failed,
                    secretError,
                    stopwatch.Elapsed,
                    0,
                    diagnostics,
                    request.Operation,
                    resolvedSecrets);
            }

            var adapterRequest = new AdapterExecutionRequest
            {
                Operation = request.Operation,
                Context = request.Context,
                Payload = requestMapping.Payload,
                ResolvedSecrets = resolvedSecrets
            };

            var execution = await ExecuteAdapterWithPolicyAsync(
                    adapter,
                    adapterRequest,
                    request.CancellationToken,
                    diagnostics)
                .ConfigureAwait(false);

            diagnostics.AddRange(execution.Result.Diagnostics);

            if (!execution.Result.Succeeded)
            {
                return Failure(
                    OperationExecutionStatus.AdapterFailed,
                    execution.Error ?? execution.Result.Error ?? AdapterExecutionFailed("Adapter execution failed."),
                    stopwatch.Elapsed,
                    execution.RetryAttempts,
                    diagnostics,
                    request.Operation,
                    resolvedSecrets,
                    execution.Result.Status);
            }

            var responseMapping = await MapAsync(
                    new OperationMappingRequest
                    {
                        Operation = request.Operation,
                        Context = request.Context,
                        Stage = OperationMappingStage.Response,
                        Mapping = request.Operation.ResponseMapping,
                        Payload = execution.Result.Payload,
                        SourceModel = execution.Result.Payload
                    },
                    request.CancellationToken)
                .ConfigureAwait(false);

            if (!responseMapping.Succeeded)
            {
                return Failure(
                    OperationExecutionStatus.MappingFailed,
                    responseMapping.Error ?? MappingFailed("Response mapping failed."),
                    stopwatch.Elapsed,
                    execution.RetryAttempts,
                    diagnostics,
                    request.Operation,
                    resolvedSecrets,
                    execution.Result.Status);
            }

            var outputValidation = await ValidateAsync(
                    new OperationValidationRequest
                    {
                        Operation = request.Operation,
                        Context = request.Context,
                        Target = OperationValidationTarget.Output,
                        Validations = SelectValidations(request.Operation, OperationValidationTarget.Output),
                        Payload = responseMapping.Payload,
                        SourceModel = responseMapping.Payload
                    },
                    request.CancellationToken)
                .ConfigureAwait(false);

            if (!outputValidation.Succeeded)
            {
                return Failure(
                    OperationExecutionStatus.ValidationFailed,
                    outputValidation.Errors.FirstOrDefault() ?? OutputValidationFailed("Output validation failed."),
                    stopwatch.Elapsed,
                    execution.RetryAttempts,
                    diagnostics,
                    request.Operation,
                    resolvedSecrets,
                    execution.Result.Status);
            }

            stopwatch.Stop();

            return new OperationExecutionResult
            {
                Status = OperationExecutionStatus.Succeeded,
                Output = options.RedactionService.RedactPayload(
                    responseMapping.Payload,
                    request.Operation.RedactionPolicy,
                    resolvedSecrets),
                AdapterStatus = execution.Result.Status,
                Duration = stopwatch.Elapsed,
                RetryAttempts = execution.RetryAttempts,
                Diagnostics = options.RedactionService.RedactDiagnostics(
                    diagnostics,
                    request.Operation.RedactionPolicy,
                    resolvedSecrets)
            };
        }
        catch (OperationCanceledException) when (request.CancellationToken.IsCancellationRequested)
        {
            stopwatch.Stop();

            return Failure(
                OperationExecutionStatus.Cancelled,
                AdapterExecutionFailed("Execution was cancelled."),
                stopwatch.Elapsed,
                0,
                diagnostics,
                request.Operation,
                resolvedSecrets);
        }
    }

    private ValueTask<OperationMappingResult> MapAsync(
        OperationMappingRequest request,
        CancellationToken cancellationToken)
    {
        return options.MapperResolver is null
            ? options.Mapper.MapAsync(request, cancellationToken)
            : options.MapperResolver.MapAsync(request, cancellationToken);
    }

    private async ValueTask NotifyStartedAsync(OperationExecutionRequest request)
    {
        foreach (var observer in options.Observers)
        {
            await observer.OnStartedAsync(new OperationExecutionStarted
            {
                Operation = request.Operation,
                Context = request.Context
            }, request.CancellationToken).ConfigureAwait(false);
        }
    }

    private async ValueTask NotifyCompletedAsync(
        OperationExecutionRequest request,
        OperationExecutionResult result)
    {
        foreach (var observer in options.Observers)
        {
            await observer.OnCompletedAsync(new OperationExecutionCompleted
            {
                Operation = request.Operation,
                Context = request.Context,
                Result = result
            }, CancellationToken.None).ConfigureAwait(false);
        }
    }

    private ValueTask<OperationValidationResult> ValidateAsync(
        OperationValidationRequest request,
        CancellationToken cancellationToken)
    {
        return options.ValidatorResolver is null
            ? options.Validator.ValidateAsync(request, cancellationToken)
            : options.ValidatorResolver.ValidateAsync(request, cancellationToken);
    }

    private async ValueTask<OperationError?> ResolveSecretsAsync(
        OperationExecutionRequest request,
        Dictionary<string, string> resolvedSecrets)
    {
        foreach (var reference in request.Operation.RequiredSecrets)
        {
            var value = await options.SecretResolver.ResolveAsync(reference, request.Context, request.CancellationToken)
                .ConfigureAwait(false);

            if (value is null)
            {
                return new OperationError
                {
                    Code = OperationErrorCode.SecretResolutionFailed,
                    Message = $"Secret reference '{reference.Expression}' could not be resolved.",
                    Metadata = new Dictionary<string, string>
                    {
                        ["secret.expression"] = reference.Expression
                    }
                };
            }

            resolvedSecrets[reference.Expression] = value;
        }

        return null;
    }

    private async ValueTask<AdapterExecutionOutcome> ExecuteAdapterWithPolicyAsync(
        IAxolotlOperationAdapter adapter,
        AdapterExecutionRequest adapterRequest,
        CancellationToken cancellationToken,
        List<OperationDiagnostic> diagnostics)
    {
        var retryPolicy = adapterRequest.Operation.ExecutionPolicy.Retry;
        var maxRetries = Math.Max(0, retryPolicy.Attempts);
        AdapterExecutionResult? lastResult = null;
        var retryAttempts = 0;

        for (var attempt = 0; attempt <= maxRetries; attempt++)
        {
            try
            {
                var result = await ExecuteAdapterAttemptAsync(adapter, adapterRequest, cancellationToken)
                    .ConfigureAwait(false);

                lastResult = result;
                if (result.Succeeded)
                {
                    return new AdapterExecutionOutcome(result, retryAttempts, null);
                }

                if (result.Error?.Retryable == true && attempt == maxRetries)
                {
                    return new AdapterExecutionOutcome(
                        result,
                        retryAttempts,
                        maxRetries > 0 ? RetryExhausted("Retry attempts were exhausted.") : result.Error);
                }

                if (result.Error?.Retryable != true)
                {
                    return new AdapterExecutionOutcome(result, retryAttempts, result.Error);
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                var timeoutError = new OperationError
                {
                    Code = OperationErrorCode.Timeout,
                    Message = "Operation execution timed out.",
                    Retryable = true
                };

                lastResult = new AdapterExecutionResult
                {
                    Succeeded = false,
                    Error = timeoutError
                };

                if (attempt == maxRetries)
                {
                    return new AdapterExecutionOutcome(
                        lastResult,
                        retryAttempts,
                        maxRetries > 0 ? RetryExhausted("Retry attempts were exhausted.") : timeoutError);
                }
            }

            retryAttempts++;
            diagnostics.Add(new OperationDiagnostic
            {
                Name = "retry",
                Message = "Retrying adapter execution.",
                Metadata = new Dictionary<string, string>
                {
                    ["retry.attempt"] = retryAttempts.ToString(System.Globalization.CultureInfo.InvariantCulture)
                }
            });

            var delay = options.RetryDelayStrategy.GetDelay(retryPolicy, retryAttempts);
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
            }
        }

        return new AdapterExecutionOutcome(
            lastResult ?? new AdapterExecutionResult
            {
                Succeeded = false,
                Error = AdapterExecutionFailed("Adapter execution failed.")
            },
            retryAttempts,
            RetryExhausted("Retry attempts were exhausted."));
    }

    private static async ValueTask<AdapterExecutionResult> ExecuteAdapterAttemptAsync(
        IAxolotlOperationAdapter adapter,
        AdapterExecutionRequest adapterRequest,
        CancellationToken cancellationToken)
    {
        using var timeoutSource = CreateTimeoutSource(adapterRequest.Operation.ExecutionPolicy, cancellationToken);
        var token = timeoutSource?.Token ?? cancellationToken;

        return await adapter.ExecuteAsync(adapterRequest, token).ConfigureAwait(false);
    }

    private static CancellationTokenSource? CreateTimeoutSource(
        ExecutionPolicy policy,
        CancellationToken cancellationToken)
    {
        if (policy.TimeoutMs is not { } timeoutMs || timeoutMs <= 0)
        {
            return null;
        }

        var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(TimeSpan.FromMilliseconds(timeoutMs));
        return timeoutSource;
    }

    private static OperationValidationReference[] SelectValidations(
        CompiledOperation operation,
        OperationValidationTarget target)
    {
        var targetName = target.ToString();

        return operation.Validations
            .Where(validation =>
                validation.Target is null ||
                validation.Target.Equals(targetName, StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }

    private OperationExecutionContext CreateContext(object? metadata)
    {
        return new OperationExecutionContext
        {
            CorrelationId = Guid.NewGuid().ToString("N"),
            Metadata = options.PayloadSerializer.SerializeMetadata(metadata)
        };
    }

    private OperationExecutionResult<TOutput> ToTypedResult<TOutput>(OperationExecutionResult result)
    {
        if (result.Status != OperationExecutionStatus.Succeeded)
        {
            return CreateTypedResult<TOutput>(result, default);
        }

        try
        {
            return CreateTypedResult(
                result,
                options.PayloadSerializer.DeserializeOutput<TOutput>(result.Output));
        }
        catch (JsonException exception)
        {
            return CreateTypedResult<TOutput>(result, default, OutputConversionFailed(exception));
        }
        catch (NotSupportedException exception)
        {
            return CreateTypedResult<TOutput>(result, default, OutputConversionFailed(exception));
        }
    }

    private static OperationExecutionResult<TOutput> CreateTypedResult<TOutput>(
        OperationExecutionResult result,
        TOutput? output,
        OperationError? error = null)
    {
        return new OperationExecutionResult<TOutput>
        {
            Status = error is null ? result.Status : OperationExecutionStatus.MappingFailed,
            Output = error is null ? output : default,
            RawOutput = result.Output?.DeepClone(),
            AdapterStatus = result.AdapterStatus,
            Duration = result.Duration,
            RetryAttempts = result.RetryAttempts,
            Error = error ?? result.Error,
            Diagnostics = result.Diagnostics
        };
    }

    private static OperationExecutionResult OperationNotFound(string operationKey, string? version)
    {
        var metadata = new Dictionary<string, string>
        {
            ["operation.key"] = operationKey
        };

        if (!string.IsNullOrWhiteSpace(version))
        {
            metadata["operation.version"] = version;
        }

        return new OperationExecutionResult
        {
            Status = OperationExecutionStatus.Failed,
            Error = new OperationError
            {
                Code = OperationErrorCode.OperationNotFound,
                Message = string.IsNullOrWhiteSpace(version)
                    ? $"Operation '{operationKey}' was not found."
                    : $"Operation '{operationKey}' version '{version}' was not found.",
                Metadata = metadata
            }
        };
    }

    private static OperationExecutionResult RequestBindingNotFound(Type requestType)
    {
        return new OperationExecutionResult
        {
            Status = OperationExecutionStatus.Failed,
            Error = new OperationError
            {
                Code = OperationErrorCode.OperationNotFound,
                Message = $"Request type '{requestType.FullName}' is not bound to an Axolotl operation.",
                Metadata = new Dictionary<string, string>
                {
                    ["request.type"] = requestType.FullName ?? requestType.Name
                }
            }
        };
    }

    private OperationExecutionResult Failure(
        OperationExecutionStatus status,
        OperationError error,
        TimeSpan duration,
        int retryAttempts,
        IEnumerable<OperationDiagnostic> diagnostics,
        CompiledOperation operation,
        IReadOnlyDictionary<string, string> resolvedSecrets,
        string? adapterStatus = null)
    {
        var redactedError = options.RedactionService.RedactError(error, operation.RedactionPolicy, resolvedSecrets);

        return new OperationExecutionResult
        {
            Status = status,
            AdapterStatus = adapterStatus,
            Duration = duration,
            RetryAttempts = retryAttempts,
            Error = redactedError,
            Diagnostics = options.RedactionService.RedactDiagnostics(
                diagnostics.Concat(redactedError.Diagnostics),
                operation.RedactionPolicy,
                resolvedSecrets)
        };
    }

    private static OperationError CapabilityMissing(string message)
    {
        return new OperationError
        {
            Code = OperationErrorCode.CapabilityMissing,
            Message = message
        };
    }

    private static OperationError AdapterConfigurationInvalid(string message)
    {
        return new OperationError
        {
            Code = OperationErrorCode.AdapterConfigurationInvalid,
            Message = message
        };
    }

    private static OperationError ValidationFailed(string message)
    {
        return new OperationError
        {
            Code = OperationErrorCode.ValidationFailed,
            Message = message
        };
    }

    private static OperationError OutputValidationFailed(string message)
    {
        return new OperationError
        {
            Code = OperationErrorCode.OutputValidationFailed,
            Message = message
        };
    }

    private static OperationError MappingFailed(string message)
    {
        return new OperationError
        {
            Code = OperationErrorCode.MappingFailed,
            Message = message
        };
    }

    private static OperationError AdapterExecutionFailed(string message)
    {
        return new OperationError
        {
            Code = OperationErrorCode.AdapterExecutionFailed,
            Message = message
        };
    }

    private static OperationError RetryExhausted(string message)
    {
        return new OperationError
        {
            Code = OperationErrorCode.RetryExhausted,
            Message = message,
            Retryable = false
        };
    }

    private static OperationError OutputConversionFailed(Exception exception)
    {
        return new OperationError
        {
            Code = OperationErrorCode.MappingFailed,
            Message = "Operation output could not be converted to the requested output model.",
            Metadata = new Dictionary<string, string>
            {
                ["exception.type"] = exception.GetType().Name
            }
        };
    }

    private sealed record AdapterExecutionOutcome(
        AdapterExecutionResult Result,
        int RetryAttempts,
        OperationError? Error);
}
