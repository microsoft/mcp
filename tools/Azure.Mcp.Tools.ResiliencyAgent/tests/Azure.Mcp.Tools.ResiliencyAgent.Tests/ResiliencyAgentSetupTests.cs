// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.ResiliencyAgent.Commands.Architecture;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.Arm;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.Bicep;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.DataResiliency;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.Discovery;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.Drills;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.File;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.Goals;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.Guidance;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.Iac;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.RecoveryPlans;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.ServiceGroup;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.Terraform;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.UsagePlan;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.ZonalResiliency;
using Azure.Mcp.Tools.ResiliencyAgent.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Services.Azure.Authentication;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.ResiliencyAgent.Tests;

public sealed class ResiliencyAgentSetupTests
{
    private const string AuthoritativeMarkdownInstruction =
        "The returned Markdown files are authoritative Azure Resiliency output.";

    [Fact]
    public void Setup_RegistersFinalResiliencyAgentToolSurface()
    {
        var setup = new ResiliencyAgentSetup();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Substitute.For<IAzureTokenCredentialProvider>());
        IAzureCloudConfiguration cloudConfiguration = Substitute.For<IAzureCloudConfiguration>();
        cloudConfiguration.CloudType.Returns(AzureCloudConfiguration.AzureCloud.AzurePublicCloud);
        services.AddSingleton(cloudConfiguration);
        setup.ConfigureServices(services);
        using ServiceProvider serviceProvider = services.BuildServiceProvider();

        var area = setup.RegisterCommands(serviceProvider);

