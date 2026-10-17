using System.Net;
using System.Text.Json.Nodes;
using Axolotl.Mesh;
using Axolotl.Mesh.DependencyInjection;
using Axolotl.Mesh.Http;
using Axolotl.Mesh.Yaml;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Axolotl.Tests;

/// <summary>
/// Verifies the post-Iteration 0 execution roadmap behavior.
/// </summary>
[TestClass]
public sealed class ExecutionRoadmapTests
{
    /// <summary>
    /// Verifies that core services can be resolved without configuration or adapter modules.
    /// </summary>
    [TestMethod]
    public void DependencyInjectionRegistersOnlyCoreInterfaces()
    {
        IServiceCollection services = new ServiceCollection();
        services.AddAxolotl();

        using var serviceProvider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });

        Assert.IsNotNull(serviceProvider.GetRequiredService<IOperationCompiler>());
        Assert.IsNotNull(serviceProvider.GetRequiredService<IAxolotlExecutor>());
        Assert.IsNotNull(serviceProvider.GetRequiredService<IOperationAdapterResolver>());
        Assert.IsNotNull(serviceProvider.GetRequiredService<ISecretResolver>());
        Assert.IsNotNull(serviceProvider.GetRequiredService<IOperationTemplateRenderer>());
        Assert.IsNull(serviceProvider.GetService<IOperationYamlLoader>());
    }

    /// <summary>
    /// Verifies that the default executor invokes a registered adapter in-process.
    /// </summary>
    [TestMethod]
    public async Task DefaultExecutorExecutesThroughRegisteredAdapter()
    {
        var operation = Compile(CreateOperationVersion("fake"));
        var adapter = new ScriptedAdapter
        {
            Kind = "fake",
            Results =
            [
                new AdapterExecutionResult
                {
                    Succeeded = true,
                    Status = "ok",
                    Payload = new JsonObject
                    {
                        ["customerId"] = "c-100"
                    }
                }
            ]
        };
        var executor = CreateExecutor(adapter);

        var result = await executor.ExecuteAsync(new OperationExecutionRequest
        {
            Operation = operation,
            Input = new JsonObject
            {
                ["name"] = "Ada"
            }
        });

        Assert.AreEqual(OperationExecutionStatus.Succeeded, result.Status);
        Assert.AreEqual("ok", result.AdapterStatus);
        Assert.AreEqual("c-100", result.Output?["customerId"]?.GetValue<string>());
        Assert.AreEqual(1, adapter.ExecuteCount);
    }

    /// <summary>
    /// Verifies that missing adapters produce a normalized capability failure.
    /// </summary>
    [TestMethod]
    public async Task DefaultExecutorReportsMissingAdapter()
    {
        var operation = Compile(CreateOperationVersion("missing"));
        var executor = new DefaultOperationExecutor(new OperationExecutorOptions
        {
            AdapterResolver = new OperationAdapterRegistry([])
        });

        var result = await executor.ExecuteAsync(new OperationExecutionRequest
        {
            Operation = operation
        });

        Assert.AreEqual(OperationExecutionStatus.Failed, result.Status);
        Assert.AreEqual(OperationErrorCode.CapabilityMissing, result.Error?.Code);
    }

    /// <summary>
    /// Verifies that adapter validation failures stop execution before adapter invocation.
    /// </summary>
    [TestMethod]
    public async Task DefaultExecutorStopsOnAdapterValidationFailure()
    {
        var operation = Compile(CreateOperationVersion("fake"));
        var adapter = new ScriptedAdapter
        {
            Kind = "fake",
            ValidationResult = AdapterValidationResult.Failure(new OperationError
            {
                Code = OperationErrorCode.AdapterConfigurationInvalid,
                Message = "Adapter config is invalid."
            })
        };
        var executor = CreateExecutor(adapter);

        var result = await executor.ExecuteAsync(new OperationExecutionRequest
        {
            Operation = operation
        });

        Assert.AreEqual(OperationExecutionStatus.Failed, result.Status);
        Assert.AreEqual(OperationErrorCode.AdapterConfigurationInvalid, result.Error?.Code);
        Assert.AreEqual(0, adapter.ExecuteCount);
    }

    /// <summary>
    /// Verifies that mapper and validator failures are surfaced with stable statuses.
    /// </summary>
    [TestMethod]
    public async Task DefaultExecutorUsesMappingAndValidationHooks()
    {
        var operation = Compile(CreateOperationVersion("fake"));
        var adapter = new ScriptedAdapter
        {
            Kind = "fake"
        };
        var executor = new DefaultOperationExecutor(new OperationExecutorOptions
        {
            AdapterResolver = new OperationAdapterRegistry([adapter]),
            Mapper = new FailingMapper(OperationMappingStage.Request)
        });

        var result = await executor.ExecuteAsync(new OperationExecutionRequest
        {
            Operation = operation
        });

        Assert.AreEqual(OperationExecutionStatus.MappingFailed, result.Status);
        Assert.AreEqual(OperationErrorCode.MappingFailed, result.Error?.Code);
        Assert.AreEqual(0, adapter.ExecuteCount);
    }

    /// <summary>
    /// Verifies that validation hooks can reject execution before adapter invocation.
    /// </summary>
    [TestMethod]
    public async Task DefaultExecutorStopsOnValidationHookFailure()
    {
        var operation = Compile(CreateOperationVersion("fake"));
        var adapter = new ScriptedAdapter
        {
            Kind = "fake"
        };
        var executor = new DefaultOperationExecutor(new OperationExecutorOptions
        {
            AdapterResolver = new OperationAdapterRegistry([adapter]),
            Validator = new FailingValidator(OperationValidationTarget.Input)
        });

        var result = await executor.ExecuteAsync(new OperationExecutionRequest
        {
            Operation = operation
        });

        Assert.AreEqual(OperationExecutionStatus.ValidationFailed, result.Status);
        Assert.AreEqual(OperationErrorCode.ValidationFailed, result.Error?.Code);
        Assert.AreEqual(0, adapter.ExecuteCount);
    }

    /// <summary>
    /// Verifies that retryable adapter failures retry and eventually succeed.
    /// </summary>
    [TestMethod]
    public async Task DefaultExecutorRetriesRetryableFailures()
    {
        var operation = Compile(CreateOperationVersion("fake") with
        {
            ExecutionPolicy = new ExecutionPolicy
            {
                Retry = new RetryPolicy
                {
                    Attempts = 2,
                    Strategy = RetryBackoffStrategy.None
                }
            }
        });
        var adapter = new ScriptedAdapter
        {
            Kind = "fake",
            Results =
            [
                RetryableFailure(),
                RetryableFailure(),
                new AdapterExecutionResult
                {
                    Succeeded = true,
                    Status = "ok"
                }
            ]
        };
        var executor = CreateExecutor(adapter);

        var result = await executor.ExecuteAsync(new OperationExecutionRequest
        {
            Operation = operation
        });

        Assert.AreEqual(OperationExecutionStatus.Succeeded, result.Status);
        Assert.AreEqual(2, result.RetryAttempts);
        Assert.AreEqual(3, adapter.ExecuteCount);
    }

    /// <summary>
    /// Verifies that exhausted retry attempts return a retry exhaustion error.
    /// </summary>
    [TestMethod]
    public async Task DefaultExecutorReturnsRetryExhausted()
    {
        var operation = Compile(CreateOperationVersion("fake") with
        {
            ExecutionPolicy = new ExecutionPolicy
            {
                Retry = new RetryPolicy
                {
                    Attempts = 1,
                    Strategy = RetryBackoffStrategy.None
                }
            }
        });
        var adapter = new ScriptedAdapter
        {
            Kind = "fake",
            Results =
            [
                RetryableFailure(),
                RetryableFailure()
            ]
        };
        var executor = CreateExecutor(adapter);

        var result = await executor.ExecuteAsync(new OperationExecutionRequest
        {
            Operation = operation
        });

        Assert.AreEqual(OperationExecutionStatus.AdapterFailed, result.Status);
        Assert.AreEqual(OperationErrorCode.RetryExhausted, result.Error?.Code);
        Assert.AreEqual(1, result.RetryAttempts);
        Assert.AreEqual(2, adapter.ExecuteCount);
    }

    /// <summary>
    /// Verifies that the HTTP adapter executes a compiled operation through HttpClient.
    /// </summary>
    [TestMethod]
    public async Task HttpAdapterExecutesCustomerCreate()
    {
        var operation = Compile(CreateHttpOperationVersion());
        var handler = new CapturingHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.Created)
        {
            Content = new StringContent("""{"customerId":"c-200"}""")
        });
        var adapter = new HttpOperationAdapter(new HttpClient(handler), new DefaultOperationTemplateRenderer());
        var executor = new DefaultOperationExecutor(new OperationExecutorOptions
        {
            AdapterResolver = new OperationAdapterRegistry([adapter]),
            SecretResolver = new DictionarySecretResolver(new Dictionary<string, string>
            {
                ["${secret.crm.baseUrl}"] = "https://crm.example",
                ["${secret.crm.accessToken}"] = "token-123"
            })
        });

        var result = await executor.ExecuteAsync(new OperationExecutionRequest
        {
            Operation = operation,
            Input = new JsonObject
            {
                ["name"] = "Ada"
            }
        });

        Assert.AreEqual(OperationExecutionStatus.Succeeded, result.Status);
        Assert.AreEqual("201", result.AdapterStatus);
        Assert.AreEqual("c-200", result.Output?["customerId"]?.GetValue<string>());
        Assert.AreEqual(HttpMethod.Post, handler.Request?.Method);
        Assert.AreEqual("https://crm.example/customers", handler.Request?.RequestUri?.ToString());
        Assert.AreEqual("Bearer token-123", handler.Request?.Headers.Authorization?.ToString());
    }

    /// <summary>
    /// Verifies that unexpected HTTP status codes are normalized.
    /// </summary>
    [TestMethod]
    public async Task HttpAdapterNormalizesUnexpectedStatusCode()
    {
        var operation = Compile(CreateHttpOperationVersion());
        var handler = new CapturingHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("""{"error":"boom"}""")
        });
        var adapter = new HttpOperationAdapter(new HttpClient(handler), new DefaultOperationTemplateRenderer());
        var executor = new DefaultOperationExecutor(new OperationExecutorOptions
        {
            AdapterResolver = new OperationAdapterRegistry([adapter]),
            SecretResolver = new DictionarySecretResolver(new Dictionary<string, string>
            {
                ["${secret.crm.baseUrl}"] = "https://crm.example",
                ["${secret.crm.accessToken}"] = "token-123"
            })
        });

        var result = await executor.ExecuteAsync(new OperationExecutionRequest
        {
            Operation = operation
        });

        Assert.AreEqual(OperationExecutionStatus.AdapterFailed, result.Status);
        Assert.AreEqual(OperationErrorCode.UnexpectedStatusCode, result.Error?.Code);
        Assert.AreEqual("500", result.AdapterStatus);
    }

    /// <summary>
    /// Verifies that HTTP diagnostics do not expose configured secret values.
    /// </summary>
    [TestMethod]
    public async Task HttpAdapterRedactsSecretDiagnostics()
    {
        var operation = Compile(CreateHttpOperationVersion());
        var handler = new CapturingHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.Created)
        {
            Content = new StringContent("""{"token":"token-123","customerId":"c-300"}""")
        });
        var adapter = new HttpOperationAdapter(new HttpClient(handler), new DefaultOperationTemplateRenderer());
        var executor = new DefaultOperationExecutor(new OperationExecutorOptions
        {
            AdapterResolver = new OperationAdapterRegistry([adapter]),
            SecretResolver = new DictionarySecretResolver(new Dictionary<string, string>
            {
                ["${secret.crm.baseUrl}"] = "https://crm.example",
                ["${secret.crm.accessToken}"] = "token-123"
            })
        });

        var result = await executor.ExecuteAsync(new OperationExecutionRequest
        {
            Operation = operation
        });
        var diagnosticText = string.Join(" ", result.Diagnostics.SelectMany(diagnostic => diagnostic.Metadata.Values));

        Assert.IsFalse(diagnosticText.Contains("token-123", StringComparison.Ordinal));
        Assert.IsFalse(diagnosticText.Contains("https://crm.example", StringComparison.Ordinal));
        Assert.AreEqual("[REDACTED]", result.Output?["token"]?.GetValue<string>());
    }

    /// <summary>
    /// Verifies that the YAML loader reads the sample into operation models.
    /// </summary>
    [TestMethod]
    public void YamlLoaderLoadsSampleOperation()
    {
        var sample = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "samples", "customers.create.yaml"));
        var loadResult = new OperationYamlLoader().Load(sample);

        Assert.IsTrue(loadResult.Succeeded);
        Assert.IsNotNull(loadResult.OperationVersion);
        Assert.AreEqual("customers.create", loadResult.OperationVersion.OperationKey);
        Assert.AreEqual("http", loadResult.OperationVersion.Kind);
        Assert.AreEqual(2, loadResult.OperationVersion.Validations.Length);

        var compileResult = new DefaultOperationCompiler().Compile(loadResult.OperationVersion);
        Assert.IsTrue(compileResult.Succeeded);
        Assert.IsTrue(compileResult.Operation?.RequiredSecrets.Any(reference => reference.Expression == "${secret.crm.accessToken}"));
    }

    /// <summary>
    /// Verifies that the YAML module preserves adapter configuration without knowing its kind.
    /// </summary>
    [TestMethod]
    public void YamlLoaderPreservesUnknownAdapterKind()
    {
        var yaml = """
            key: customers.create
            version: 1.0.0
            kind: grpc
            adapter:
              method: POST
            """;

        var result = new OperationYamlLoader().Load(yaml);

        Assert.IsTrue(result.Succeeded);
        Assert.IsNotNull(result.OperationVersion);
        Assert.AreEqual("grpc", result.OperationVersion.Kind);
        Assert.AreEqual("grpc", result.OperationVersion.AdapterConfiguration.Kind);
        Assert.AreEqual("POST", result.OperationVersion.AdapterConfiguration.Settings["method"]?.GetValue<string>());
    }

    private static DefaultOperationExecutor CreateExecutor(params IAxolotlOperationAdapter[] adapters)
    {
        return new DefaultOperationExecutor(new OperationExecutorOptions
        {
            AdapterResolver = new OperationAdapterRegistry(adapters)
        });
    }

    private static OperationVersion CreateOperationVersion(string kind)
    {
        return new OperationVersion
        {
            OperationKey = "customers.create",
            Version = "1.0.0",
            Kind = kind,
            AdapterConfiguration = new AdapterConfiguration
            {
                Kind = kind,
                Settings = [],
                RequiredCapabilities = [kind]
            }
        };
    }

    private static OperationVersion CreateHttpOperationVersion()
    {
        return new OperationVersion
        {
            OperationKey = "customers.create",
            Version = "1.0.0",
            Kind = "http",
            AdapterConfiguration = new HttpAdapterConfiguration
            {
                Method = "POST",
                BaseUrl = "${secret.crm.baseUrl}",
                Path = "/customers",
                Headers = new Dictionary<string, string>
                {
                    ["Authorization"] = "Bearer ${secret.crm.accessToken}",
                    ["Content-Type"] = "application/json"
                },
                ExpectedStatusCodes = [201]
            }.ToAdapterConfiguration(),
            RedactionPolicy = new RedactionPolicy
            {
                Headers = ["Authorization"],
                BodyPaths = ["$.token"]
            }
        };
    }

    private static CompiledOperation Compile(OperationVersion operation)
    {
        var result = new DefaultOperationCompiler().Compile(operation);

        Assert.IsTrue(result.Succeeded);
        Assert.IsNotNull(result.Operation);
        return result.Operation;
    }

    private static AdapterExecutionResult RetryableFailure()
    {
        return new AdapterExecutionResult
        {
            Succeeded = false,
            Error = new OperationError
            {
                Code = OperationErrorCode.AdapterExecutionFailed,
                Message = "Temporary failure.",
                Retryable = true
            }
        };
    }

    private sealed class ScriptedAdapter : IAxolotlOperationAdapter
    {
        public string Kind { get; init; } = "fake";

        public List<AdapterExecutionResult> Results { get; init; } = [];

        public AdapterValidationResult ValidationResult { get; init; } = AdapterValidationResult.Success;

        public int ExecuteCount { get; private set; }

        public ValueTask<AdapterValidationResult> ValidateAsync(
            CompiledOperation operation,
            CancellationToken cancellationToken)
        {
            return ValueTask.FromResult(ValidationResult);
        }

        public ValueTask<AdapterExecutionResult> ExecuteAsync(
            AdapterExecutionRequest request,
            CancellationToken cancellationToken)
        {
            ExecuteCount++;

            return ValueTask.FromResult(Results.Count >= ExecuteCount
                ? Results[ExecuteCount - 1]
                : new AdapterExecutionResult
                {
                    Succeeded = true,
                    Status = "ok",
                    Payload = request.Payload?.DeepClone()
                });
        }
    }

    private sealed class FailingMapper : IOperationPayloadMapper
    {
        private readonly OperationMappingStage stage;

        public FailingMapper(OperationMappingStage stage)
        {
            this.stage = stage;
        }

        public ValueTask<OperationMappingResult> MapAsync(
            OperationMappingRequest request,
            CancellationToken cancellationToken)
        {
            if (request.Stage == stage)
            {
                return ValueTask.FromResult(OperationMappingResult.Failure(new OperationError
                {
                    Code = OperationErrorCode.MappingFailed,
                    Message = "Mapping failed."
                }));
            }

            return ValueTask.FromResult(OperationMappingResult.Success(request.Payload?.DeepClone()));
        }
    }

    private sealed class FailingValidator : IOperationPayloadValidator
    {
        private readonly OperationValidationTarget target;

        public FailingValidator(OperationValidationTarget target)
        {
            this.target = target;
        }

        public ValueTask<OperationValidationResult> ValidateAsync(
            OperationValidationRequest request,
            CancellationToken cancellationToken)
        {
            if (request.Target == target)
            {
                return ValueTask.FromResult(OperationValidationResult.Failure(new OperationError
                {
                    Code = OperationErrorCode.ValidationFailed,
                    Message = "Validation failed."
                }));
            }

            return ValueTask.FromResult(OperationValidationResult.Success);
        }
    }

    private sealed class CapturingHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> handler;

        public CapturingHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
        {
            this.handler = handler;
        }

        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Request = request;
            return Task.FromResult(handler(request));
        }
    }
}
