// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using System.Text.Json.Schema;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tools.Grafana.Commands;
using Azure.Mcp.Tools.Grafana.Commands.Workspace;
using Azure.Mcp.Tools.Grafana.Models;
using Azure.Mcp.Tools.Grafana.Services;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Azure.Mcp.Tools.Grafana.Tests;

public sealed class WorkspaceListCommandTests : SubscriptionCommandUnitTestsBase<WorkspaceListCommand, IGrafanaService>
{
    [Fact]
    public void Constructor_Should_Initialize_Command_Properly()
    {
        Assert.Equal("list", Command.Name);
        Assert.Equal("List Grafana Workspaces", Command.Title);
        Assert.NotNull(Command.Description);
        Assert.NotEmpty(Command.Description);
        Assert.Null(Command.ResultTypeInfo);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsWorkspaces_WhenWorkspacesExist()
    {
        // Arrange
        var expectedWorkspaces = new ResourceQueryResults<GrafanaWorkspace>(
        [
            new(
                Name : "grafana-workspace-1",
                ResourceGroupName : "rg-test",
                SubscriptionId : "sub123",
                Location : "East US",
                Sku: "Standard",
                ProvisioningState : "Succeeded",
                Endpoint : "https://grafana1.grafana.azure.com",
                ZoneRedundancy : "Disabled",
                PublicNetworkAccess : "Enabled",
                GrafanaVersion : "8.0",
                Identity : null,
                Tags : null
            ),
            new(
                Name : "grafana-workspace-2",
                ResourceGroupName : "rg-test2",
                SubscriptionId : "sub123",
                Location : "West US",
                Sku: "Standard",
                ProvisioningState : "Succeeded",
                Endpoint : "https://grafana2.grafana.azure.com",
                ZoneRedundancy : "Disabled",
                PublicNetworkAccess : "Enabled",
                GrafanaVersion : "8.0",
                Identity : null,
                Tags : null
            )
        ], false);

        Service.ListWorkspacesAsync("sub123", Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(expectedWorkspaces);

        // Act
        var response = await ExecuteCommandAsync("--subscription", "sub123");

        // Assert
        var result = ValidateAndDeserializeResponse(response, GrafanaJsonContext.Default.WorkspaceListCommandResult);

        Assert.NotNull(result.Workspaces);
        Assert.Contains(result.Workspaces, w => w.Name == "grafana-workspace-1");
        Assert.Contains(result.Workspaces, w => w.Name == "grafana-workspace-2");
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsEmpty_WhenNoWorkspacesExist()
    {
        // Arrange
        Service.ListWorkspacesAsync("sub123", Arg.Any<string?>(), null, Arg.Any<CancellationToken>())
            .Returns(new ResourceQueryResults<GrafanaWorkspace>([], false));

        // Act
        var response = await ExecuteCommandAsync("--subscription", "sub123");

        // Assert
        var result = ValidateAndDeserializeResponse(response, GrafanaJsonContext.Default.WorkspaceListCommandResult);
        Assert.Empty(result.Workspaces);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExecuteAsync_SerializesTruncationFlag_WhenNoWorkspacesExist(bool areResultsTruncated)
    {
        Service.ListWorkspacesAsync("sub123", Arg.Any<string?>(), null, Arg.Any<CancellationToken>())
            .Returns(new ResourceQueryResults<GrafanaWorkspace>([], areResultsTruncated));

        var response = await ExecuteCommandAsync("--subscription", "sub123");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.NotNull(response.Results);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            response.Results.Write(writer);
        }

        using var document = JsonDocument.Parse(stream.ToArray());
        var result = document.RootElement;
        Assert.Empty(result.GetProperty("workspaces").EnumerateArray());
        if (areResultsTruncated)
        {
            Assert.Equal(["workspaces", "areResultsTruncated"], result.EnumerateObject().Select(property => property.Name));
            Assert.True(result.GetProperty("areResultsTruncated").GetBoolean());
        }
        else
        {
            Assert.Equal(["workspaces"], result.EnumerateObject().Select(property => property.Name));
        }
    }

    [Fact]
    public async Task ExecuteAsync_OmitsNestedFalseAndNullWorkspaceProperties()
    {
        GrafanaWorkspace workspace = new(
            Name: "grafana-workspace",
            ResourceGroupName: null,
            SubscriptionId: "sub123",
            Location: null,
            Sku: null,
            ProvisioningState: null,
            Endpoint: null,
            ZoneRedundancy: null,
            PublicNetworkAccess: null,
            GrafanaVersion: null,
            Identity: new() { SystemAssignedIdentity = new() { Enabled = false } },
            Tags: null);
        Service.ListWorkspacesAsync("sub123", Arg.Any<string?>(), null, Arg.Any<CancellationToken>())
            .Returns(new ResourceQueryResults<GrafanaWorkspace>([workspace], false));

        var response = await ExecuteCommandAsync("--subscription", "sub123");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.NotNull(response.Results);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            response.Results.Write(writer);
        }

        using var document = JsonDocument.Parse(stream.ToArray());
        Assert.Equal(
            """{"workspaces":[{"name":"grafana-workspace","subscriptionId":"sub123","identity":{"systemAssignedIdentity":{}}}]}""",
            document.RootElement.GetRawText());
        var result = Assert.Single(document.RootElement.GetProperty("workspaces").EnumerateArray());
        Assert.Equal(["name", "subscriptionId", "identity"], result.EnumerateObject().Select(property => property.Name));
        var identity = result.GetProperty("identity");
        Assert.Equal(["systemAssignedIdentity"], identity.EnumerateObject().Select(property => property.Name));
        Assert.Empty(identity.GetProperty("systemAssignedIdentity").EnumerateObject());
    }

    [Fact]
    public void WorkspaceIdentity_SerializesTrueAndNonNullValuesAndRoundTrips()
    {
        GrafanaWorkspace workspace = new(
            Name: "grafana-workspace",
            ResourceGroupName: null,
            SubscriptionId: null,
            Location: null,
            Sku: null,
            ProvisioningState: null,
            Endpoint: null,
            ZoneRedundancy: null,
            PublicNetworkAccess: null,
            GrafanaVersion: null,
            Identity: new()
            {
                SystemAssignedIdentity = new() { Enabled = true, TenantId = "", PrincipalId = null },
                UserAssignedIdentities = [new() { ClientId = "", PrincipalId = null }]
            },
            Tags: null);

        var json = JsonSerializer.Serialize(workspace, GrafanaJsonContext.Default.GrafanaWorkspace);

        Assert.Equal(
            """{"name":"grafana-workspace","identity":{"systemAssignedIdentity":{"enabled":true,"tenantId":""},"userAssignedIdentities":[{"clientId":""}]}}""",
            json);
        var roundTripped = JsonSerializer.Deserialize(json, GrafanaJsonContext.Default.GrafanaWorkspace);
        Assert.NotNull(roundTripped?.Identity?.SystemAssignedIdentity);
        Assert.True(roundTripped.Identity.SystemAssignedIdentity.Enabled);
        Assert.Equal("", roundTripped.Identity.SystemAssignedIdentity.TenantId);
        Assert.Equal("", Assert.Single(roundTripped.Identity.UserAssignedIdentities!).ClientId);

        GrafanaWorkspace withEmptyUserIdentities = workspace with
        {
            Identity = new() { UserAssignedIdentities = [] }
        };
        var emptyArrayJson = JsonSerializer.Serialize(withEmptyUserIdentities, GrafanaJsonContext.Default.GrafanaWorkspace);
        Assert.Equal(
            """{"name":"grafana-workspace","identity":{"userAssignedIdentities":[]}}""",
            emptyArrayJson);
    }

    [Fact]
    public void WorkspaceIdentity_RejectsInvalidBoolean()
    {
        const string json = """{"identity":{"systemAssignedIdentity":{"enabled":"true"}}}""";

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize(json, GrafanaJsonContext.Default.GrafanaWorkspace));
    }

    [Fact]
    public void ResultSchema_UsesCamelCaseAndIncludesTruncationFlag()
    {
        var schema = GrafanaJsonContext.Default.WorkspaceListCommandResult.GetJsonSchemaAsNode();
        var properties = schema["properties"]!.AsObject();

        Assert.Equal(["workspaces", "areResultsTruncated"], properties.Select(property => property.Key));
        Assert.Equal("boolean", properties["areResultsTruncated"]!["type"]!.GetValue<string>());
        var workspaceProperties = properties["workspaces"]!["items"]!["properties"]!.AsObject();
        Assert.Contains("resourceGroupName", workspaceProperties.Select(property => property.Key));
        Assert.Contains("subscriptionId", workspaceProperties.Select(property => property.Key));
    }

    [Fact]
    public async Task ExecuteAsync_WithTenant_PassesTenantToService()
    {
        // Arrange
        var expectedWorkspaces = new ResourceQueryResults<GrafanaWorkspace>(
        [
            new(
                Name : "grafana-workspace",
                ResourceGroupName : "rg-test",
                SubscriptionId : "sub123",
                Location : "West US",
                Sku: "Standard",
                ProvisioningState : "Succeeded",
                Endpoint : "https://grafana2.grafana.azure.com",
                ZoneRedundancy : "Disabled",
                PublicNetworkAccess : "Enabled",
                GrafanaVersion : "8.0",
                Identity : null,
                Tags : null
            )
        ], false);

        Service.ListWorkspacesAsync("sub123", Arg.Any<string?>(), "tenant456", Arg.Any<CancellationToken>())
            .Returns(expectedWorkspaces);

        // Act
        var response = await ExecuteCommandAsync("--subscription", "sub123", "--tenant", "tenant456");

        // Assert
        Assert.NotNull(response);
        Assert.NotNull(response.Results);
    }

    [Fact]
    public async Task ExecuteAsync_HandlesException_AndSetsException()
    {
        // Arrange
        var expectedError = "Test error. To mitigate this issue, please refer to the troubleshooting guidelines here at https://aka.ms/azmcp/troubleshooting.";
        var subscriptionId = "sub123";

        Service.ListWorkspacesAsync(subscriptionId, Arg.Any<string?>(), null, Arg.Any<CancellationToken>())
            .ThrowsAsync(new Exception("Test error"));

        // Act
        var response = await ExecuteCommandAsync("--subscription", subscriptionId);

        // Assert
        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.InternalServerError, response.Status);
        Assert.Equal(expectedError, response.Message);
    }

    [Fact]
    public async Task ExecuteAsync_WithResourceGroup_ForwardsResourceGroupToService()
    {
        // Arrange
        const string resourceGroup = "test-rg";
        Service.ListWorkspacesAsync(Arg.Any<string>(), Arg.Is(resourceGroup), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(new ResourceQueryResults<GrafanaWorkspace>([], false));

        // Act
        var response = await ExecuteCommandAsync("--subscription", "sub123", "--resource-group", resourceGroup);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.Status);
        await Service.Received(1).ListWorkspacesAsync(Arg.Any<string>(), Arg.Is(resourceGroup), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }
}
