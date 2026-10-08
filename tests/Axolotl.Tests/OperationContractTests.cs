using System.Text.Json;
using System.Text.Json.Nodes;
using Axolotl.Mesh;
using Axolotl.Mesh.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Axolotl.Tests;

/// <summary>
/// Verifies the Iteration 0 contract surface.
/// </summary>
[TestClass]
public sealed class OperationContractTests
{
    /// <summary>
    /// Verifies that an operation version can compile into an immutable operation.
    /// </summary>
    [TestMethod]
    public void OperationVersionCanCompileIntoImmutableOperation()
    {
        var version = CreateCustomerOperation();

        var result = new DefaultOperationCompiler().Compile(version);

        Assert.IsTrue(result.Succeeded);
        Assert.IsNotNull(result.Operation);
        Assert.AreEqual("customers.create", result.Operation.OperationKey);
        Assert.AreEqual("1.0.0", result.Operation.Version);
        Assert.AreEqual("http", result.Operation.Kind);
        Assert.IsTrue(result.Operation.Checksum.StartsWith("sha256:", StringComparison.Ordinal));
        CollectionAssert.Contains(result.Operation.RequiredCapabilities, "http");
        Assert.IsTrue(result.Operation.RequiredSecrets.Any(reference => reference.Expression == "${secret.crm.baseUrl}"));
        Assert.IsTrue(result.Operation.RequiredSecrets.Any(reference => reference.Expression == "${secret.crm.accessToken}"));
        CollectionAssert.AreEqual(new[] { "Authorization" }, result.Operation.RedactionPolicy.Headers);
        CollectionAssert.AreEqual(new[] { "$.password", "$.token" }, result.Operation.RedactionPolicy.BodyPaths);
    }

    /// <summary>
    /// Verifies that operation compilation produces a deterministic checksum.
    /// </summary>
    [TestMethod]
    public void CompilationChecksumIsDeterministic()
    {
        var compiler = new DefaultOperationCompiler();
        var first = compiler.Compile(CreateCustomerOperation()).Operation;
        var second = compiler.Compile(CreateCustomerOperation()).Operation;

        Assert.IsNotNull(first);
        Assert.IsNotNull(second);
        Assert.AreEqual(first.Checksum, second.Checksum);
    }

    /// <summary>
    /// Verifies supported secret reference expression parsing.
    /// </summary>
    [TestMethod]
    public void SecretReferencesParseSupportedExpressions()
    {
        var secret = SecretReference.Parse("${secret.crm.accessToken}");
        var environment = SecretReference.Parse("${env.CRM_TOKEN}");
        var configuration = SecretReference.Parse("${config:crm:baseUrl}");
        var embedded = SecretReference.Extract("Bearer ${secret.crm.accessToken}");

        Assert.AreEqual(SecretReferenceKind.Secret, secret.Kind);
        Assert.AreEqual("crm", secret.Provider);
        Assert.AreEqual("accessToken", secret.Key);

        Assert.AreEqual(SecretReferenceKind.Environment, environment.Kind);
        Assert.AreEqual("CRM_TOKEN", environment.Key);

        Assert.AreEqual(SecretReferenceKind.Configuration, configuration.Kind);
        Assert.AreEqual("crm:baseUrl", configuration.Key);

        Assert.AreEqual(1, embedded.Count);
        Assert.AreEqual("${secret.crm.accessToken}", embedded[0].Expression);
    }

    /// <summary>
    /// Verifies that core models can serialize without external infrastructure.
    /// </summary>
    [TestMethod]
    public void ModelsSerializeWithoutInfrastructure()
    {
        var definition = new OperationDefinition
        {
            Key = "customers.create",
            Name = "Create customer",
            Kind = "http",
            CurrentVersion = "1.0.0",
            Tags = ["crm", "customers"]
        };

        var json = JsonSerializer.Serialize(definition);

        Assert.IsTrue(json.Contains("customers.create", StringComparison.Ordinal));
        Assert.IsTrue(json.Contains("Create customer", StringComparison.Ordinal));
        Assert.IsTrue(json.Contains("crm", StringComparison.Ordinal));
    }

    /// <summary>
    /// Verifies that HTTP configuration remains isolated inside adapter configuration.
    /// </summary>
    [TestMethod]
    public void HttpConfigurationRemainsAdapterSpecific()
    {
        var http = CreateCustomerHttpConfiguration();
        var adapter = http.ToAdapterConfiguration();

        Assert.AreEqual("http", adapter.Kind);
        CollectionAssert.Contains(adapter.RequiredCapabilities, "http");
        Assert.AreEqual("POST", adapter.Settings["method"]?.GetValue<string>());
        Assert.AreEqual("${secret.crm.baseUrl}", adapter.Settings["baseUrl"]?.GetValue<string>());
        Assert.AreEqual("/customers", adapter.Settings["path"]?.GetValue<string>());
    }

