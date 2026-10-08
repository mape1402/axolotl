using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Axolotl.Mesh.Http;

/// <summary>
/// Executes compiled HTTP operations through an <see cref="HttpClient"/>.
/// </summary>
public sealed class HttpOperationAdapter : IAxolotlOperationAdapter
{
    private readonly HttpClient httpClient;

    /// <summary>
    /// Initializes a new instance of the <see cref="HttpOperationAdapter"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client used to send requests.</param>
    public HttpOperationAdapter(HttpClient httpClient)
    {
        this.httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    }

    /// <inheritdoc />
    public string Kind => HttpAdapterConfiguration.AdapterKind;

    /// <inheritdoc />
    public ValueTask<AdapterValidationResult> ValidateAsync(
        CompiledOperation operation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);

        if (!string.Equals(operation.Kind, Kind, StringComparison.Ordinal))
        {
            return ValueTask.FromResult(AdapterValidationResult.Failure(InvalidConfiguration(
                $"HTTP adapter cannot execute operation kind '{operation.Kind}'.")));
        }

        var configuration = ReadConfiguration(operation);
        if (configuration is null)
        {
            return ValueTask.FromResult(AdapterValidationResult.Failure(InvalidConfiguration(
                "HTTP adapter configuration could not be read.")));
        }

        var errors = new List<OperationError>();
        if (string.IsNullOrWhiteSpace(configuration.Method))
        {
            errors.Add(InvalidConfiguration("HTTP method is required."));
        }

        if (string.IsNullOrWhiteSpace(configuration.BaseUrl))
        {
            errors.Add(InvalidConfiguration("HTTP base URL is required."));
        }

        if (string.IsNullOrWhiteSpace(configuration.Path))
        {
            errors.Add(InvalidConfiguration("HTTP path is required."));
        }

