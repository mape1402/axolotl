using System.Text.Json.Nodes;

namespace Axolotl.Mesh;

/// <summary>
/// Redacts diagnostics, metadata, headers, text, and payloads before values leave the library.
/// </summary>
public interface IRedactionService
{
    /// <summary>
    /// Redacts diagnostic entries.
    /// </summary>
    /// <param name="diagnostics">The diagnostics to redact.</param>
    /// <param name="policy">The redaction policy.</param>
    /// <param name="resolvedSecrets">Resolved secret values keyed by reference expression.</param>
    /// <returns>The redacted diagnostics.</returns>
    OperationDiagnostic[] RedactDiagnostics(
        IEnumerable<OperationDiagnostic> diagnostics,
        RedactionPolicy policy,
        IReadOnlyDictionary<string, string> resolvedSecrets);

    /// <summary>
    /// Redacts an operation error.
    /// </summary>
    /// <param name="error">The error to redact.</param>
    /// <param name="policy">The redaction policy.</param>
    /// <param name="resolvedSecrets">Resolved secret values keyed by reference expression.</param>
    /// <returns>The redacted operation error.</returns>
    OperationError RedactError(
        OperationError error,
        RedactionPolicy policy,
        IReadOnlyDictionary<string, string> resolvedSecrets);

    /// <summary>
    /// Redacts a JSON payload.
    /// </summary>
    /// <param name="payload">The payload to redact.</param>
    /// <param name="policy">The redaction policy.</param>
    /// <param name="resolvedSecrets">Resolved secret values keyed by reference expression.</param>
    /// <returns>The redacted payload.</returns>
    JsonNode? RedactPayload(
        JsonNode? payload,
        RedactionPolicy policy,
        IReadOnlyDictionary<string, string> resolvedSecrets);

    /// <summary>
    /// Redacts header values.
    /// </summary>
    /// <param name="headers">The headers to redact.</param>
    /// <param name="policy">The redaction policy.</param>
    /// <param name="resolvedSecrets">Resolved secret values keyed by reference expression.</param>
    /// <returns>The redacted headers.</returns>
    Dictionary<string, string> RedactHeaders(
        IReadOnlyDictionary<string, string> headers,
        RedactionPolicy policy,
        IReadOnlyDictionary<string, string> resolvedSecrets);

    /// <summary>
    /// Redacts secret values from text.
    /// </summary>
    /// <param name="value">The text to redact.</param>
    /// <param name="resolvedSecrets">Resolved secret values keyed by reference expression.</param>
    /// <returns>The redacted text.</returns>
    string? RedactText(string? value, IReadOnlyDictionary<string, string> resolvedSecrets);
}
