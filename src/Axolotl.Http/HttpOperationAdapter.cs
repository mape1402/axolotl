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
    private readonly IOperationTemplateRenderer templateRenderer;

    /// <summary>
    /// Initializes a new instance of the <see cref="HttpOperationAdapter"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client used to send requests.</param>
    /// <param name="templateRenderer">The renderer used to bind operation templates.</param>
    public HttpOperationAdapter(
        HttpClient httpClient,
        IOperationTemplateRenderer templateRenderer)
    {
        this.httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        this.templateRenderer = templateRenderer ?? throw new ArgumentNullException(nameof(templateRenderer));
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

        HttpAdapterConfiguration? configuration;
        try
        {
            configuration = ReadConfiguration(operation);
        }
        catch (JsonException exception)
        {
            return ValueTask.FromResult(AdapterValidationResult.Failure(InvalidConfiguration(
                $"HTTP adapter configuration could not be read: {exception.Message}")));
        }

        if (configuration is null)
        {
            return ValueTask.FromResult(AdapterValidationResult.Failure(InvalidConfiguration(
                "HTTP adapter configuration could not be read.")));
        }

        var errors = ValidateConfiguration(configuration);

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
            var payload = ParseResponsePayload(
                responseText,
                response.Content.Headers.ContentType?.MediaType);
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
                var error = DefaultRedactionService.Instance.RedactError(
                    new OperationError
                    {
                        Code = OperationErrorCode.UnexpectedStatusCode,
                        Message = $"HTTP adapter returned unexpected status code {(int)response.StatusCode}.",
                        Retryable = (int)response.StatusCode >= 500,
                        Metadata = CreateUnexpectedStatusMetadata(response, responseText)
                    },
                    request.Operation.RedactionPolicy,
                    request.ResolvedSecrets);

                return new AdapterExecutionResult
                {
                    Succeeded = false,
                    Status = ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture),
                    Payload = payload,
                    Error = error,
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
        catch (HttpBodySizeLimitExceededException exception)
        {
            return Failed(new OperationError
            {
                Code = exception.Code,
                Message = exception.Message
            });
        }
        catch (OperationTemplateException exception)
        {
            return Failed(new OperationError
            {
                Code = OperationErrorCode.MappingFailed,
                Message = exception.Message
            });
        }
        catch (HttpConfigurationException exception)
        {
            return Failed(InvalidConfiguration(exception.Message));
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
        catch (UriFormatException exception)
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
        catch (FormatException exception)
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

    private List<OperationError> ValidateConfiguration(HttpAdapterConfiguration configuration)
    {
        var errors = new List<OperationError>();

        if (string.IsNullOrWhiteSpace(configuration.Method))
        {
            errors.Add(InvalidConfiguration("HTTP method is required."));
        }
        else if (!IsHttpToken(configuration.Method))
        {
            errors.Add(InvalidConfiguration("HTTP method contains invalid characters."));
        }

        if (string.IsNullOrWhiteSpace(configuration.BaseUrl))
        {
            errors.Add(InvalidConfiguration("HTTP base URL is required."));
        }
        else if (!templateRenderer.ContainsTemplate(configuration.BaseUrl) &&
            !Uri.TryCreate(configuration.BaseUrl, UriKind.Absolute, out _))
        {
            errors.Add(InvalidConfiguration("HTTP base URL must be absolute when it is not templated."));
        }

        if (string.IsNullOrWhiteSpace(configuration.Path))
        {
            errors.Add(InvalidConfiguration("HTTP path is required."));
        }
        else if (!templateRenderer.ContainsTemplate(configuration.Path) &&
            !Uri.TryCreate(configuration.Path, UriKind.Relative, out _))
        {
            errors.Add(InvalidConfiguration("HTTP path must be relative when it is not templated."));
        }

        foreach (var statusCode in configuration.ExpectedStatusCodes)
        {
            if (statusCode is < 100 or > 599)
            {
                errors.Add(InvalidConfiguration($"HTTP expected status code '{statusCode}' is outside the valid range."));
            }
        }

        ValidateLimit(configuration.RequestBodySizeLimitBytes, "HTTP request body size limit", errors);
        ValidateLimit(configuration.ResponseBodySizeLimitBytes, "HTTP response body size limit", errors);
        ValidateDictionary(configuration.Query, "HTTP query", errors);
        ValidateDictionary(configuration.Headers, "HTTP header", errors);
        ValidateAuth(configuration.Auth, errors);

        return errors;
    }

    private static void ValidateLimit(long? value, string name, List<OperationError> errors)
    {
        if (value is <= 0)
        {
            errors.Add(InvalidConfiguration($"{name} must be greater than zero."));
        }
    }

    private static void ValidateDictionary(
        IReadOnlyDictionary<string, string> values,
        string name,
        List<OperationError> errors)
    {
        foreach (var item in values)
        {
            if (string.IsNullOrWhiteSpace(item.Key))
            {
                errors.Add(InvalidConfiguration($"{name} key is required."));
            }

            if (item.Value is null)
            {
                errors.Add(InvalidConfiguration($"{name} value for '{item.Key}' is required."));
            }
        }
    }

    private static void ValidateAuth(HttpAuthConfiguration? auth, List<OperationError> errors)
    {
        if (auth is null || auth.Mode == HttpAuthMode.None)
        {
            return;
        }

        switch (auth.Mode)
        {
            case HttpAuthMode.Bearer:
                RequireSecret(auth.Token, "Bearer token", errors);
                break;

            case HttpAuthMode.Basic:
                RequireSecret(auth.Username, "Basic username", errors);
                RequireSecret(auth.Password, "Basic password", errors);
                break;

            case HttpAuthMode.ApiKeyHeader:
                RequireSecret(auth.Token, "API key token", errors);
                if (string.IsNullOrWhiteSpace(auth.HeaderName))
                {
                    errors.Add(InvalidConfiguration("API key header name is required."));
                }

                break;

            case HttpAuthMode.ApiKeyQuery:
                RequireSecret(auth.Token, "API key token", errors);
                if (string.IsNullOrWhiteSpace(auth.QueryName))
                {
                    errors.Add(InvalidConfiguration("API key query name is required."));
                }

                break;
        }
    }

    private static void RequireSecret(
        SecretReference? reference,
        string name,
        List<OperationError> errors)
    {
        if (reference is null)
        {
            errors.Add(InvalidConfiguration($"{name} secret reference is required."));
        }
    }

    private HttpRequestMessage CreateRequest(
        HttpAdapterConfiguration configuration,
        AdapterExecutionRequest request)
    {
        var resolvedSecrets = request.ResolvedSecrets;
        var uri = BuildUri(configuration, request);
        var httpRequest = new HttpRequestMessage(new HttpMethod(configuration.Method), uri);
        var body = BuildRequestBody(configuration, request);

        if (body is not null)
        {
            var requestBody = body.ToJsonString(AxolotlJson.Options);
            ValidateRequestBodySize(configuration, requestBody);
            httpRequest.Content = new StringContent(requestBody, Encoding.UTF8, "application/json");
        }

        foreach (var header in configuration.Headers)
        {
            var value = templateRenderer.RenderString(
                header.Value,
                request.Payload,
                request.Context,
                resolvedSecrets);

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

        ApplyAuthentication(configuration, httpRequest, resolvedSecrets);

        return httpRequest;
    }

    private JsonNode? BuildRequestBody(
        HttpAdapterConfiguration configuration,
        AdapterExecutionRequest request)
    {
        return configuration.BodyTemplate is null
            ? request.Payload?.DeepClone()
            : templateRenderer.RenderNode(
                configuration.BodyTemplate,
                request.Payload,
                request.Context,
                request.ResolvedSecrets);
    }

    private Uri BuildUri(
        HttpAdapterConfiguration configuration,
        AdapterExecutionRequest request)
    {
        var baseUrl = templateRenderer.RenderString(
            configuration.BaseUrl,
            request.Payload,
            request.Context,
            request.ResolvedSecrets);
        var path = templateRenderer.RenderString(
            configuration.Path,
            request.Payload,
            request.Context,
            request.ResolvedSecrets);

        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri))
        {
            throw new HttpConfigurationException("HTTP base URL could not be resolved to an absolute URI.");
        }

        var builder = new UriBuilder(new Uri(baseUri, path));
        var queryParameters = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var parameter in configuration.Query)
        {
            var key = templateRenderer.RenderString(
                parameter.Key,
                request.Payload,
                request.Context,
                request.ResolvedSecrets);
            var value = templateRenderer.RenderString(
                parameter.Value,
                request.Payload,
                request.Context,
                request.ResolvedSecrets);

            queryParameters[key] = value;
        }

        if (configuration.Auth is
            {
                Mode: HttpAuthMode.ApiKeyQuery,
                Token: not null,
                QueryName: not null
            })
        {
            queryParameters[configuration.Auth.QueryName] = ResolveRequiredSecret(
                configuration.Auth.Token,
                request.ResolvedSecrets,
                "API key token");
        }

        if (queryParameters.Count > 0)
        {
            builder.Query = string.Join("&", queryParameters.Select(parameter =>
                $"{Uri.EscapeDataString(parameter.Key)}={Uri.EscapeDataString(parameter.Value)}"));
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
            case HttpAuthMode.Bearer when configuration.Auth.Token is not null:
                request.Headers.Authorization = new AuthenticationHeaderValue(
                    "Bearer",
                    ResolveRequiredSecret(configuration.Auth.Token, resolvedSecrets, "Bearer token"));
                break;

            case HttpAuthMode.Basic when configuration.Auth.Username is not null &&
                configuration.Auth.Password is not null:
                var username = ResolveRequiredSecret(configuration.Auth.Username, resolvedSecrets, "Basic username");
                var password = ResolveRequiredSecret(configuration.Auth.Password, resolvedSecrets, "Basic password");
                var value = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{username}:{password}"));
                request.Headers.Authorization = new AuthenticationHeaderValue("Basic", value);
                break;

            case HttpAuthMode.ApiKeyHeader when configuration.Auth.Token is not null &&
                configuration.Auth.HeaderName is not null:
                request.Headers.TryAddWithoutValidation(
                    configuration.Auth.HeaderName,
                    ResolveRequiredSecret(configuration.Auth.Token, resolvedSecrets, "API key token"));
                break;
        }
    }

    private static string ResolveRequiredSecret(
        SecretReference reference,
        IReadOnlyDictionary<string, string> resolvedSecrets,
        string name)
    {
        if (resolvedSecrets.TryGetValue(reference.Expression, out var value))
        {
            return value;
        }

        throw new OperationTemplateException($"{name} secret reference '{reference.Expression}' was not resolved.");
    }

    private static async ValueTask<string?> ReadResponseBodyAsync(
        HttpResponseMessage response,
        HttpAdapterConfiguration configuration,
        CancellationToken cancellationToken)
    {
        if (response.Content is null)
        {
            return null;
        }

        var responseText = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        if (configuration.ResponseBodySizeLimitBytes is { } limit &&
            Encoding.UTF8.GetByteCount(responseText) > limit)
        {
            throw new HttpBodySizeLimitExceededException(
                OperationErrorCode.ResponseParsingFailed,
                "HTTP response body exceeded the configured size limit.");
        }

        return string.IsNullOrWhiteSpace(responseText) ? null : responseText;
    }

    private static JsonNode? ParseResponsePayload(string? responseText, string? mediaType)
    {
        if (string.IsNullOrWhiteSpace(responseText))
        {
            return null;
        }

        var trimmed = responseText.TrimStart();
        var looksLikeJson = trimmed.StartsWith('{') || trimmed.StartsWith('[');
        var contentTypeIsJson = mediaType?.Contains("json", StringComparison.OrdinalIgnoreCase) == true;

        return looksLikeJson || contentTypeIsJson
            ? JsonNode.Parse(responseText)
            : JsonValue.Create(responseText);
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

        if (response.Content?.Headers.ContentType is not null)
        {
            metadata["http.response.content_type"] = response.Content.Headers.ContentType.ToString();
        }

        foreach (var header in response.Headers)
        {
            metadata[$"http.response.header.{header.Key}"] = string.Join(",", header.Value);
        }

        if (response.Content is null)
        {
            return metadata;
        }

        foreach (var header in response.Content.Headers)
        {
            metadata[$"http.response.header.{header.Key}"] = string.Join(",", header.Value);
        }

        return metadata;
    }

    private static Dictionary<string, string> CreateUnexpectedStatusMetadata(
        HttpResponseMessage response,
        string? responseText)
    {
        var metadata = new Dictionary<string, string>
        {
            ["http.status_code"] = ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture)
        };

        if (!string.IsNullOrWhiteSpace(responseText))
        {
            metadata["http.response.body"] = responseText;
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
            throw new HttpBodySizeLimitExceededException(
                OperationErrorCode.AdapterExecutionFailed,
                "HTTP request body exceeded the configured size limit.");
        }
    }

    private static bool IsHttpToken(string value)
    {
        return value.Length > 0 && value.All(character =>
            character > 32 &&
            character < 127 &&
            !"()<>@,;:\\\"/[]?={} \t".Contains(character, StringComparison.Ordinal));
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