        return ValueTask.FromResult(errors.Count == 0
            ? AdapterValidationResult.Success
            : AdapterValidationResult.Failure([.. errors]));
    }

    /// <inheritdoc />
    public async ValueTask<AdapterExecutionResult> ExecuteAsync(
        AdapterExecutionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var configuration = ReadConfiguration(request.Operation);
        if (configuration is null)
        {
            return Failed(InvalidConfiguration("HTTP adapter configuration could not be read."));
        }

        try
        {
            using var httpRequest = CreateRequest(configuration, request);
            var requestDiagnostic = new OperationDiagnostic
            {
                Name = "http.request",
                Message = "HTTP adapter prepared a request.",
                Metadata = CreateRequestMetadata(httpRequest)
            };
            var stopwatch = Stopwatch.StartNew();
            using var response = await httpClient.SendAsync(
                    httpRequest,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken)
                .ConfigureAwait(false);
            stopwatch.Stop();

            var responseText = await ReadResponseBodyAsync(response, configuration, cancellationToken)
                .ConfigureAwait(false);
            var payload = ParseResponsePayload(responseText);
            var metadata = CreateResponseMetadata(response, stopwatch.Elapsed);
            var diagnostics = DefaultRedactionService.Instance.RedactDiagnostics(
                new[]
                {
                    requestDiagnostic,
                    new OperationDiagnostic
                    {
                        Name = "http.response",
                        Message = "HTTP adapter received a response.",
                        Metadata = metadata
                    }
                },
                request.Operation.RedactionPolicy,
                request.ResolvedSecrets);

            var expectedStatusCodes = configuration.ExpectedStatusCodes.Length == 0
                ? Enumerable.Range(200, 100).ToArray()
                : configuration.ExpectedStatusCodes;

            if (!expectedStatusCodes.Contains((int)response.StatusCode))
            {
                return new AdapterExecutionResult
                {
                    Succeeded = false,
                    Status = ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture),
                    Payload = payload,
                    Error = new OperationError
                    {
                        Code = OperationErrorCode.UnexpectedStatusCode,
                        Message = $"HTTP adapter returned unexpected status code {(int)response.StatusCode}.",
                        Retryable = (int)response.StatusCode >= 500,
                        Metadata = new Dictionary<string, string>
                        {
                            ["http.status_code"] = ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture)
                        }
                    },
                    Diagnostics = diagnostics
                };
            }

            return new AdapterExecutionResult
            {
                Succeeded = true,
                Status = ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture),
                Payload = payload,
                Diagnostics = diagnostics
            };
        }
        catch (JsonException exception)
        {
            return Failed(new OperationError
            {
                Code = OperationErrorCode.ResponseParsingFailed,
                Message = "HTTP response payload could not be parsed.",
                Metadata = new Dictionary<string, string>
                {
                    ["exception.type"] = exception.GetType().Name
                }
            });
        }
        catch (HttpRequestException exception)
        {
            return Failed(new OperationError
            {
                Code = OperationErrorCode.AdapterExecutionFailed,
                Message = exception.Message,
                Retryable = true,
                Metadata = new Dictionary<string, string>
                {
                    ["exception.type"] = exception.GetType().Name
                }
            });
        }
        catch (InvalidOperationException exception)
        {
            return Failed(new OperationError
            {
                Code = OperationErrorCode.AdapterConfigurationInvalid,
                Message = exception.Message,
                Metadata = new Dictionary<string, string>
                {
                    ["exception.type"] = exception.GetType().Name
                }
            });
        }
    }

    private static HttpAdapterConfiguration? ReadConfiguration(CompiledOperation operation)
    {
        if (!string.Equals(operation.AdapterConfiguration.Kind, HttpAdapterConfiguration.AdapterKind, StringComparison.Ordinal))
        {
            return null;
        }

        return operation.AdapterConfiguration.Settings.Deserialize<HttpAdapterConfiguration>(AxolotlJson.Options);
    }

    private static HttpRequestMessage CreateRequest(
        HttpAdapterConfiguration configuration,
        AdapterExecutionRequest request)
    {
        var resolvedSecrets = request.ResolvedSecrets;
        var uri = BuildUri(configuration, resolvedSecrets);
        var httpRequest = new HttpRequestMessage(new HttpMethod(configuration.Method), uri);

        ApplyAuthentication(configuration, httpRequest, resolvedSecrets);

        if (request.Payload is not null)
        {
            var requestBody = request.Payload.ToJsonString(AxolotlJson.Options);
            ValidateRequestBodySize(configuration, requestBody);
            httpRequest.Content = new StringContent(requestBody, Encoding.UTF8, "application/json");
        }

        foreach (var header in configuration.Headers)
        {
            var value = SecretTemplate.ReplaceSecrets(header.Value, resolvedSecrets);
            if (header.Key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase) && httpRequest.Content is not null)
            {
                httpRequest.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(value);
                continue;
            }

            if (!httpRequest.Headers.TryAddWithoutValidation(header.Key, value))
            {
                httpRequest.Content ??= new StringContent(string.Empty, Encoding.UTF8, "application/json");
                httpRequest.Content.Headers.TryAddWithoutValidation(header.Key, value);
            }
        }

        return httpRequest;
    }

    private static Uri BuildUri(
        HttpAdapterConfiguration configuration,
        IReadOnlyDictionary<string, string> resolvedSecrets)
    {
        var baseUrl = SecretTemplate.ReplaceSecrets(configuration.BaseUrl, resolvedSecrets);
        var path = SecretTemplate.ReplaceSecrets(configuration.Path, resolvedSecrets);
        var builder = new UriBuilder(new Uri(new Uri(baseUrl, UriKind.Absolute), path));
        var queryParameters = new Dictionary<string, string>(configuration.Query, StringComparer.Ordinal);

        if (configuration.Auth is
            {
                Mode: HttpAuthMode.ApiKeyQuery,
                Token: not null,
                QueryName: not null
            } &&
            resolvedSecrets.TryGetValue(configuration.Auth.Token.Expression, out var queryToken))
        {
            queryParameters[configuration.Auth.QueryName] = queryToken;
        }

        if (queryParameters.Count > 0)
        {
            var query = string.Join("&", queryParameters.Select(parameter =>
                $"{Uri.EscapeDataString(parameter.Key)}={Uri.EscapeDataString(SecretTemplate.ReplaceSecrets(parameter.Value, resolvedSecrets))}"));
            builder.Query = query;
        }

        return builder.Uri;
    }

    private static void ApplyAuthentication(
        HttpAdapterConfiguration configuration,
        HttpRequestMessage request,
        IReadOnlyDictionary<string, string> resolvedSecrets)
    {
        if (configuration.Auth is null || configuration.Auth.Mode == HttpAuthMode.None)
        {
            return;
        }

        switch (configuration.Auth.Mode)
        {
            case HttpAuthMode.Bearer when configuration.Auth.Token is not null &&
                resolvedSecrets.TryGetValue(configuration.Auth.Token.Expression, out var bearerToken):
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
                break;

            case HttpAuthMode.Basic when configuration.Auth.Username is not null &&
                configuration.Auth.Password is not null &&
                resolvedSecrets.TryGetValue(configuration.Auth.Username.Expression, out var username) &&
                resolvedSecrets.TryGetValue(configuration.Auth.Password.Expression, out var password):
                var value = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{username}:{password}"));
                request.Headers.Authorization = new AuthenticationHeaderValue("Basic", value);
                break;

            case HttpAuthMode.ApiKeyHeader when configuration.Auth.Token is not null &&
                configuration.Auth.HeaderName is not null &&
                resolvedSecrets.TryGetValue(configuration.Auth.Token.Expression, out var headerToken):
                request.Headers.TryAddWithoutValidation(configuration.Auth.HeaderName, headerToken);
                break;
        }
    }

    private static async ValueTask<string?> ReadResponseBodyAsync(
        HttpResponseMessage response,
        HttpAdapterConfiguration configuration,
        CancellationToken cancellationToken)
    {
        var responseText = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        if (configuration.ResponseBodySizeLimitBytes is { } limit &&
            Encoding.UTF8.GetByteCount(responseText) > limit)
        {
            throw new JsonException("HTTP response body exceeded the configured size limit.");
        }

        return string.IsNullOrWhiteSpace(responseText) ? null : responseText;
    }

    private static JsonNode? ParseResponsePayload(string? responseText)
    {
        if (string.IsNullOrWhiteSpace(responseText))
        {
            return null;
        }

        var trimmed = responseText.TrimStart();
        if (trimmed.StartsWith('{') || trimmed.StartsWith('['))
        {
            return JsonNode.Parse(responseText);
        }

        return JsonValue.Create(responseText);
    }

    private static Dictionary<string, string> CreateResponseMetadata(
        HttpResponseMessage response,
        TimeSpan elapsed)
    {
        var metadata = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["http.status_code"] = ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture),
            ["http.elapsed_ms"] = elapsed.TotalMilliseconds.ToString("0.###", CultureInfo.InvariantCulture)
        };

        foreach (var header in response.Headers)
        {
            metadata[$"http.response.header.{header.Key}"] = string.Join(",", header.Value);
        }

        foreach (var header in response.Content.Headers)
        {
            metadata[$"http.response.header.{header.Key}"] = string.Join(",", header.Value);
        }

        return metadata;
    }

    private static Dictionary<string, string> CreateRequestMetadata(HttpRequestMessage request)
    {
        var metadata = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["http.method"] = request.Method.Method,
            ["http.url"] = request.RequestUri?.ToString() ?? string.Empty
        };

        foreach (var header in request.Headers)
        {
            metadata[$"http.request.header.{header.Key}"] = string.Join(",", header.Value);
        }

        if (request.Content is not null)
        {
            foreach (var header in request.Content.Headers)
            {
                metadata[$"http.request.header.{header.Key}"] = string.Join(",", header.Value);
            }
        }

        return metadata;
    }

    private static void ValidateRequestBodySize(HttpAdapterConfiguration configuration, string requestBody)
    {
        if (configuration.RequestBodySizeLimitBytes is { } limit &&
            Encoding.UTF8.GetByteCount(requestBody) > limit)
        {
            throw new InvalidOperationException("HTTP request body exceeded the configured size limit.");
        }
    }

    private static AdapterExecutionResult Failed(OperationError error)
    {
        return new AdapterExecutionResult
        {
            Succeeded = false,
            Error = error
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
}
