using System.Text.Json.Nodes;
using Axolotl.Mesh;
using Axolotl.Mesh.ButterMorph;
using Axolotl.Mesh.ButterMorph.DependencyInjection;
using Axolotl.Mesh.Crabalidator;
using Axolotl.Mesh.Crabalidator.DependencyInjection;
using Axolotl.Mesh.DependencyInjection;
using Axolotl.Mesh.OctoMap;
using Axolotl.Mesh.OctoMap.DependencyInjection;
using ButterMorph.Abstractions;
using ButterMorph.Core;
using ButterMorph.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OctoMap;

namespace Axolotl.Mesh.Integration.Tests;

/// <summary>
/// Verifies optional mapping and validation provider failure paths remain isolated behind their contracts.
/// </summary>
[TestClass]
public sealed class OptionalProviderCoverageTests
{
    /// <summary>
    /// Verifies ButterMorph providers handle missing, mismatched, invalid, cancelled, and successful DSL documents.
    /// </summary>
    [TestMethod]
    public async Task ButterMorphProvidersHandleAllDslOutcomes()
    {
        IServiceCollection services = new ServiceCollection();
        services.AddAxolotl().UseButterMorph();
        await using var provider = services.BuildServiceProvider();
        var engine = provider.GetRequiredService<IButterMorphEngine>();
        var parser = provider.GetRequiredService<IDslParser>();
        var mapper = provider.GetServices<IOperationPayloadMapper>().OfType<ButterMorphOperationPayloadMapper>().Single();
        var validator = provider.GetServices<IOperationPayloadValidator>().OfType<ButterMorphOperationPayloadValidator>().Single();

        Assert.AreEqual("buttermorph", mapper.Provider);
        Assert.AreEqual("buttermorph", validator.Provider);
        Assert.ThrowsException<ArgumentNullException>(() => new ButterMorphOperationPayloadMapper(null!, parser));
        Assert.ThrowsException<ArgumentNullException>(() => new ButterMorphOperationPayloadMapper(engine, null!));
        Assert.ThrowsException<ArgumentNullException>(() => new ButterMorphOperationPayloadValidator(null!, parser));
        Assert.ThrowsException<ArgumentNullException>(() => new ButterMorphOperationPayloadValidator(engine, null!));

        var operation = CreateOperation();
        var missingMapping = await mapper.MapAsync(new OperationMappingRequest
        {
            Operation = operation,
            Stage = OperationMappingStage.Request
        }, CancellationToken.None);
        Assert.IsFalse(missingMapping.Succeeded);

        var unspecifiedMapping = await mapper.MapAsync(new OperationMappingRequest
        {
            Operation = operation,
            Stage = OperationMappingStage.Request,
            SourceModel = new DefinitionStorageAndPipelineTests.TestSource { Name = "Ada" }
        }, CancellationToken.None);
        Assert.IsFalse(unspecifiedMapping.Succeeded);

        var validationAsMapping = await mapper.MapAsync(new OperationMappingRequest
        {
            Operation = operation,
            Stage = OperationMappingStage.Request,
            Mapping = new OperationMappingReference
            {
                Id = "validation",
                Snapshot = new JsonObject { ["dsl"] = "validate { assert true: \"valid\" }" }
            }
        }, CancellationToken.None);
        Assert.IsFalse(validationAsMapping.Succeeded);

        var invalidMapping = await mapper.MapAsync(new OperationMappingRequest
        {
            Operation = operation,
            Stage = OperationMappingStage.Request,
            Mapping = new OperationMappingReference
            {
                Id = "invalid",
                Snapshot = new JsonObject { ["dsl"] = "not valid dsl" }
            }
        }, CancellationToken.None);
        Assert.IsFalse(invalidMapping.Succeeded);

        var mapped = await mapper.MapAsync(new OperationMappingRequest
        {
            Operation = operation,
            Stage = OperationMappingStage.Request,
            Mapping = new OperationMappingReference
            {
                Id = "map",
                Snapshot = new JsonObject
                {
                    ["sourceAlias"] = "payload",
                    ["dsl"] = "target { value: $payload.name }"
                }
            },
            Payload = new JsonObject { ["name"] = "Ada" }
        }, CancellationToken.None);
        Assert.IsTrue(mapped.Succeeded);
        Assert.AreEqual("Ada", mapped.Payload?["value"]?.GetValue<string>());

        var missingValidation = await validator.ValidateAsync(new OperationValidationRequest
        {
            Operation = operation,
            Target = OperationValidationTarget.Input,
            Validations = [new OperationValidationReference { Id = "missing" }]
        }, CancellationToken.None);
        Assert.IsFalse(missingValidation.Succeeded);

        var mappingAsValidation = await validator.ValidateAsync(new OperationValidationRequest
        {
            Operation = operation,
            Target = OperationValidationTarget.Input,
            Validations =
            [
                new OperationValidationReference
                {
                    Id = "mapping",
                    Snapshot = new JsonObject { ["dsl"] = "target { value: $source.name }" }
                }
            ]
        }, CancellationToken.None);
        Assert.IsFalse(mappingAsValidation.Succeeded);

        var invalidValidation = await validator.ValidateAsync(new OperationValidationRequest
        {
            Operation = operation,
            Target = OperationValidationTarget.Input,
            Validations =
            [
                new OperationValidationReference
                {
                    Id = "invalid",
                    Snapshot = new JsonObject { ["dsl"] = "not valid dsl" }
                }
            ]
        }, CancellationToken.None);
        Assert.IsFalse(invalidValidation.Succeeded);

        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () => await mapper.MapAsync(new OperationMappingRequest
        {
            Operation = operation,
            Stage = OperationMappingStage.Request
        }, cancellation.Token));
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () => await validator.ValidateAsync(new OperationValidationRequest
        {
            Operation = operation,
            Target = OperationValidationTarget.Input
        }, cancellation.Token));
    }

    /// <summary>
    /// Verifies typed OctoMap and Crabalidator providers reject missing registrations and incompatible source models.
    /// </summary>
    [TestMethod]
    public async Task TypedProvidersHandleMissingAndIncompatibleModels()
    {
        IServiceCollection services = new ServiceCollection();
        services
            .AddAxolotl()
            .UseOctoMap(mappings => mappings
                .Configure(registration => registration.AddProfile<DefinitionStorageAndPipelineTests.TestMapProfile>())
                .Map<DefinitionStorageAndPipelineTests.TestSource, DefinitionStorageAndPipelineTests.TestDestination>("map"))
            .UseCrabalidator(validations => validations
                .Configure(registration => registration.AddValidator<DefinitionStorageAndPipelineTests.TestSourceValidator>())
                .Validate<DefinitionStorageAndPipelineTests.TestSource>("validation"));
        await using var provider = services.BuildServiceProvider();
        var mapper = provider.GetServices<IOperationPayloadMapper>().OfType<OctoMapOperationPayloadMapper>().Single();
        var validator = provider.GetServices<IOperationPayloadValidator>().OfType<CrabalidatorOperationPayloadValidator>().Single();
        var operation = CreateOperation();

        Assert.AreEqual("octomap", mapper.Provider);
        Assert.AreEqual("crabalidator", validator.Provider);
        Assert.ThrowsException<ArgumentNullException>(() => new OctoMapOperationPayloadMapper(null!, provider.GetRequiredService<IServiceScopeFactory>()));
        Assert.ThrowsException<ArgumentNullException>(() => new CrabalidatorOperationPayloadValidator(null!, provider.GetRequiredService<IServiceScopeFactory>()));
        Assert.ThrowsException<ArgumentNullException>(() => new OctoMapOperationPayloadMapper([], null!));
        Assert.ThrowsException<ArgumentNullException>(() => new CrabalidatorOperationPayloadValidator([], null!));

        var missingMapping = await mapper.MapAsync(new OperationMappingRequest
        {
            Operation = operation,
            Stage = OperationMappingStage.Request,
            Mapping = new OperationMappingReference { Id = "missing" },
            SourceModel = new DefinitionStorageAndPipelineTests.TestSource { Name = "Ada" }
        }, CancellationToken.None);
        Assert.IsFalse(missingMapping.Succeeded);

        var unspecifiedTypedMapping = await mapper.MapAsync(new OperationMappingRequest
        {
            Operation = operation,
            Stage = OperationMappingStage.Request,
            SourceModel = new DefinitionStorageAndPipelineTests.TestSource { Name = "Ada" }
        }, CancellationToken.None);
        Assert.IsFalse(unspecifiedTypedMapping.Succeeded);

        var noMappingSource = await mapper.MapAsync(new OperationMappingRequest
        {
            Operation = operation,
            Stage = OperationMappingStage.Request,
            Mapping = new OperationMappingReference { Id = "map" }
        }, CancellationToken.None);
        Assert.IsFalse(noMappingSource.Succeeded);

        var invalidMappingSource = await mapper.MapAsync(new OperationMappingRequest
        {
            Operation = operation,
            Stage = OperationMappingStage.Request,
            Mapping = new OperationMappingReference { Id = "map" },
            SourceModel = "wrong"
        }, CancellationToken.None);
        Assert.IsFalse(invalidMappingSource.Succeeded);

        var noValidationSource = await validator.ValidateAsync(new OperationValidationRequest
        {
            Operation = operation,
            Target = OperationValidationTarget.Input,
            Validations = [new OperationValidationReference { Id = "validation" }]
        }, CancellationToken.None);
        Assert.IsFalse(noValidationSource.Succeeded);

        var missingValidation = await validator.ValidateAsync(new OperationValidationRequest
        {
            Operation = operation,
            Target = OperationValidationTarget.Input,
            SourceModel = new DefinitionStorageAndPipelineTests.TestSource { Name = "Ada" },
            Validations = [new OperationValidationReference { Id = "missing" }]
        }, CancellationToken.None);
        Assert.IsFalse(missingValidation.Succeeded);

        var invalidValidationSource = await validator.ValidateAsync(new OperationValidationRequest
        {
            Operation = operation,
            Target = OperationValidationTarget.Input,
            SourceModel = "wrong",
            Validations = [new OperationValidationReference { Id = "validation" }]
        }, CancellationToken.None);
        Assert.IsFalse(invalidValidationSource.Succeeded);

        var noValidationRules = await validator.ValidateAsync(new OperationValidationRequest
        {
            Operation = operation,
            Target = OperationValidationTarget.Input,
            SourceModel = new DefinitionStorageAndPipelineTests.TestSource { Name = "Ada" }
        }, CancellationToken.None);
        Assert.IsTrue(noValidationRules.Succeeded);

        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () => await mapper.MapAsync(new OperationMappingRequest
        {
            Operation = operation,
            Stage = OperationMappingStage.Request
        }, cancellation.Token));
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () => await validator.ValidateAsync(new OperationValidationRequest
        {
            Operation = operation,
            Target = OperationValidationTarget.Input
        }, cancellation.Token));
    }

    /// <summary>
    /// Verifies ButterMorph provider diagnostics and parser failures through explicit provider contracts.
    /// </summary>
    [TestMethod]
    public async Task ButterMorphProvidersNormalizeEngineFailuresAndFallbackDiagnostics()
    {
        var operation = CreateOperation();
        var transformation = new TransformationDocument
        {
            Definition = new DslDefinition { Content = "target { value: $source.value }" }
        };
        var validation = new ValidationDocument
        {
            Definition = new DslDefinition { Content = "validate { assert true: \"valid\" }" }
        };
        var graph = new JsonReader().Read(new StructureInput
        {
            Format = "json",
            Content = "{\"value\":\"Ada\"}"
        });

        var failedMapper = new ButterMorphOperationPayloadMapper(
            new StubButterMorphEngine(
                new TransformationResult { Succeeded = false },
                new ValidationResult { IsValid = true }),
            new StubDslParser(transformation));
        var fallbackMapping = await failedMapper.MapAsync(CreateMappingRequest(operation, "dsl"), CancellationToken.None);
        Assert.IsFalse(fallbackMapping.Succeeded);
        Assert.AreEqual("ButterMorph mapping failed.", fallbackMapping.Error?.Message);

        var diagnosticMapper = new ButterMorphOperationPayloadMapper(
            new StubButterMorphEngine(
                new TransformationResult
                {
                    Succeeded = true,
                    ResultGraph = null!,
                    Diagnostics = [new DiagnosticEntry { Message = "Engine failed" }]
                },
                new ValidationResult { IsValid = true }),
            new StubDslParser(transformation));
        var diagnosticMapping = await diagnosticMapper.MapAsync(CreateMappingRequest(operation, "dsl", "payload"), CancellationToken.None);
        Assert.AreEqual("Engine failed", diagnosticMapping.Error?.Message);

        var successfulMapper = new ButterMorphOperationPayloadMapper(
            new StubButterMorphEngine(
                new TransformationResult { Succeeded = true, ResultGraph = graph },
                new ValidationResult { IsValid = true }),
            new StubDslParser(transformation));
        var successfulMapping = await successfulMapper.MapAsync(CreateMappingRequest(operation, "dsl"), CancellationToken.None);
        Assert.IsTrue(successfulMapping.Succeeded);
        var nullPayloadMapping = await successfulMapper.MapAsync(new OperationMappingRequest
        {
            Operation = operation,
            Stage = OperationMappingStage.Request,
            Mapping = new OperationMappingReference
            {
                Id = "map",
                Snapshot = new JsonObject { ["dsl"] = "dsl" }
            }
        }, CancellationToken.None);
        Assert.IsTrue(nullPayloadMapping.Succeeded);

        var parserFailureMapper = new ButterMorphOperationPayloadMapper(
            new StubButterMorphEngine(new TransformationResult(), new ValidationResult()),
            new StubDslParser(new FormatException("Invalid mapping")));
        Assert.IsFalse((await parserFailureMapper.MapAsync(CreateMappingRequest(operation, "dsl"), CancellationToken.None)).Succeeded);
        Assert.IsFalse((await successfulMapper.MapAsync(CreateMappingRequest(operation, string.Empty), CancellationToken.None)).Succeeded);
        Assert.IsFalse((await successfulMapper.MapAsync(new OperationMappingRequest
        {
            Operation = operation,
            Stage = OperationMappingStage.Request,
            Mapping = new OperationMappingReference { Id = "map" }
        }, CancellationToken.None)).Succeeded);
        Assert.IsFalse((await successfulMapper.MapAsync(CreateMappingRequest(operation, new JsonObject()), CancellationToken.None)).Succeeded);
        Assert.IsFalse((await successfulMapper.MapAsync(CreateMappingRequest(operation, 7), CancellationToken.None)).Succeeded);
        Assert.IsTrue((await successfulMapper.MapAsync(CreateMappingRequest(operation, "dsl", string.Empty), CancellationToken.None)).Succeeded);
        Assert.IsTrue((await successfulMapper.MapAsync(CreateMappingRequest(operation, "dsl", 7), CancellationToken.None)).Succeeded);

        var fallbackValidator = new ButterMorphOperationPayloadValidator(
            new StubButterMorphEngine(
                new TransformationResult { Succeeded = true, ResultGraph = graph },
                new ValidationResult { IsValid = false }),
            new StubDslParser(validation));
        var fallbackValidation = await fallbackValidator.ValidateAsync(CreateValidationRequest(operation, "dsl"), CancellationToken.None);
        Assert.IsFalse(fallbackValidation.Succeeded);
        Assert.AreEqual("ButterMorph validation failed.", fallbackValidation.Errors.Single().Message);

        var diagnosticValidator = new ButterMorphOperationPayloadValidator(
            new StubButterMorphEngine(
                new TransformationResult { Succeeded = true, ResultGraph = graph },
                new ValidationResult
                {
                    IsValid = false,
                    Diagnostics = [new DiagnosticEntry { Message = "Validation failed" }]
                }),
            new StubDslParser(validation));
        var diagnosticValidation = await diagnosticValidator.ValidateAsync(CreateValidationRequest(operation, "dsl", "payload"), CancellationToken.None);
        Assert.AreEqual("Validation failed", diagnosticValidation.Errors.Single().Message);

        var successfulValidator = new ButterMorphOperationPayloadValidator(
            new StubButterMorphEngine(
                new TransformationResult { Succeeded = true, ResultGraph = graph },
                new ValidationResult { IsValid = true }),
            new StubDslParser(validation));
        Assert.IsTrue((await successfulValidator.ValidateAsync(CreateValidationRequest(operation, "dsl"), CancellationToken.None)).Succeeded);
        Assert.IsTrue((await successfulValidator.ValidateAsync(new OperationValidationRequest
        {
            Operation = operation,
            Target = OperationValidationTarget.Input,
            Validations = [new OperationValidationReference
            {
                Id = "validation",
                Snapshot = new JsonObject { ["dsl"] = "dsl" }
            }]
        }, CancellationToken.None)).Succeeded);

        var parserFailureValidator = new ButterMorphOperationPayloadValidator(
            new StubButterMorphEngine(new TransformationResult(), new ValidationResult()),
            new StubDslParser(new FormatException("Invalid validation")));
        Assert.IsFalse((await parserFailureValidator.ValidateAsync(CreateValidationRequest(operation, "dsl"), CancellationToken.None)).Succeeded);
        Assert.IsFalse((await successfulValidator.ValidateAsync(CreateValidationRequest(operation, string.Empty), CancellationToken.None)).Succeeded);
        Assert.IsFalse((await successfulValidator.ValidateAsync(new OperationValidationRequest
        {
            Operation = operation,
            Target = OperationValidationTarget.Input,
            Validations = [new OperationValidationReference { Id = "validation" }]
        }, CancellationToken.None)).Succeeded);
        Assert.IsFalse((await successfulValidator.ValidateAsync(CreateValidationRequest(operation, new JsonObject()), CancellationToken.None)).Succeeded);
        Assert.IsFalse((await successfulValidator.ValidateAsync(CreateValidationRequest(operation, 7), CancellationToken.None)).Succeeded);
        Assert.IsTrue((await successfulValidator.ValidateAsync(CreateValidationRequest(operation, "dsl", string.Empty), CancellationToken.None)).Succeeded);
        Assert.IsTrue((await successfulValidator.ValidateAsync(CreateValidationRequest(operation, "dsl", 7), CancellationToken.None)).Succeeded);
    }

    private static CompiledOperation CreateOperation()
    {
        return new CompiledOperation
        {
            OperationKey = "provider.coverage",
            Version = "1.0.0",
            Kind = "test",
            AdapterConfiguration = new AdapterConfiguration { Kind = "test", Settings = new JsonObject() },
            ExecutionPolicy = new ExecutionPolicy(),
            RedactionPolicy = new RedactionPolicy(),
            Checksum = "test"
        };
    }

    private static OperationMappingRequest CreateMappingRequest(CompiledOperation operation, string dsl, string? sourceAlias = null)
    {
        return CreateMappingRequest(operation, JsonValue.Create(dsl), sourceAlias);
    }

    private static OperationMappingRequest CreateMappingRequest(CompiledOperation operation, JsonNode? dsl, JsonNode? sourceAlias = null)
    {
        var snapshot = new JsonObject { ["dsl"] = dsl };
        if (sourceAlias is not null)
        {
            snapshot["sourceAlias"] = sourceAlias;
        }

        return new OperationMappingRequest
        {
            Operation = operation,
            Stage = OperationMappingStage.Request,
            Mapping = new OperationMappingReference { Id = "map", Snapshot = snapshot },
            Payload = new JsonObject { ["value"] = "Ada" }
        };
    }

    private static OperationValidationRequest CreateValidationRequest(CompiledOperation operation, string dsl, string? sourceAlias = null)
    {
        return CreateValidationRequest(operation, JsonValue.Create(dsl), sourceAlias);
    }

    private static OperationValidationRequest CreateValidationRequest(CompiledOperation operation, JsonNode? dsl, JsonNode? sourceAlias = null)
    {
        var snapshot = new JsonObject { ["dsl"] = dsl };
        if (sourceAlias is not null)
        {
            snapshot["sourceAlias"] = sourceAlias;
        }

        return new OperationValidationRequest
        {
            Operation = operation,
            Target = OperationValidationTarget.Input,
            Payload = new JsonObject { ["value"] = "Ada" },
            Validations = [new OperationValidationReference { Id = "validation", Snapshot = snapshot }]
        };
    }

    private sealed class StubButterMorphEngine : IButterMorphEngine
    {
        private readonly TransformationResult transformationResult;
        private readonly ValidationResult validationResult;

        public StubButterMorphEngine(TransformationResult transformationResult, ValidationResult validationResult)
        {
            this.transformationResult = transformationResult;
            this.validationResult = validationResult;
        }

        public TransformationResult Transform(TransformationRequest request) => transformationResult;

        public ValidationResult Validate(ValidationRequest request) => validationResult;
    }

    private sealed class StubDslParser : IDslParser
    {
        private readonly IDslDocument? document;
        private readonly Exception? exception;

        public StubDslParser(IDslDocument document)
        {
            this.document = document;
        }

        public StubDslParser(Exception exception)
        {
            this.exception = exception;
        }

        public IDslDocument Parse(IDslDefinition definition)
        {
            if (exception is not null)
            {
                throw exception;
            }

            return document!;
        }
    }
}
