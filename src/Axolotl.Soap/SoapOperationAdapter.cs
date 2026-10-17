using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;

namespace Axolotl.Mesh.Soap;

/// <summary>
/// Executes compiled SOAP operations through an <see cref="HttpClient"/>.
/// </summary>
public sealed class SoapOperationAdapter : IAxolotlOperationAdapter
{
    private const string SoapEnvelopePrefix = "soapenv";
    private const string Soap11EnvelopeNamespace = "http://schemas.xmlsoap.org/soap/envelope/";
    private const string Soap12EnvelopeNamespace = "http://www.w3.org/2003/05/soap-envelope";

    private readonly HttpClient httpClient;
    private readonly IOperationTemplateRenderer templateRenderer;

    /// <summary>
    /// Initializes a new instance of the <see cref="SoapOperationAdapter"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client used to send SOAP envelopes.</param>
    /// <param name="templateRenderer">The renderer used to bind operation templates.</param>
    public SoapOperationAdapter(
        HttpClient httpClient,
        IOperationTemplateRenderer templateRenderer)
    {
        this.httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        this.templateRenderer = templateRenderer ?? throw new ArgumentNullException(nameof(templateRenderer));
    }

    /// <inheritdoc />
    public string Kind => SoapAdapterConfiguration.AdapterKind;

    /// <inheritdoc />
    public ValueTask<AdapterValidationResult> ValidateAsync(
        CompiledOperation operation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);

        if (!string.Equals(operation.Kind, Kind, StringComparison.Ordinal))
        {
            return ValueTask.FromResult(AdapterValidationResult.Failure(InvalidConfiguration(
                $"SOAP adapter cannot execute operation kind '{operation.Kind}'.")));
        }

        SoapAdapterConfiguration? configuration;
        try
        {
            configuration = ReadConfiguration(operation);
        }
        catch (JsonException exception)
        {
            return ValueTask.FromResult(AdapterValidationResult.Failure(InvalidConfiguration(
                $"SOAP adapter configuration could not be read: {exception.Message}")));
        }

        if (configuration is null)
        {
            return ValueTask.FromResult(AdapterValidationResult.Failure(InvalidConfiguration(
                "SOAP adapter configuration could not be read.")));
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
            return Failed(InvalidConfiguration("SOAP adapter configuration could not be read."));
        }

        try
        {
            using var soapRequest = CreateRequest(configuration, request);
            var requestDiagnostic = new OperationDiagnostic
            {
                Name = "soap.request",
                Message = "SOAP adapter prepared a request.",
                Metadata = CreateRequestMetadata(soapRequest)
            };

            var stopwatch = Stopwatch.StartNew();
            using var response = await httpClient.SendAsync(
                    soapRequest,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken)
                .ConfigureAwait(false);
            stopwatch.Stop();

            var responseText = await ReadResponseBodyAsync(response, configuration, cancellationToken)
                .ConfigureAwait(false);
            var metadata = CreateResponseMetadata(response, stopwatch.Elapsed);
            var diagnostics = DefaultRedactionService.Instance.RedactDiagnostics(
                new[]
                {
                    requestDiagnostic,
                    new OperationDiagnostic
                    {
                        Name = "soap.response",
                        Message = "SOAP adapter received a response.",
                        Metadata = metadata
                    }
                },
                request.Operation.RedactionPolicy,
                request.ResolvedSecrets);
            var payload = string.IsNullOrWhiteSpace(responseText)
                ? null
                : JsonValue.Create(responseText);
            var status = ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture);
            var fault = TryReadSoapFault(responseText);

            if (fault is not null)
            {
                return new AdapterExecutionResult
                {
                    Succeeded = false,
                    Status = status,
                    Payload = payload,
                    Error = DefaultRedactionService.Instance.RedactError(
                        new OperationError
                        {
                            Code = OperationErrorCode.AdapterExecutionFailed,
                            Message = fault.Reason ?? "SOAP fault returned by adapter.",
                            Retryable = (int)response.StatusCode >= 500,
                            Metadata = CreateFaultMetadata(response, fault)
                        },
                        request.Operation.RedactionPolicy,
                        request.ResolvedSecrets),
                    Diagnostics = diagnostics
                };
            }

            var expectedStatusCodes = configuration.ExpectedStatusCodes.Length == 0
                ? Enumerable.Range(200, 100).ToArray()
                : configuration.ExpectedStatusCodes;

