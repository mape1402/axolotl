using System.Text.Json;
using System.Text.Json.Nodes;
using Axolotl.Mesh;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Axolotl.Mesh.Integration.Tests;

/// <summary>
/// Verifies edge behavior in core utility implementations.
/// </summary>
[TestClass]
public sealed class CoreBoundaryCoverageTests
{
    /// <summary>
    /// Verifies serialization, checksums, secret resolution, retry policies, and request binding guards.
    /// </summary>
    [TestMethod]
    public async Task CoreUtilitiesHandleBoundaryValues()
    {
        var serializer = new DefaultOperationPayloadSerializer();
        var sourceNode = new JsonObject { ["value"] = "source" };
        var serializedNode = serializer.SerializeInput<JsonNode>(sourceNode);
        sourceNode["value"] = "changed";
        Assert.AreEqual("source", serializedNode?["value"]?.GetValue<string>());
        Assert.IsNull(serializer.SerializeInput<object?>(null));

        var stringMetadata = serializer.SerializeMetadata(new Dictionary<string, string>
        {
            ["name"] = "Ada"
        });
        var objectMetadata = serializer.SerializeMetadata(new Dictionary<string, object?>
        {
            ["number"] = 7,
            ["false"] = false,
            ["missing"] = null
        });
        var scalarMetadata = serializer.SerializeMetadata(7);
        Assert.AreEqual("Ada", stringMetadata["name"]);
        Assert.AreEqual("7", objectMetadata["number"]);
        Assert.AreEqual("False", objectMetadata["false"]);
        Assert.AreEqual(0, scalarMetadata.Count);
        Assert.AreEqual("false", serializer.SerializeMetadata(new { Enabled = false })["enabled"]);
        Assert.AreEqual("[1,2]", serializer.SerializeMetadata(new { Values = new[] { 1, 2 } })["values"]);

        var outputNode = new JsonObject { ["name"] = "Ada" };
        var copiedOutput = serializer.DeserializeOutput<JsonNode>(outputNode);
        outputNode["name"] = "changed";
        Assert.AreEqual("Ada", copiedOutput?["name"]?.GetValue<string>());
        Assert.IsNull(serializer.DeserializeOutput<string>(null));

        Assert.AreNotEqual(
            OperationChecksum.Compute<object?>(null),
            OperationChecksum.Compute(new JsonObject()));
        Assert.IsTrue(OperationChecksum.Compute(new JsonObject
        {
            ["nullable"] = null,
            ["values"] = new JsonArray(null, 7)
        }).StartsWith("sha256:", StringComparison.Ordinal));

        var compiler = new DefaultOperationCompiler();
        var compiled = compiler.Compile(new OperationVersion
        {
            OperationKey = "core.boundary",
            Version = "1.0.0",
            Kind = "test",
            AdapterConfiguration = new AdapterConfiguration
            {
                Kind = "test",
                Settings = new JsonObject
                {
                    ["nullable"] = null,
                    ["values"] = new JsonArray(null, "${env.VALUE}")
                }
            }
        });
        Assert.IsTrue(compiled.Succeeded);
        Assert.AreEqual("${env.VALUE}", compiled.Operation?.RequiredSecrets.Single().Expression);

        var dictionaryResolver = new DictionarySecretResolver(new Dictionary<string, string>
        {
            ["${env.PRESENT}"] = "present"
        });
        Assert.AreEqual("present", await dictionaryResolver.ResolveAsync(
            SecretReference.Parse("${env.PRESENT}"),
            new OperationExecutionContext(),
            CancellationToken.None));
        Assert.IsNull(await dictionaryResolver.ResolveAsync(
            SecretReference.Parse("${env.MISSING}"),
            new OperationExecutionContext(),
            CancellationToken.None));

        var delays = DefaultRetryDelayStrategy.Instance;
        Assert.AreEqual(TimeSpan.Zero, delays.GetDelay(new RetryPolicy
        {
            Strategy = (RetryBackoffStrategy)999,
            InitialDelayMs = 7
        }, 1));

        Assert.ThrowsException<ArgumentException>(() => new AxolotlOperationAttribute(" "));
    }

