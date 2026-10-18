using Axolotl.Mesh;
using Axolotl.Mesh.Yaml;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Axolotl.Mesh.Integration.Tests;

/// <summary>
/// Verifies YAML operation authoring semantics beyond the basic sample documents.
/// </summary>
[TestClass]
public sealed class YamlLoaderCoverageTests
{
    /// <summary>
    /// Verifies YAML parser and universal field failures are returned as structured errors.
    /// </summary>
    [TestMethod]
    public void YamlLoaderReturnsStructuredFailuresForInvalidDocuments()
    {
        var loader = new OperationYamlLoader();

        var empty = loader.Load(" ");
        Assert.IsFalse(empty.Succeeded);
        Assert.AreEqual("YAML content is required.", empty.Errors.Single().Message);

        var missing = loader.Load("adapter: {}\n");
        Assert.IsFalse(missing.Succeeded);
        Assert.AreEqual(3, missing.Errors.Length);

        var malformed = loader.Load("key: [\n");
        Assert.IsFalse(malformed.Succeeded);
        Assert.AreEqual(OperationErrorCode.AdapterConfigurationInvalid, malformed.Errors.Single().Code);
        Assert.IsTrue(malformed.Errors.Single().Metadata.ContainsKey("exception.type"));

        var scalarAdapter = loader.Load("""
            key: sample
            version: 1.0.0
            kind: custom
            adapter: scalar
            """);
        Assert.IsFalse(scalarAdapter.Succeeded);

        Assert.ThrowsException<ArgumentNullException>(() => OperationYamlLoadResult.Success(null!));
        Assert.IsFalse(OperationYamlLoadResult.Failure(new OperationError
        {
            Code = OperationErrorCode.AdapterConfigurationInvalid,
            Message = "Failed"
        }).Succeeded);
    }

    /// <summary>
    /// Verifies complex YAML documents preserve authoring details as adapter-neutral core models.
    /// </summary>
    [TestMethod]
    public void YamlLoaderConvertsContractsMappingsValidationsAndPolicies()
    {
        var yaml = """
            key: custom.operation
            version: 2.1.0
            kind: custom
            input:
              schema: custom.input.v1
              validation: custom.input.validation
              snapshot:
                type: object
            output:
              schema: custom.output.v1
              validation:
                id: custom.output.validation
                provider: buttermorph
                version: 1.0.0
                dsl:
                  required: true
            mapping:
              request: custom.request.mapping
              response:
                id: custom.response.mapping
                provider: buttermorph
                version: 1.0.0
                dsl:
                  target: value
            adapter:
              value: 7
              nested:
                enabled: true
            execution:
              timeoutMs: 123
              retry:
                attempts: 3
                strategy: exponential
                initialDelayMs: 4
                maxDelayMs: 8
                jitterRatio: 0.25
            redaction:
              headers: [Authorization]
              bodyPaths: [$.token]
            """;

        var result = new OperationYamlLoader().Load(yaml);

        Assert.IsTrue(result.Succeeded);
        Assert.IsNotNull(result.OperationVersion);
        var operation = result.OperationVersion;
        Assert.AreEqual(OperationVersionStatus.Ready, operation.Status);
        Assert.AreEqual("custom.input.v1", operation.InputContract?.Id);
        Assert.AreEqual("object", operation.InputContract?.Snapshot?["type"]?.GetValue<string>());
        Assert.AreEqual("custom.output.v1", operation.OutputContract?.Id);
        Assert.AreEqual("custom.request.mapping", operation.RequestMapping?.Id);
        Assert.AreEqual("buttermorph", operation.ResponseMapping?.Provider);
        Assert.AreEqual("custom.response.mapping", operation.ResponseMapping?.Id);
        Assert.AreEqual(2, operation.Validations.Length);
        Assert.AreEqual("Input", operation.Validations[0].Target);
        Assert.AreEqual("default", operation.Validations[0].Provider);
        Assert.AreEqual("Output", operation.Validations[1].Target);
        Assert.AreEqual("buttermorph", operation.Validations[1].Provider);
        Assert.AreEqual(123, operation.ExecutionPolicy.TimeoutMs);
        Assert.AreEqual(RetryBackoffStrategy.Exponential, operation.ExecutionPolicy.Retry.Strategy);
        Assert.AreEqual(3, operation.ExecutionPolicy.Retry.Attempts);
        Assert.AreEqual("7", operation.AdapterConfiguration.Settings["value"]?.GetValue<string>());
        Assert.AreEqual("true", operation.AdapterConfiguration.Settings["nested"]?["enabled"]?.GetValue<string>());
        CollectionAssert.AreEqual(new[] { "Authorization" }, operation.RedactionPolicy.Headers);
        CollectionAssert.AreEqual(new[] { "$.token" }, operation.RedactionPolicy.BodyPaths);
    }

    /// <summary>
    /// Verifies optional authoring values keep their defaults and retry parsing is case-insensitive and safe.
    /// </summary>
    [TestMethod]
    public void YamlLoaderAppliesOptionalDefaultsAndRetryStrategyFallbacks()
    {
        foreach (var strategy in new[] { "fixed", "LINEAR", "unknown", string.Empty })
        {
            var retry = string.IsNullOrEmpty(strategy)
                ? "retry:\n    attempts: 1"
                : $"retry:\n    attempts: 1\n    strategy: {strategy}";
            var result = new OperationYamlLoader().Load($$"""
                key: optional.operation
                version: 1.0.0
                kind: custom
                adapter: {}
                execution:
                  {{retry}}
                """);

            Assert.IsTrue(result.Succeeded);
            var expected = strategy.ToLowerInvariant() switch
            {
                "fixed" => RetryBackoffStrategy.Fixed,
                "linear" => RetryBackoffStrategy.Linear,
                _ => RetryBackoffStrategy.None
            };
            Assert.AreEqual(expected, result.OperationVersion?.ExecutionPolicy.Retry.Strategy);
        }

        var defaults = new OperationYamlLoader().Load("""
            key: defaults.operation
            version: 1.0.0
            kind: custom
            adapter: {}
            """);
        Assert.IsTrue(defaults.Succeeded);
        Assert.IsNull(defaults.OperationVersion?.InputContract);
        Assert.IsNull(defaults.OperationVersion?.OutputContract);
        Assert.IsNull(defaults.OperationVersion?.RequestMapping);
        Assert.IsNull(defaults.OperationVersion?.ResponseMapping);
        Assert.AreEqual(0, defaults.OperationVersion?.Validations.Length);
        Assert.AreEqual(RetryBackoffStrategy.None, defaults.OperationVersion?.ExecutionPolicy.Retry.Strategy);
        Assert.AreEqual(0, defaults.OperationVersion?.RedactionPolicy.Headers.Length);
    }
}
