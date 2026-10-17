using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Axolotl.Mesh;
using Axolotl.Mesh.DependencyInjection;
using Axolotl.Mesh.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Axolotl.Mesh.Http.Tests;

/// <summary>
/// Verifies HTTP adapter behavior beyond the initial executable slice.
/// </summary>
[TestClass]
public sealed class HttpAdapterBehaviorTests
{
    /// <summary>
    /// Verifies that HTTP request path, query, headers, and body templates are rendered from input and context.
    /// </summary>
    [TestMethod]
    public async Task HttpAdapterRendersPathQueryHeadersAndBodyTemplate()
    {
        var configuration = new HttpAdapterConfiguration
        {
            Method = "POST",
            BaseUrl = "${secret.crm.baseUrl}",
            Path = "/customers/${input.id}",
            Query = new Dictionary<string, string>
            {
                ["source"] = "${metadata.source}",
                ["trace"] = "${context.correlationId}"
            },
            Headers = new Dictionary<string, string>
            {
                ["Content-Type"] = "application/json",
                ["X-Customer-Name"] = "${input.name}",
                ["X-Correlation-Id"] = "${context.correlationId}"
            },
            BodyTemplate = new JsonObject
            {
                ["externalId"] = "${input.id}",
                ["name"] = "${input.name}",
                ["age"] = "${input.age}",
                ["correlationId"] = "${context.correlationId}",
                ["source"] = "${metadata.source}"
            },
            ExpectedStatusCodes = [201]
        };
        var handler = new CapturingHttpMessageHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent("""{"customerId":"crm-cust-001"}""", Encoding.UTF8, "application/json")
            }));
        var adapter = new HttpOperationAdapter(new HttpClient(handler), new DefaultOperationTemplateRenderer());

        var result = await adapter.ExecuteAsync(
            new AdapterExecutionRequest
            {
                Operation = Compile(configuration),
                Context = new OperationExecutionContext
                {
                    CorrelationId = "corr-123",
                    Metadata = new Dictionary<string, string>
                    {
                        ["source"] = "unit-test"
                    }
                },
                Payload = new JsonObject
                {
                    ["id"] = "cust-001",
                    ["name"] = "Ada Lovelace",
                    ["age"] = 37
                },
                ResolvedSecrets = new Dictionary<string, string>
                {
                    ["${secret.crm.baseUrl}"] = "https://crm.example"
                }
            },
            CancellationToken.None);

        var body = JsonNode.Parse(handler.RequestBody!)!.AsObject();

        Assert.IsTrue(result.Succeeded);
        Assert.AreEqual("https://crm.example/customers/cust-001?source=unit-test&trace=corr-123", handler.RequestUri?.ToString());
        Assert.AreEqual("Ada Lovelace", handler.RequestHeaders["X-Customer-Name"]);
        Assert.AreEqual("corr-123", handler.RequestHeaders["X-Correlation-Id"]);
        Assert.AreEqual("application/json", handler.ContentHeaders["Content-Type"]);
        Assert.AreEqual("cust-001", body["externalId"]?.GetValue<string>());
        Assert.AreEqual("Ada Lovelace", body["name"]?.GetValue<string>());
        Assert.AreEqual(37, body["age"]?.GetValue<int>());
        Assert.AreEqual("corr-123", body["correlationId"]?.GetValue<string>());
        Assert.AreEqual("unit-test", body["source"]?.GetValue<string>());
    }

    /// <summary>
    /// Verifies the supported HTTP authentication modes.
    /// </summary>
    [TestMethod]
    public async Task HttpAdapterSupportsAuthenticationModes()
    {
        var bearer = await ExecuteAuthenticatedRequestAsync(new HttpAuthConfiguration
        {
            Mode = HttpAuthMode.Bearer,
            Token = SecretReference.Parse("${secret.auth.token}")
        });
        Assert.AreEqual("Bearer token-value", bearer.RequestHeaders["Authorization"]);

        var basic = await ExecuteAuthenticatedRequestAsync(new HttpAuthConfiguration
        {
            Mode = HttpAuthMode.Basic,
            Username = SecretReference.Parse("${secret.auth.username}"),
            Password = SecretReference.Parse("${secret.auth.password}")
        });
        Assert.AreEqual(
            $"Basic {Convert.ToBase64String(Encoding.UTF8.GetBytes("user-value:password-value"))}",
            basic.RequestHeaders["Authorization"]);

        var apiKeyHeader = await ExecuteAuthenticatedRequestAsync(new HttpAuthConfiguration
        {
            Mode = HttpAuthMode.ApiKeyHeader,
            Token = SecretReference.Parse("${secret.auth.token}"),
            HeaderName = "X-Api-Key"
        });
        Assert.AreEqual("token-value", apiKeyHeader.RequestHeaders["X-Api-Key"]);

        var apiKeyQuery = await ExecuteAuthenticatedRequestAsync(new HttpAuthConfiguration
        {
            Mode = HttpAuthMode.ApiKeyQuery,
            Token = SecretReference.Parse("${secret.auth.token}"),
            QueryName = "api_key"
        });
        Assert.AreEqual("https://api.example/resource?api_key=token-value", apiKeyQuery.RequestUri?.ToString());
    }

    /// <summary>
    /// Verifies that invalid HTTP adapter configuration is reported before execution.
    /// </summary>
    [TestMethod]
    public async Task HttpAdapterValidatesConfigurationStrongly()
    {
        var configuration = new HttpAdapterConfiguration
        {
            Method = "POST /bad",
            BaseUrl = "not-a-url",
            Path = "https://api.example/absolute",
            Query = new Dictionary<string, string>
            {
                [" "] = "value"
            },
            Headers = new Dictionary<string, string>
            {
                [" "] = "value"
            },
            ExpectedStatusCodes = [99, 600],
            Auth = new HttpAuthConfiguration
            {
                Mode = HttpAuthMode.Bearer
            },
            RequestBodySizeLimitBytes = 0,
            ResponseBodySizeLimitBytes = -1
        };
        var adapter = new HttpOperationAdapter(new HttpClient(new CapturingHttpMessageHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)))),
            new DefaultOperationTemplateRenderer());

        var result = await adapter.ValidateAsync(Compile(configuration), CancellationToken.None);
        var messages = string.Join(" ", result.Errors.Select(error => error.Message));

        Assert.IsFalse(result.Succeeded);
        Assert.IsTrue(result.Errors.All(error => error.Code == OperationErrorCode.AdapterConfigurationInvalid));
        Assert.IsTrue(messages.Contains("method", StringComparison.OrdinalIgnoreCase));
        Assert.IsTrue(messages.Contains("base URL", StringComparison.OrdinalIgnoreCase));
        Assert.IsTrue(messages.Contains("path", StringComparison.OrdinalIgnoreCase));
        Assert.IsTrue(messages.Contains("status code", StringComparison.OrdinalIgnoreCase));
        Assert.IsTrue(messages.Contains("Bearer token", StringComparison.OrdinalIgnoreCase));
        Assert.IsTrue(messages.Contains("size limit", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Verifies that JSON, text, and empty HTTP responses are normalized.
    /// </summary>
    [TestMethod]
    public async Task HttpAdapterHandlesJsonTextAndEmptyResponses()
    {
        var json = await ExecuteResponseAsync(new StringContent("""{"ok":true}""", Encoding.UTF8, "application/json"));
        Assert.AreEqual(true, json.Payload?["ok"]?.GetValue<bool>());

        var text = await ExecuteResponseAsync(new StringContent("plain response", Encoding.UTF8, "text/plain"));
        Assert.AreEqual("plain response", text.Payload?.GetValue<string>());

        var empty = await ExecuteResponseAsync(null);
        Assert.IsNull(empty.Payload);
    }

    /// <summary>
    /// Verifies that request and response body size limits are enforced.
    /// </summary>
    [TestMethod]
    public async Task HttpAdapterEnforcesBodySizeLimits()
    {
        var requestLimitConfiguration = CreateBaseConfiguration() with
        {
            Method = "POST",
            RequestBodySizeLimitBytes = 5
        };
        var requestLimit = await ExecuteDirectAsync(
            requestLimitConfiguration,
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)),
            new JsonObject
            {
                ["value"] = "this payload is too large"
            });

        Assert.IsFalse(requestLimit.Result.Succeeded);
        Assert.AreEqual(OperationErrorCode.AdapterExecutionFailed, requestLimit.Result.Error?.Code);

        var responseLimitConfiguration = CreateBaseConfiguration() with
        {
            ResponseBodySizeLimitBytes = 5
        };
        var responseLimit = await ExecuteDirectAsync(
            responseLimitConfiguration,
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("this response is too large", Encoding.UTF8, "text/plain")
            }));

        Assert.IsFalse(responseLimit.Result.Succeeded);
        Assert.AreEqual(OperationErrorCode.ResponseParsingFailed, responseLimit.Result.Error?.Code);
    }

    /// <summary>
    /// Verifies that executor timeout and caller cancellation are distinct outcomes.
    /// </summary>
    [TestMethod]
    public async Task DefaultExecutorDistinguishesTimeoutAndCancellation()
    {
        var operation = Compile(
            CreateBaseConfiguration(),
            new ExecutionPolicy
            {
                TimeoutMs = 1,
                Retry = new RetryPolicy
                {
                    Attempts = 0
                }
            });
        var timeoutExecutor = CreateExecutor(new DelayingAdapter());

        var timeout = await timeoutExecutor.ExecuteAsync(new OperationExecutionRequest
        {
            Operation = operation
        });

        Assert.AreEqual(OperationExecutionStatus.AdapterFailed, timeout.Status);
        Assert.AreEqual(OperationErrorCode.Timeout, timeout.Error?.Code);

        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var cancelled = await timeoutExecutor.ExecuteAsync(new OperationExecutionRequest
        {
            Operation = operation,
            CancellationToken = cancellation.Token
        });

        Assert.AreEqual(OperationExecutionStatus.Cancelled, cancelled.Status);
        Assert.AreNotEqual(OperationErrorCode.Timeout, cancelled.Error?.Code);
    }

    /// <summary>
    /// Verifies that unexpected HTTP status diagnostics and error metadata are redacted.
    /// </summary>
    [TestMethod]
    public async Task HttpAdapterRedactsUnexpectedStatusDiagnostics()
    {
        var configuration = CreateBaseConfiguration() with
        {
            Auth = new HttpAuthConfiguration
            {
                Mode = HttpAuthMode.Bearer,
                Token = SecretReference.Parse("${secret.auth.token}")
            }
        };
        var handler = new CapturingHttpMessageHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway)
            {
                Content = new StringContent("""{"token":"token-value","message":"failure"}""", Encoding.UTF8, "application/json")
            }));
        var adapter = new HttpOperationAdapter(new HttpClient(handler), new DefaultOperationTemplateRenderer());
        var executor = new DefaultOperationExecutor(new OperationExecutorOptions
        {
            AdapterResolver = new OperationAdapterRegistry([adapter]),
            SecretResolver = new DictionarySecretResolver(new Dictionary<string, string>
            {
                ["${secret.auth.token}"] = "token-value"
            })
        });

        var result = await executor.ExecuteAsync(new OperationExecutionRequest
        {
            Operation = Compile(configuration, redactionPolicy: new RedactionPolicy
            {
                Headers = ["Authorization"],
                BodyPaths = ["$.token"]
            })
        });
        var diagnosticText = string.Join(" ", result.Diagnostics.SelectMany(diagnostic => diagnostic.Metadata.Values));
        var errorText = string.Join(" ", result.Error?.Metadata.Values ?? Enumerable.Empty<string>());

        Assert.AreEqual(OperationExecutionStatus.AdapterFailed, result.Status);
        Assert.AreEqual(OperationErrorCode.UnexpectedStatusCode, result.Error?.Code);
        Assert.IsFalse(diagnosticText.Contains("token-value", StringComparison.Ordinal));
        Assert.IsFalse(errorText.Contains("token-value", StringComparison.Ordinal));
        Assert.IsTrue(errorText.Contains("[REDACTED]", StringComparison.Ordinal));
    }

    /// <summary>
    /// Verifies that the HTTP adapter dependency injection helper exposes the HttpClient builder.
    /// </summary>
    [TestMethod]
    public async Task DependencyInjectionConfiguresHttpClientBuilder()
    {
        var handler = new CapturingHttpMessageHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"ok":true}""", Encoding.UTF8, "application/json")
            }));
        IServiceCollection services = new ServiceCollection();
        services.AddSingleton(handler);
        services
            .AddAxolotl()
            .UseHttp(http =>
                http.HttpClient.ConfigurePrimaryHttpMessageHandler(serviceProvider =>
                    serviceProvider.GetRequiredService<CapturingHttpMessageHandler>()));

        using var serviceProvider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });

        var executor = serviceProvider.GetRequiredService<IAxolotlExecutor>();
        var result = await executor.ExecuteAsync(new OperationExecutionRequest
        {
            Operation = Compile(CreateBaseConfiguration())
        });

        Assert.AreEqual(OperationExecutionStatus.Succeeded, result.Status);
        Assert.AreEqual("https://api.example/resource", handler.RequestUri?.ToString());
    }

    private static async Task<CapturingHttpMessageHandler> ExecuteAuthenticatedRequestAsync(HttpAuthConfiguration auth)
    {
        var configuration = CreateBaseConfiguration() with
        {
            Auth = auth
        };
        var execution = await ExecuteDirectAsync(
            configuration,
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"ok":true}""", Encoding.UTF8, "application/json")
            }),
            secrets: new Dictionary<string, string>
            {
                ["${secret.auth.token}"] = "token-value",
                ["${secret.auth.username}"] = "user-value",
                ["${secret.auth.password}"] = "password-value"
            });

        Assert.IsTrue(execution.Result.Succeeded);
        return execution.Handler;
    }

    private static async Task<AdapterExecutionResult> ExecuteResponseAsync(HttpContent? content)
    {
        var execution = await ExecuteDirectAsync(
            CreateBaseConfiguration(),
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = content
            }));

        Assert.IsTrue(execution.Result.Succeeded);
        return execution.Result;
    }

    private static async Task<(AdapterExecutionResult Result, CapturingHttpMessageHandler Handler)> ExecuteDirectAsync(
        HttpAdapterConfiguration configuration,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler,
        JsonNode? payload = null,
        OperationExecutionContext? context = null,
        Dictionary<string, string>? secrets = null)
    {
        var capturingHandler = new CapturingHttpMessageHandler(handler);
        var adapter = new HttpOperationAdapter(new HttpClient(capturingHandler), new DefaultOperationTemplateRenderer());
        var result = await adapter.ExecuteAsync(
            new AdapterExecutionRequest
            {
                Operation = Compile(configuration),
                Context = context ?? new OperationExecutionContext(),
                Payload = payload,
                ResolvedSecrets = secrets ?? []
            },
            CancellationToken.None);

        return (result, capturingHandler);
    }

    private static DefaultOperationExecutor CreateExecutor(params IAxolotlOperationAdapter[] adapters)
    {
        return new DefaultOperationExecutor(new OperationExecutorOptions
        {
            AdapterResolver = new OperationAdapterRegistry(adapters)
        });
    }

    private static HttpAdapterConfiguration CreateBaseConfiguration()
    {
        return new HttpAdapterConfiguration
        {
            Method = "GET",
            BaseUrl = "https://api.example",
            Path = "/resource",
            ExpectedStatusCodes = [200]
        };
    }

    private static CompiledOperation Compile(
        HttpAdapterConfiguration configuration,
        ExecutionPolicy? executionPolicy = null,
        RedactionPolicy? redactionPolicy = null)
    {
        var result = new DefaultOperationCompiler().Compile(new OperationVersion
        {
            OperationKey = "http.test",
            Version = "1.0.0",
            Kind = HttpAdapterConfiguration.AdapterKind,
            AdapterConfiguration = configuration.ToAdapterConfiguration(),
            ExecutionPolicy = executionPolicy ?? new ExecutionPolicy(),
            RedactionPolicy = redactionPolicy ?? new RedactionPolicy
            {
                Headers = ["Authorization"],
                BodyPaths = ["$.token"]
            }
        });

        Assert.IsTrue(result.Succeeded);
        Assert.IsNotNull(result.Operation);
        return result.Operation;
    }

    private sealed class CapturingHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler;

        public CapturingHttpMessageHandler(
            Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
        {
            this.handler = handler;
        }

        public Uri? RequestUri { get; private set; }

        public Dictionary<string, string> RequestHeaders { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, string> ContentHeaders { get; } = new(StringComparer.OrdinalIgnoreCase);

        public string? RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            foreach (var header in request.Headers)
            {
                RequestHeaders[header.Key] = string.Join(",", header.Value);
            }

            if (request.Content is not null)
            {
                RequestBody = await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                foreach (var header in request.Content.Headers)
                {
                    ContentHeaders[header.Key] = string.Join(",", header.Value);
                }
            }

            return await handler(request, cancellationToken).ConfigureAwait(false);
        }
    }

    private sealed class DelayingAdapter : IAxolotlOperationAdapter
    {
        public string Kind => HttpAdapterConfiguration.AdapterKind;

        public ValueTask<AdapterValidationResult> ValidateAsync(
            CompiledOperation operation,
            CancellationToken cancellationToken)
        {
            return ValueTask.FromResult(AdapterValidationResult.Success);
        }

        public async ValueTask<AdapterExecutionResult> ExecuteAsync(
            AdapterExecutionRequest request,
            CancellationToken cancellationToken)
        {
            await Task.Delay(TimeSpan.FromSeconds(10), cancellationToken).ConfigureAwait(false);

            return new AdapterExecutionResult
            {
                Succeeded = true
            };
        }
    }
}