    /// <summary>
    /// Verifies redaction and template rendering handle unmatched paths, null values, and scalar forms.
    /// </summary>
    [TestMethod]
    public void RedactionAndTemplatesHandleBoundaryValues()
    {
        var secrets = new Dictionary<string, string>
        {
            ["${secret.vault.token}"] = "top-secret"
        };
        var policy = new RedactionPolicy
        {
            Headers = ["Authorization"],
            BodyPaths =
            [
                "not-a-path",
                "$.",
                "$.missing.value",
                "$.nested.empty.value",
                "$.nested.array.value",
                "$.token"
            ]
        };
        var service = DefaultRedactionService.Instance;
        var payload = new JsonObject
        {
            ["token"] = "top-secret",
            ["secretOnly"] = "top-secret",
            ["plain"] = "plain",
            ["nested"] = new JsonObject
            {
                ["empty"] = null,
                ["array"] = new JsonArray(null, 7)
            }
        };
        var redactedPayload = service.RedactPayload(payload, policy, secrets);
        var redactedScalar = service.RedactPayload(JsonValue.Create(7), policy, secrets);
        var redactedSecretScalar = service.RedactPayload(JsonValue.Create("top-secret"), policy, secrets);
        Assert.AreEqual("[REDACTED]", redactedPayload?["token"]?.GetValue<string>());
        Assert.AreEqual("[REDACTED]", redactedPayload?["secretOnly"]?.GetValue<string>());
        Assert.AreEqual(7, redactedScalar?.GetValue<int>());
        Assert.AreEqual("[REDACTED]", redactedSecretScalar?.GetValue<string>());
        Assert.IsNull(service.RedactPayload(null, policy, secrets));

        var headers = service.RedactHeaders(new Dictionary<string, string>
        {
            ["Authorization"] = "visible",
            ["Other"] = "top-secret",
            ["Null"] = null!
        }, policy, secrets);
        Assert.AreEqual("[REDACTED]", headers["Authorization"]);
        Assert.AreEqual("[REDACTED]", headers["Other"]);
        Assert.AreEqual(string.Empty, headers["Null"]);

        var redactedError = service.RedactError(new OperationError
        {
            Code = OperationErrorCode.AdapterExecutionFailed,
            Message = null!,
            Metadata = new Dictionary<string, string>
            {
                ["Authorization"] = "visible",
                ["suffix.Authorization"] = "visible",
                ["http.header.Authorization"] = "visible",
                ["Other"] = "top-secret",
                ["Null"] = null!
            }
        }, policy, secrets);
        Assert.AreEqual(string.Empty, redactedError.Message);
        Assert.IsTrue(redactedError.Metadata
            .Where(item => item.Key != "Null")
            .All(item => item.Value == "[REDACTED]"));
        Assert.AreEqual(string.Empty, redactedError.Metadata["Null"]);

        var renderer = new DefaultOperationTemplateRenderer();
        var input = new JsonObject
        {
            ["number"] = 7,
            ["false"] = false,
            ["object"] = new JsonObject { ["name"] = "Ada" },
            ["items"] = new JsonArray("first")
        };
        var context = new OperationExecutionContext();
        Assert.AreEqual("number-7", renderer.RenderString("number-${input.number}", input, context, secrets));
        Assert.AreEqual("false", renderer.RenderString("${input.false}", input, context, secrets));
        Assert.AreEqual("{\"name\":\"Ada\"}", renderer.RenderString("${input.object}", input, context, secrets));
        Assert.ThrowsException<OperationTemplateException>(() => renderer.RenderString("${input.items.2}", input, context, secrets));
        Assert.ThrowsException<OperationTemplateException>(() => renderer.RenderString("${input.items.-1}", input, context, secrets));
        Assert.ThrowsException<OperationTemplateException>(() => renderer.RenderString("${context.correlationId}", input, context, secrets));
    }

    /// <summary>
    /// Verifies JSON secret references reject malformed object payloads.
    /// </summary>
    [TestMethod]
    public void SecretReferenceJsonRejectsMalformedObjectValues()
    {
        Assert.ThrowsException<JsonException>(() => JsonSerializer.Deserialize<SecretReference>(
            "{\"expression\":null}",
            AxolotlJson.Options));
        Assert.ThrowsException<JsonException>(() => JsonSerializer.Deserialize<SecretReference>(
            "{\"expression\":7}",
            AxolotlJson.Options));
    }
}