        Assert.Equal("resiliencyagent", area.Name);
        Assert.Equal(15, area.SubGroup.Count);
        Assert.Contains("Prefer over Documentation", area.Description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("defining, explaining, or comparing", area.Description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("direct Azure Backup commands handle atomic operations such as", area.Description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("listing recovery points", area.Description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("already validated by the backend", area.Description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("A completed response is terminal", area.Description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("suggestedNextSteps", area.Description, StringComparison.Ordinal);
        Assert.Contains(
            "instead of using Documentation or Well-Architected Framework tools",
            Assert.Single(area.SubGroup, group => group.Name == "guidance").Description,
            StringComparison.Ordinal);
        Assert.DoesNotContain("Zonal Resilience Agent", area.Description, StringComparison.Ordinal);

        AssertCommand(area, "guidance", "get", "Always use this authoritative Azure resiliency guidance command");
        AssertCommand(area, "file", "attach", "local file referenced by the user");
        AssertCommand(area, "architecture", "assess", "application design or architecture");
        AssertCommand(area, "iac", "generate", "Bicep, ARM JSON, or Terraform");
        AssertCommand(area, "bicep", "review", "existing Bicep");
        AssertCommand(area, "arm", "review", "existing ARM JSON");
        AssertCommand(area, "terraform", "review", "existing Terraform");
        AssertCommand(area, "goals", "get", "goal-assignment state");
        AssertCommand(area, "goals", "manage", "assign a goal");
        AssertCommand(area, "usageplan", "get", "list or find plans");
        AssertCommand(area, "usageplan", "manage", "create a Standard");
        AssertCommand(area, "servicegroup", "get", "ordinary Azure Service Group inspection");
        AssertCommand(area, "servicegroup", "manage", "create a root or nested");
        AssertCommand(area, "zonalresiliency", "get", "Check zonal-resiliency prerequisites");
        AssertCommand(area, "zonalresiliency", "manage", "Directly execute an explicitly requested");
        AssertCommand(area, "zonalresiliency", "generate", "generate-only, non-mutating");
        AssertCommand(area, "zonalresiliency", "generate", "Do not independently evaluate");
        AssertCommand(area, "zonalresiliency", "get", "A completed backend reply is authoritative and terminal");
        AssertCommand(area, "zonalresiliency", "manage", "A completed, declined, or cancelled backend reply is authoritative and terminal");
        AssertCommand(area, "zonalresiliency", "generate", "A completed backend reply is authoritative and terminal");
        AssertCommand(area, "discovery", "get", "List previous saved");
        AssertCommand(area, "discovery", "manage", "Run every fresh");
        AssertCommand(area, "discovery", "execute", "routing intent");
        AssertCommand(area, "dataresiliency", "get", "Evaluate Azure VM Backup eligibility");
        AssertCommand(area, "dataresiliency", "manage", "fully specified request remains eligible");
        AssertCommand(area, "dataresiliency", "generate", "explicitly requests customer-run");
        AssertCommand(area, "drills", "get", "readiness blockers");
        AssertCommand(area, "drills", "manage", "complete guided drill");
        AssertCommand(area, "recoveryplans", "get", "recovery order");
        AssertCommand(area, "recoveryplans", "manage", "complete guided plan");

        Assert.DoesNotContain(area.SubGroup, group => group.Name is "zonal" or "conversation");
        Assert.DoesNotContain(area.SubGroup, group => group.Name.Contains('-', StringComparison.Ordinal));
        Assert.NotNull(serviceProvider.GetRequiredService<GuidanceGetCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<FileAttachCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<ArchitectureAssessCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<IacGenerateCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<BicepReviewCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<ArmReviewCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<TerraformReviewCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<GoalsGetCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<GoalsManageCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<UsagePlanGetCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<UsagePlanManageCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<ServiceGroupGetCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<ServiceGroupManageCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<ZonalResiliencyGetCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<ZonalResiliencyManageCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<ZonalResiliencyGenerateCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<DiscoveryGetCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<DiscoveryManageCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<DiscoveryExecuteCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<DataResiliencyGetCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<DataResiliencyManageCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<DataResiliencyGenerateCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<DrillsGetCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<DrillsManageCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<RecoveryPlansGetCommand>());
        Assert.NotNull(serviceProvider.GetRequiredService<RecoveryPlansManageCommand>());

        IHttpClientFactory httpClientFactory = serviceProvider.GetRequiredService<IHttpClientFactory>();
        using HttpClient a2aClient = httpClientFactory.CreateClient(
            ResiliencyAgentService.HttpClientName);
        using HttpClient dataBoundaryClient = httpClientFactory.CreateClient(
            DataBoundaryResolver.HttpClientName);
        Assert.Equal(ResiliencyAgentService.RequestTimeout, a2aClient.Timeout);
        Assert.Equal(DataBoundaryResolver.RequestTimeout, dataBoundaryClient.Timeout);

        Assert.All(
            area.SubGroup.SelectMany(group => group.Commands.Values),
            command => Assert.True(command.Command.Metadata.LocalRequired));
        Assert.False(area.SubGroup.Single(group => group.Name == "goals").Commands["get"].Command.Metadata.ReadOnly);
        Assert.False(area.SubGroup.Single(group => group.Name == "goals").Commands["get"].Command.Metadata.Idempotent);
        Assert.False(area.SubGroup.Single(group => group.Name == "goals").Commands["manage"].Command.Metadata.ReadOnly);
        Assert.True(area.SubGroup.Single(group => group.Name == "goals").Commands["manage"].Command.Metadata.Destructive);
        Assert.False(area.SubGroup.Single(group => group.Name == "usageplan").Commands["get"].Command.Metadata.ReadOnly);
        Assert.False(area.SubGroup.Single(group => group.Name == "usageplan").Commands["get"].Command.Metadata.Idempotent);
        Assert.False(area.SubGroup.Single(group => group.Name == "usageplan").Commands["manage"].Command.Metadata.ReadOnly);
        Assert.True(area.SubGroup.Single(group => group.Name == "usageplan").Commands["manage"].Command.Metadata.Destructive);
        Assert.False(area.SubGroup.Single(group => group.Name == "servicegroup").Commands["get"].Command.Metadata.ReadOnly);
        Assert.False(area.SubGroup.Single(group => group.Name == "servicegroup").Commands["get"].Command.Metadata.Idempotent);
        Assert.False(area.SubGroup.Single(group => group.Name == "servicegroup").Commands["manage"].Command.Metadata.ReadOnly);
        Assert.True(area.SubGroup.Single(group => group.Name == "servicegroup").Commands["manage"].Command.Metadata.Destructive);
        Assert.False(area.SubGroup.Single(group => group.Name == "zonalresiliency").Commands["get"].Command.Metadata.Destructive);
        Assert.True(area.SubGroup.Single(group => group.Name == "zonalresiliency").Commands["manage"].Command.Metadata.Destructive);
        Assert.False(area.SubGroup.Single(group => group.Name == "zonalresiliency").Commands["generate"].Command.Metadata.Destructive);
        Assert.False(area.SubGroup.Single(group => group.Name == "zonalresiliency").Commands["generate"].Command.Metadata.ReadOnly);
        Assert.False(area.SubGroup.Single(group => group.Name == "discovery").Commands["get"].Command.Metadata.Destructive);
        Assert.True(area.SubGroup.Single(group => group.Name == "discovery").Commands["manage"].Command.Metadata.Destructive);
        Assert.True(area.SubGroup.Single(group => group.Name == "discovery").Commands["execute"].Command.Metadata.Destructive);
        Assert.False(area.SubGroup.Single(group => group.Name == "dataresiliency").Commands["get"].Command.Metadata.Destructive);
        Assert.True(area.SubGroup.Single(group => group.Name == "dataresiliency").Commands["manage"].Command.Metadata.Destructive);
        Assert.False(area.SubGroup.Single(group => group.Name == "dataresiliency").Commands["generate"].Command.Metadata.Destructive);
        Assert.False(area.SubGroup.Single(group => group.Name == "dataresiliency").Commands["get"].Command.Metadata.ReadOnly);
        Assert.False(area.SubGroup.Single(group => group.Name == "dataresiliency").Commands["generate"].Command.Metadata.ReadOnly);
        Assert.False(area.SubGroup.Single(group => group.Name == "drills").Commands["get"].Command.Metadata.Destructive);
        Assert.True(area.SubGroup.Single(group => group.Name == "drills").Commands["manage"].Command.Metadata.Destructive);
        Assert.False(area.SubGroup.Single(group => group.Name == "recoveryplans").Commands["get"].Command.Metadata.Destructive);
        Assert.True(area.SubGroup.Single(group => group.Name == "recoveryplans").Commands["manage"].Command.Metadata.Destructive);
    }

    [Fact]
    public void Setup_ConfiguresArtifactInstructionsForNewCommands()
    {
        using ServiceProvider serviceProvider = CreateServiceProvider();

        foreach (Type commandType in new[]
                 {
                     typeof(GoalsGetCommand),
                     typeof(GoalsManageCommand),
                     typeof(ServiceGroupGetCommand),
                     typeof(ServiceGroupManageCommand),
                     typeof(ZonalResiliencyGetCommand),
                     typeof(ZonalResiliencyManageCommand),
                     typeof(ZonalResiliencyGenerateCommand),
                 })
        {
            string? instructions = ReadArtifactInstructions(
                serviceProvider.GetRequiredService(commandType));
            Assert.Contains(
                AuthoritativeMarkdownInstruction,
                instructions,
                StringComparison.Ordinal);
        }

        string? zonalGenerationInstructions = ReadArtifactInstructions(
            serviceProvider.GetRequiredService<ZonalResiliencyGenerateCommand>());
        Assert.Contains(
            "independently evaluate",
            zonalGenerationInstructions,
            StringComparison.Ordinal);
        Assert.Contains(
            "regeneration",
            zonalGenerationInstructions,
            StringComparison.Ordinal);
        Assert.Contains(
            "model or local judgment",
            zonalGenerationInstructions,
            StringComparison.Ordinal);

        foreach (Type commandType in new[]
                 {
                     typeof(DiscoveryGetCommand),
                     typeof(DiscoveryManageCommand),
                     typeof(DiscoveryExecuteCommand),
                 })
        {
            string? instructions = ReadArtifactInstructions(
                serviceProvider.GetRequiredService(commandType));
            Assert.Contains(":::card", instructions, StringComparison.Ordinal);
            Assert.Contains(":::::accordion", instructions, StringComparison.Ordinal);
            Assert.Contains("transcode", instructions, StringComparison.Ordinal);
            Assert.Contains("re-evaluate", instructions, StringComparison.Ordinal);
            Assert.Contains("reject", instructions, StringComparison.Ordinal);
            Assert.Contains("replace", instructions, StringComparison.Ordinal);
            Assert.Contains("workspace link", instructions, StringComparison.Ordinal);
            Assert.Contains("standard path", instructions, StringComparison.Ordinal);
            Assert.Contains("whitespace", instructions, StringComparison.Ordinal);
        }

        foreach (Type commandType in new[]
                 {
                     typeof(DataResiliencyGetCommand),
                     typeof(DataResiliencyManageCommand),
                     typeof(DataResiliencyGenerateCommand),
                     typeof(DrillsGetCommand),
                     typeof(DrillsManageCommand),
                     typeof(RecoveryPlansGetCommand),
                     typeof(RecoveryPlansManageCommand),
                 })
        {
            string? instructions = ReadArtifactInstructions(
                serviceProvider.GetRequiredService(commandType));
            Assert.Contains("authoritative", instructions, StringComparison.OrdinalIgnoreCase);
        }

        string? dataGenerationInstructions = ReadArtifactInstructions(
            serviceProvider.GetRequiredService<DataResiliencyGenerateCommand>());
        Assert.Contains("Do not combine surfaces", dataGenerationInstructions, StringComparison.Ordinal);
        Assert.Contains("execute or deploy", dataGenerationInstructions, StringComparison.Ordinal);

        Assert.Null(ReadArtifactInstructions(serviceProvider.GetRequiredService<UsagePlanGetCommand>()));
        Assert.Null(ReadArtifactInstructions(serviceProvider.GetRequiredService<UsagePlanManageCommand>()));
    }

    private static ServiceProvider CreateServiceProvider()
    {
        var setup = new ResiliencyAgentSetup();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Substitute.For<IAzureTokenCredentialProvider>());
        IAzureCloudConfiguration cloudConfiguration = Substitute.For<IAzureCloudConfiguration>();
        cloudConfiguration.CloudType.Returns(AzureCloudConfiguration.AzureCloud.AzurePublicCloud);
        services.AddSingleton(cloudConfiguration);
        setup.ConfigureServices(services);
        return services.BuildServiceProvider();
    }

    private static string? ReadArtifactInstructions(object command)
    {
        Type? type = command.GetType();
        while (type is not null)
        {
            var field = type.GetField(
                "_artifactInstructions",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (field is not null)
            {
                return (string?)field.GetValue(command);
            }

            type = type.BaseType;
        }

        throw new InvalidOperationException("Artifact instructions field was not found.");
    }

    private static void AssertCommand(
        Microsoft.Mcp.Core.Commands.CommandGroup area,
        string groupName,
        string commandName,
        string descriptionText)
    {
        var group = Assert.Single(area.SubGroup, candidate => candidate.Name == groupName);
        Assert.True(group.Commands.TryGetValue(commandName, out var command));
        Assert.Contains(descriptionText, command.Command.Description, StringComparison.OrdinalIgnoreCase);
    }
}
