// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Azure.Mcp.Tools.ResiliencyAgent.Commands.ZonalResiliency;
using Azure.Mcp.Tools.ResiliencyAgent.Models;
using Azure.Mcp.Tools.ResiliencyAgent.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Tests.Client;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.ResiliencyAgent.Tests.ZonalResiliency;

public abstract class ZonalResiliencyCommandTestsBase<TCommand>
    : CommandUnitTestsBase<TCommand, IResiliencyAgentService>
    where TCommand : class, IBaseCommand
{
    protected ZonalResiliencyCommandTestsBase()
    {
        Services.AddSingleton(Substitute.For<IArtifactWriter>());
        IAttachmentCache attachmentCache = Substitute.For<IAttachmentCache>();
        attachmentCache.Resolve(Arg.Any<IReadOnlyList<string>?>()).Returns([]);
        Services.AddSingleton(attachmentCache);
    }
}

public sealed class ZonalResiliencyGetCommandTests
    : ZonalResiliencyCommandTestsBase<ZonalResiliencyGetCommand>
{
    [Fact]
    public void Constructor_ProvidesPostureAndReadinessMetadata()
    {
        var command = Command.GetCommand();

        Assert.Equal("get", command.Name);
        Assert.False(Command.Metadata.Destructive);
        Assert.False(Command.Metadata.ReadOnly);
        Assert.Contains("prerequisites", command.Description, StringComparison.Ordinal);
        Assert.Contains("without making changes", command.Description, StringComparison.Ordinal);
        Assert.Contains("resiliencyagent_zonalresiliency_manage", command.Description, StringComparison.Ordinal);
        Assert.Contains("resiliencyagent_zonalresiliency_generate", command.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExecuteAsync_ForwardsPostureRequest()
    {
        const string request = "Show the zonal posture of Service Group sg1";
        Service.SendAsync(
                "conv-zonal",
                Arg.Is<string?>(taskId => taskId == null),
                request,
                Arg.Any<IReadOnlyList<AgentAttachment>>(),
                Arg.Any<CancellationToken>())
            .Returns(new AgentTurn(
                "conv-zonal",
                "task-zonal",
                "completed",
                true,
                false,
                "Assessment complete.",
                []));

        var response = await ExecuteCommandAsync(
            "--request",
            request,
            "--conversation-id",
            "conv-zonal");

        Assert.Equal(HttpStatusCode.OK, response.Status);
    }
}

public sealed class ZonalResiliencyManageCommandTests
    : ZonalResiliencyCommandTestsBase<ZonalResiliencyManageCommand>
{
    [Fact]
    public void Constructor_ProvidesConfirmedMutationMetadata()
    {
        var command = Command.GetCommand();

        Assert.Equal("manage", command.Name);
        Assert.True(Command.Metadata.Destructive);
        Assert.Contains("explicitly requested", command.Description, StringComparison.Ordinal);
        Assert.Contains("explicit user confirmation", command.Description, StringComparison.Ordinal);
        Assert.Contains("never approve a mutation", command.Description, StringComparison.Ordinal);
        Assert.Contains("completed, declined, or cancelled", command.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExecuteAsync_ForwardsDirectEnablementRequest()
    {
        const string request = "Make App Service plan plan1 zone-redundant";
        Service.SendAsync(
                "conv-zonal",
                Arg.Is<string?>(taskId => taskId == null),
                request,
                Arg.Any<IReadOnlyList<AgentAttachment>>(),
                Arg.Any<CancellationToken>())
            .Returns(new AgentTurn(
                "conv-zonal",
                "task-zonal",
                "input-required",
                false,
                true,
                "Apply the proposed zone-redundancy change?",
                []));

        var response = await ExecuteCommandAsync(
            "--request",
            request,
            "--conversation-id",
            "conv-zonal");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.Status);
    }
}

public sealed class ZonalResiliencyGenerateCommandTests
    : ZonalResiliencyCommandTestsBase<ZonalResiliencyGenerateCommand>
{
    [Fact]
    public void Constructor_ProvidesGenerateOnlyMetadata()
    {
        var command = Command.GetCommand();

        Assert.Equal("generate", command.Name);
        Assert.False(Command.Metadata.Destructive);
        Assert.False(Command.Metadata.ReadOnly);
        Assert.Contains("generate-only, non-mutating", command.Description, StringComparison.Ordinal);
        Assert.Contains("never deploy generated content", command.Description, StringComparison.Ordinal);
        Assert.Contains("resiliencyagent_iac_generate", command.Description, StringComparison.Ordinal);
        Assert.Contains("resiliencyagent_zonalresiliency_manage", command.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExecuteAsync_ForwardsRemediationGenerationRequest()
    {
        const string request = "Generate a PowerShell remediation script for resource r1";
        Service.SendAsync(
                "conv-zonal",
                Arg.Is<string?>(taskId => taskId == null),
                request,
                Arg.Any<IReadOnlyList<AgentAttachment>>(),
                Arg.Any<CancellationToken>())
            .Returns(new AgentTurn(
                "conv-zonal",
                "task-zonal",
                "completed",
                true,
                false,
                "Remediation script generated.",
                []));

        var response = await ExecuteCommandAsync(
            "--request",
            request,
            "--conversation-id",
            "conv-zonal");

        Assert.Equal(HttpStatusCode.OK, response.Status);
    }
}