    /// <summary>
    /// Verifies that the YAML sample contains the expected contract fields.
    /// </summary>
    [TestMethod]
    public void YamlSampleContainsExpectedContractShape()
    {
        var sample = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "samples", "customers.create.yaml"));

        Assert.IsTrue(sample.Contains("key: customers.create", StringComparison.Ordinal));
        Assert.IsTrue(sample.Contains("version: 1.0.0", StringComparison.Ordinal));
        Assert.IsTrue(sample.Contains("kind: http", StringComparison.Ordinal));
        Assert.IsTrue(sample.Contains("baseUrl: ${secret.crm.baseUrl}", StringComparison.Ordinal));
        Assert.IsTrue(sample.Contains("path: /customers/${input.id}", StringComparison.Ordinal));
        Assert.IsTrue(sample.Contains("token: ${secret.crm.accessToken}", StringComparison.Ordinal));
        Assert.IsTrue(sample.Contains("correlationId: ${context.correlationId}", StringComparison.Ordinal));
        Assert.IsTrue(sample.Contains("$.password", StringComparison.Ordinal));
    }

    /// <summary>
    /// Verifies that the initial error taxonomy exposes stable codes.
    /// </summary>
    [TestMethod]
    public void ErrorTaxonomyExposesStableCodes()
    {
        var names = Enum.GetNames<OperationErrorCode>();

        CollectionAssert.Contains(names, nameof(OperationErrorCode.ValidationFailed));
        CollectionAssert.Contains(names, nameof(OperationErrorCode.MappingFailed));
        CollectionAssert.Contains(names, nameof(OperationErrorCode.SecretResolutionFailed));
        CollectionAssert.Contains(names, nameof(OperationErrorCode.AdapterConfigurationInvalid));
        CollectionAssert.Contains(names, nameof(OperationErrorCode.AdapterExecutionFailed));
        CollectionAssert.Contains(names, nameof(OperationErrorCode.Timeout));
        CollectionAssert.Contains(names, nameof(OperationErrorCode.RetryExhausted));
        CollectionAssert.Contains(names, nameof(OperationErrorCode.CircuitOpen));
        CollectionAssert.Contains(names, nameof(OperationErrorCode.UnexpectedStatusCode));
        CollectionAssert.Contains(names, nameof(OperationErrorCode.ResponseParsingFailed));
        CollectionAssert.Contains(names, nameof(OperationErrorCode.OutputValidationFailed));
        CollectionAssert.Contains(names, nameof(OperationErrorCode.CapabilityMissing));
    }

    private static OperationVersion CreateCustomerOperation()
    {
        return new OperationVersion
        {
            OperationKey = "customers.create",
            Version = "1.0.0",
            Status = OperationVersionStatus.Ready,
            Kind = "http",
            InputContract = new OperationContractReference
            {
                Id = "customers.create.input.v1"
            },
            OutputContract = new OperationContractReference
            {
                Id = "customers.create.output.v1"
            },
            RequestMapping = new OperationMappingReference
            {
                Id = "customers.create.request-map.v1"
            },
            ResponseMapping = new OperationMappingReference
            {
                Id = "customers.create.response-map.v1"
            },
            Validations =
            [
                new OperationValidationReference
                {
                    Id = "customers.create.input-validation.v1",
                    Target = "input"
                },
                new OperationValidationReference
                {
                    Id = "customers.create.output-validation.v1",
                    Target = "output"
                }
            ],
            AdapterConfiguration = CreateCustomerHttpConfiguration().ToAdapterConfiguration(),
            ExecutionPolicy = new ExecutionPolicy
            {
                TimeoutMs = 10000,
                Retry = new RetryPolicy
                {
                    Attempts = 3,
                    Strategy = RetryBackoffStrategy.Exponential,
                    InitialDelayMs = 250,
                    MaxDelayMs = 5000,
                    JitterRatio = 0.1
                }
            },
            RedactionPolicy = new RedactionPolicy
            {
                Headers = ["Authorization"],
                BodyPaths = ["$.password", "$.token"]
            }
        };
    }

    private static HttpAdapterConfiguration CreateCustomerHttpConfiguration()
    {
        return new HttpAdapterConfiguration
        {
            Method = "POST",
            BaseUrl = "${secret.crm.baseUrl}",
            Path = "/customers",
            Headers = new Dictionary<string, string>
            {
                ["Content-Type"] = "application/json",
                ["Authorization"] = "Bearer ${secret.crm.accessToken}"
            },
            BodyTemplate = new JsonObject
            {
                ["externalId"] = "${input.id}",
                ["name"] = "${input.name}"
            },
            ExpectedStatusCodes = [200, 201]
        };
    }
}