            if (!expectedStatusCodes.Contains((int)response.StatusCode))
            {
                return new AdapterExecutionResult
                {
                    Succeeded = false,
                    Status = status,
                    Payload = payload,
                    Error = DefaultRedactionService.Instance.RedactError(
                        new OperationError
                        {
                            Code = OperationErrorCode.UnexpectedStatusCode,
                            Message = $"SOAP adapter returned unexpected status code {(int)response.StatusCode}.",
                            Retryable = (int)response.StatusCode >= 500,
                            Metadata = CreateUnexpectedStatusMetadata(response, responseText)
                        },
                        request.Operation.RedactionPolicy,
                        request.ResolvedSecrets),
                    Diagnostics = diagnostics
                };
            }

            return new AdapterExecutionResult
            {
                Succeeded = true,
                Status = status,
                Payload = payload,
                Diagnostics = diagnostics
            };
        }
        catch (SoapBodySizeLimitExceededException exception)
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
        catch (SoapConfigurationException exception)
        {
            return Failed(InvalidConfiguration(exception.Message));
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
        catch (XmlException exception)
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

    private static SoapAdapterConfiguration? ReadConfiguration(CompiledOperation operation)
    {
        if (!string.Equals(operation.AdapterConfiguration.Kind, SoapAdapterConfiguration.AdapterKind, StringComparison.Ordinal))
        {
            return null;
        }

        return operation.AdapterConfiguration.Settings.Deserialize<SoapAdapterConfiguration>(AxolotlJson.Options);
    }

    private List<OperationError> ValidateConfiguration(SoapAdapterConfiguration configuration)
    {
        var errors = new List<OperationError>();

        if (!IsSupportedVersion(configuration.Version))
        {
            errors.Add(InvalidConfiguration("SOAP version must be either 1.1 or 1.2."));
        }

        if (string.IsNullOrWhiteSpace(configuration.Endpoint))
        {
            errors.Add(InvalidConfiguration("SOAP endpoint is required."));
        }
        else if (!templateRenderer.ContainsTemplate(configuration.Endpoint) &&
            !Uri.TryCreate(configuration.Endpoint, UriKind.Absolute, out _))
        {
            errors.Add(InvalidConfiguration("SOAP endpoint must be absolute when it is not templated."));
        }

        if (configuration.EnvelopeTemplate is null)
        {
            errors.Add(InvalidConfiguration("SOAP envelope template is required."));
        }
        else if (configuration.EnvelopeTemplate is not JsonObject envelope ||
            !envelope.TryGetPropertyValue("body", out var body) ||
            body is null)
        {
            errors.Add(InvalidConfiguration("SOAP envelope template must include a body object."));
        }

        foreach (var statusCode in configuration.ExpectedStatusCodes)
        {
            if (statusCode is < 100 or > 599)
            {
                errors.Add(InvalidConfiguration($"SOAP expected status code '{statusCode}' is outside the valid range."));
            }
        }

        ValidateLimit(configuration.RequestBodySizeLimitBytes, "SOAP request body size limit", errors);
        ValidateLimit(configuration.ResponseBodySizeLimitBytes, "SOAP response body size limit", errors);
        ValidateDictionary(configuration.Headers, "SOAP header", errors);
        ValidateNamespaces(configuration.Namespaces, errors);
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

    private static void ValidateNamespaces(
        IReadOnlyDictionary<string, string> namespaces,
        List<OperationError> errors)
    {
        foreach (var item in namespaces)
        {
            if (string.IsNullOrWhiteSpace(item.Key))
            {
                errors.Add(InvalidConfiguration("SOAP namespace prefix is required."));
            }

            if (item.Key.Equals(SoapEnvelopePrefix, StringComparison.Ordinal))
            {
                errors.Add(InvalidConfiguration($"SOAP namespace prefix '{SoapEnvelopePrefix}' is reserved."));
            }

            if (string.IsNullOrWhiteSpace(item.Value))
            {
                errors.Add(InvalidConfiguration($"SOAP namespace URI for prefix '{item.Key}' is required."));
            }
        }
    }

    private static void ValidateAuth(SoapAuthConfiguration? auth, List<OperationError> errors)
    {
        if (auth is null || auth.Mode == SoapAuthMode.None)
        {
            return;
        }

        switch (auth.Mode)
        {
            case SoapAuthMode.Bearer:
                RequireSecret(auth.Token, "Bearer token", errors);
                break;

            case SoapAuthMode.Basic:
                RequireSecret(auth.Username, "Basic username", errors);
                RequireSecret(auth.Password, "Basic password", errors);
                break;

            case SoapAuthMode.ApiKeyHeader:
                RequireSecret(auth.Token, "API key token", errors);
                if (string.IsNullOrWhiteSpace(auth.HeaderName))
                {
                    errors.Add(InvalidConfiguration("API key header name is required."));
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
        SoapAdapterConfiguration configuration,
        AdapterExecutionRequest request)
    {
        var endpoint = templateRenderer.RenderString(
            configuration.Endpoint,
            request.Payload,
            request.Context,
            request.ResolvedSecrets);
        var action = string.IsNullOrWhiteSpace(configuration.Action)
            ? null
            : templateRenderer.RenderString(
                configuration.Action,
                request.Payload,
                request.Context,
                request.ResolvedSecrets);

        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri))
        {
            throw new SoapConfigurationException("SOAP endpoint could not be resolved to an absolute URI.");
        }

        var envelope = BuildEnvelope(configuration, request);
        ValidateRequestBodySize(configuration, envelope);

        var soapRequest = new HttpRequestMessage(HttpMethod.Post, uri)
        {
            Content = new StringContent(envelope, Encoding.UTF8)
        };
        soapRequest.Content.Headers.ContentType = CreateContentType(configuration.Version, action);

        if (string.Equals(configuration.Version, SoapProtocolVersions.Soap11, StringComparison.Ordinal) &&
            !string.IsNullOrWhiteSpace(action))
        {
            soapRequest.Headers.TryAddWithoutValidation("SOAPAction", QuoteAction(action));
        }

        foreach (var header in configuration.Headers)
        {
            var value = templateRenderer.RenderString(
                header.Value,
                request.Payload,
                request.Context,
                request.ResolvedSecrets);

            if (header.Key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase))
            {
                soapRequest.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(value);
                continue;
            }

            if (!soapRequest.Headers.TryAddWithoutValidation(header.Key, value))
            {
                soapRequest.Content.Headers.TryAddWithoutValidation(header.Key, value);
            }
        }

        ApplyAuthentication(configuration, soapRequest, request.ResolvedSecrets);

        return soapRequest;
    }

    private string BuildEnvelope(
        SoapAdapterConfiguration configuration,
        AdapterExecutionRequest request)
    {
        var renderedTemplate = templateRenderer.RenderNode(
            configuration.EnvelopeTemplate,
            request.Payload,
            request.Context,
            request.ResolvedSecrets);

        if (renderedTemplate is not JsonObject envelope ||
            !envelope.TryGetPropertyValue("body", out var body) ||
            body is null)
        {
            throw new SoapConfigurationException("SOAP envelope template must render a body object.");
        }

        envelope.TryGetPropertyValue("header", out var header);

        var builder = new StringBuilder();
        using var writer = XmlWriter.Create(builder, new XmlWriterSettings
        {
            Async = false,
            Encoding = Encoding.UTF8,
            OmitXmlDeclaration = true,
            Indent = false
        });
        var envelopeNamespace = GetEnvelopeNamespace(configuration.Version);

        writer.WriteStartElement(SoapEnvelopePrefix, "Envelope", envelopeNamespace);
        foreach (var xmlNamespace in configuration.Namespaces)
        {
            writer.WriteAttributeString("xmlns", xmlNamespace.Key, null, xmlNamespace.Value);
        }

        if (header is not null)
        {
            writer.WriteStartElement(SoapEnvelopePrefix, "Header", envelopeNamespace);
            WriteXmlNode(writer, header, configuration.Namespaces);
            writer.WriteEndElement();
        }

        writer.WriteStartElement(SoapEnvelopePrefix, "Body", envelopeNamespace);
        WriteXmlNode(writer, body, configuration.Namespaces);
        writer.WriteEndElement();
        writer.WriteEndElement();
        writer.Flush();

        return builder.ToString();
    }

    private static void WriteXmlNode(
        XmlWriter writer,
        JsonNode node,
        IReadOnlyDictionary<string, string> namespaces)
    {
        if (node is not JsonObject jsonObject)
        {
            throw new SoapConfigurationException("SOAP header and body templates must render XML element objects.");
        }

        foreach (var property in jsonObject)
        {
            WriteElement(writer, property.Key, property.Value, namespaces);
        }
    }

    private static void WriteElement(
        XmlWriter writer,
        string name,
        JsonNode? node,
        IReadOnlyDictionary<string, string> namespaces)
    {
        if (node is JsonArray array)
        {
            foreach (var item in array)
            {
                WriteElement(writer, name, item, namespaces);
            }

            return;
        }

        WriteStartElement(writer, name, namespaces);
        switch (node)
        {
            case JsonObject jsonObject:
                foreach (var property in jsonObject)
                {
                    WriteElement(writer, property.Key, property.Value, namespaces);
                }

                break;

            case JsonValue jsonValue:
                writer.WriteString(ToXmlText(jsonValue));
                break;
        }

        writer.WriteEndElement();
    }

    private static void WriteStartElement(
        XmlWriter writer,
        string name,
        IReadOnlyDictionary<string, string> namespaces)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new SoapConfigurationException("SOAP XML element name is required.");
        }

        var separator = name.IndexOf(':', StringComparison.Ordinal);
        if (separator < 0)
        {
            writer.WriteStartElement(name);
            return;
        }

        var prefix = name[..separator];
        var localName = name[(separator + 1)..];
        if (string.IsNullOrWhiteSpace(prefix) || string.IsNullOrWhiteSpace(localName))
        {
            throw new SoapConfigurationException($"SOAP XML element name '{name}' is invalid.");
        }

        if (!namespaces.TryGetValue(prefix, out var namespaceUri))
        {
            throw new SoapConfigurationException($"SOAP XML element prefix '{prefix}' does not have a namespace.");
        }

        writer.WriteStartElement(prefix, localName, namespaceUri);
    }

    private static string ToXmlText(JsonValue value)
    {
        if (value.TryGetValue<string>(out var stringValue))
        {
            return stringValue;
        }

        if (value.TryGetValue<bool>(out var boolValue))
        {
            return boolValue ? "true" : "false";
        }

        if (value.TryGetValue<int>(out var intValue))
        {
            return intValue.ToString(CultureInfo.InvariantCulture);
        }

        if (value.TryGetValue<long>(out var longValue))
        {
            return longValue.ToString(CultureInfo.InvariantCulture);
        }

        if (value.TryGetValue<decimal>(out var decimalValue))
        {
            return decimalValue.ToString(CultureInfo.InvariantCulture);
        }

        if (value.TryGetValue<double>(out var doubleValue))
        {
            return doubleValue.ToString(CultureInfo.InvariantCulture);
        }

        return value.ToJsonString(AxolotlJson.Options);
    }

    private static MediaTypeHeaderValue CreateContentType(string version, string? action)
    {
        if (string.Equals(version, SoapProtocolVersions.Soap12, StringComparison.Ordinal))
        {
            var value = string.IsNullOrWhiteSpace(action)
                ? "application/soap+xml; charset=utf-8"
                : $"application/soap+xml; charset=utf-8; action=\"{action}\"";
            return MediaTypeHeaderValue.Parse(value);
        }

        return MediaTypeHeaderValue.Parse("text/xml; charset=utf-8");
    }

    private static void ApplyAuthentication(
        SoapAdapterConfiguration configuration,
        HttpRequestMessage request,
        IReadOnlyDictionary<string, string> resolvedSecrets)
    {
        if (configuration.Auth is null || configuration.Auth.Mode == SoapAuthMode.None)
        {
            return;
        }

        switch (configuration.Auth.Mode)
        {
            case SoapAuthMode.Bearer when configuration.Auth.Token is not null:
                request.Headers.Authorization = new AuthenticationHeaderValue(
                    "Bearer",
                    ResolveRequiredSecret(configuration.Auth.Token, resolvedSecrets, "Bearer token"));
                break;

            case SoapAuthMode.Basic when configuration.Auth.Username is not null &&
                configuration.Auth.Password is not null:
                var username = ResolveRequiredSecret(configuration.Auth.Username, resolvedSecrets, "Basic username");
                var password = ResolveRequiredSecret(configuration.Auth.Password, resolvedSecrets, "Basic password");
                var value = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{username}:{password}"));
                request.Headers.Authorization = new AuthenticationHeaderValue("Basic", value);
                break;

            case SoapAuthMode.ApiKeyHeader when configuration.Auth.Token is not null &&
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
        SoapAdapterConfiguration configuration,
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
            throw new SoapBodySizeLimitExceededException(
                OperationErrorCode.ResponseParsingFailed,
                "SOAP response body exceeded the configured size limit.");
        }

        return string.IsNullOrWhiteSpace(responseText) ? null : responseText;
    }

    private static SoapFault? TryReadSoapFault(string? responseText)
    {
        if (string.IsNullOrWhiteSpace(responseText))
        {
            return null;
        }

        try
        {
            var document = XDocument.Parse(responseText);
            var fault = document.Descendants().FirstOrDefault(element =>
                element.Name.LocalName.Equals("Fault", StringComparison.Ordinal));
            if (fault is null)
            {
                return null;
            }

            var code = fault
                .Elements()
                .FirstOrDefault(element => element.Name.LocalName.Equals("faultcode", StringComparison.Ordinal))
                ?.Value
                ?? fault
                    .Descendants()
                    .FirstOrDefault(element => element.Name.LocalName.Equals("Value", StringComparison.Ordinal))
                    ?.Value;
            var reason = fault
                .Elements()
                .FirstOrDefault(element => element.Name.LocalName.Equals("faultstring", StringComparison.Ordinal))
                ?.Value
                ?? fault
                    .Descendants()
                    .FirstOrDefault(element => element.Name.LocalName.Equals("Text", StringComparison.Ordinal))
                    ?.Value
                ?? "SOAP fault returned by adapter.";

            return new SoapFault(code, reason);
        }
        catch (XmlException)
        {
            return null;
        }
    }

    private static Dictionary<string, string> CreateResponseMetadata(
        HttpResponseMessage response,
        TimeSpan elapsed)
    {
        var metadata = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["soap.status_code"] = ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture),
            ["soap.elapsed_ms"] = elapsed.TotalMilliseconds.ToString("0.###", CultureInfo.InvariantCulture)
        };

        if (response.Content?.Headers.ContentType is not null)
        {
            metadata["soap.response.content_type"] = response.Content.Headers.ContentType.ToString();
        }

        foreach (var header in response.Headers)
        {
            metadata[$"soap.response.header.{header.Key}"] = string.Join(",", header.Value);
        }

        if (response.Content is null)
        {
            return metadata;
        }

        foreach (var header in response.Content.Headers)
        {
            metadata[$"soap.response.header.{header.Key}"] = string.Join(",", header.Value);
        }

        return metadata;
    }

    private static Dictionary<string, string> CreateRequestMetadata(HttpRequestMessage request)
    {
        var metadata = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["soap.method"] = request.Method.Method,
            ["soap.url"] = request.RequestUri?.ToString() ?? string.Empty
        };

        foreach (var header in request.Headers)
        {
            metadata[$"soap.request.header.{header.Key}"] = string.Join(",", header.Value);
        }

        if (request.Content is not null)
        {
            foreach (var header in request.Content.Headers)
            {
                metadata[$"soap.request.header.{header.Key}"] = string.Join(",", header.Value);
            }
        }

        return metadata;
    }

    private static Dictionary<string, string> CreateFaultMetadata(
        HttpResponseMessage response,
        SoapFault fault)
    {
        var metadata = new Dictionary<string, string>
        {
            ["soap.status_code"] = ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture)
        };

        if (!string.IsNullOrWhiteSpace(fault.Code))
        {
            metadata["soap.fault.code"] = fault.Code;
        }

        if (!string.IsNullOrWhiteSpace(fault.Reason))
        {
            metadata["soap.fault.reason"] = fault.Reason;
        }

        return metadata;
    }

    private static Dictionary<string, string> CreateUnexpectedStatusMetadata(
        HttpResponseMessage response,
        string? responseText)
    {
        var metadata = new Dictionary<string, string>
        {
            ["soap.status_code"] = ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture)
        };

        if (!string.IsNullOrWhiteSpace(responseText))
        {
            metadata["soap.response.body"] = responseText;
        }

        return metadata;
    }

    private static void ValidateRequestBodySize(SoapAdapterConfiguration configuration, string requestBody)
    {
        if (configuration.RequestBodySizeLimitBytes is { } limit &&
            Encoding.UTF8.GetByteCount(requestBody) > limit)
        {
            throw new SoapBodySizeLimitExceededException(
                OperationErrorCode.AdapterExecutionFailed,
                "SOAP request body exceeded the configured size limit.");
        }
    }

    private static bool IsSupportedVersion(string version)
    {
        return string.Equals(version, SoapProtocolVersions.Soap11, StringComparison.Ordinal) ||
            string.Equals(version, SoapProtocolVersions.Soap12, StringComparison.Ordinal);
    }

    private static string GetEnvelopeNamespace(string version)
    {
        return string.Equals(version, SoapProtocolVersions.Soap12, StringComparison.Ordinal)
            ? Soap12EnvelopeNamespace
            : Soap11EnvelopeNamespace;
    }

    private static string QuoteAction(string action)
    {
        return action.StartsWith("\"", StringComparison.Ordinal) ? action : $"\"{action}\"";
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

    private sealed record SoapFault(string? Code, string? Reason);
}
