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
}
