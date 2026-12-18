// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using System.Text.Json.Schema;
using Azure.Core;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tools.FunctionApp.Commands;
using Azure.Mcp.Tools.FunctionApp.Commands.FunctionApp;
using Azure.Mcp.Tools.FunctionApp.Models;
using Azure.Mcp.Tools.FunctionApp.Services;
using Azure.ResourceManager.AppService;
using Azure.ResourceManager.AppService.Models;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Azure.Mcp.Tools.FunctionApp.Tests.FunctionApp;

public sealed class FunctionAppGetCommandTests : SubscriptionCommandUnitTestsBase<FunctionAppGetCommand, IFunctionAppService>
{
    [Theory]
    [InlineData("--subscription sub123")]
    [InlineData("--subscription sub123 --resource-group rg1 --function-app app1")]
    public async Task ExecuteAsync_SerializesCamelCaseAndPreservesNullProperties(string args)
    {
        Service.GetFunctionApp(
            Arg.Any<string>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .Returns([new("app1", null, null, null, null, null, null)]);

        var response = await ExecuteCommandAsync(args);

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.NotNull(response.Results);
        var output = JsonSerializer.SerializeToElement(response.Results);
        Assert.Equal(["functionApps"], output.EnumerateObject().Select(static property => property.Name));
        var app = Assert.Single(output.GetProperty("functionApps").EnumerateArray());
        Assert.Equal(["name", "resourceGroupName", "location", "appServicePlanName", "status", "defaultHostName", "tags"],
            app.EnumerateObject().Select(static property => property.Name));
        Assert.Equal("app1", app.GetProperty("name").GetString());
        Assert.All(app.EnumerateObject().Skip(1), static property => Assert.Equal(JsonValueKind.Null, property.Value.ValueKind));
    }

    [Fact]
    public async Task ExecuteAsync_SerializationPreservesExplicitNamesAndEmptyValues()
    {
        Service.GetFunctionApp(
            Arg.Any<string>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .Returns([
                new("app1", "rg1", "eastus", "plan1", "Running", "", new Dictionary<string, string>()),
                new("app2", "rg2", "westus", "plan2", "Stopped", "app2.azurewebsites.net",
                    new Dictionary<string, string> { ["Environment"] = "Production" })
            ]);

        var response = await ExecuteCommandAsync("--subscription sub123");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.NotNull(response.Results);
        var apps = JsonSerializer.SerializeToElement(response.Results).GetProperty("functionApps");
        var app = apps[0];
        Assert.Equal(["name", "resourceGroupName", "location", "appServicePlanName", "status", "defaultHostName", "tags"],
            app.EnumerateObject().Select(static property => property.Name));
        Assert.Equal("rg1", app.GetProperty("resourceGroupName").GetString());
        Assert.Equal("plan1", app.GetProperty("appServicePlanName").GetString());
        Assert.Equal("", app.GetProperty("defaultHostName").GetString());
        Assert.Empty(app.GetProperty("tags").EnumerateObject());
        Assert.Equal("Production", apps[1].GetProperty("tags").GetProperty("Environment").GetString());
    }

    [Fact]
    public void ResultSchema_PreservesCamelCaseAndExplicitPropertyNames()
    {
        var schema = FunctionAppJsonContext.Default.FunctionAppGetCommandResult.GetJsonSchemaAsNode();

        var properties = schema["properties"]!.AsObject();
        Assert.Equal(["functionApps"], properties.Select(static property => property.Key));
        var appProperties = properties["functionApps"]!["items"]!["properties"]!.AsObject();
        Assert.Equal(["name", "resourceGroupName", "location", "appServicePlanName", "status", "defaultHostName", "tags",
            "kind", "virtualNetworkSubnetId", "vnetRouteAllEnabled", "flexConsumption"],
            appProperties.Select(static property => property.Key));
    }

    [Fact]
    public void ToFunctionAppInfo_MapsVnetIntegrationAndFlexConsumptionConfig()
    {
        const string subnetId = "/subscriptions/sub123/resourceGroups/rg1/providers/Microsoft.Network/virtualNetworks/vnet1/subnets/functions-integration";
        var data = new WebSiteData(AzureLocation.EastUS)
        {
            Kind = "functionapp,linux",
            VirtualNetworkSubnetId = new ResourceIdentifier(subnetId),
            OutboundVnetRouting = new OutboundVnetRouting { IsAllTrafficEnabled = false },
            FunctionAppConfig = new FunctionAppConfig
            {
                DeploymentStorage = new FunctionAppStorage
                {
                    StorageType = FunctionAppStorageType.BlobContainer,
                    Value = new Uri("https://account1.blob.core.windows.net/deployments"),
                    Authentication = new FunctionAppStorageAuthentication
                    {
                        AuthenticationType = FunctionAppStorageAccountAuthenticationType.SystemAssignedIdentity
                    }
                },
                Runtime = new FunctionAppRuntime { Name = FunctionAppRuntimeName.DotnetIsolated, Version = "8.0" },
                ScaleAndConcurrency = new FunctionAppScaleAndConcurrency { MaximumInstanceCount = 40, InstanceMemoryMB = 2048 }
            }
        };

        var info = FunctionAppService.ToFunctionAppInfo(data);

        Assert.Equal("functionapp,linux", info.Kind);
        Assert.Equal(subnetId, info.VirtualNetworkSubnetId);
        Assert.Null(info.VnetRouteAllEnabled);
        Assert.NotNull(info.FlexConsumption);
        Assert.Equal("blobContainer", info.FlexConsumption.DeploymentStorageType);
        Assert.Equal("https://account1.blob.core.windows.net/deployments", info.FlexConsumption.DeploymentStorageUrl);
        Assert.Equal("SystemAssignedIdentity", info.FlexConsumption.DeploymentStorageAuthenticationType);
        Assert.Equal("dotnet-isolated", info.FlexConsumption.RuntimeName);
        Assert.Equal("8.0", info.FlexConsumption.RuntimeVersion);
        Assert.Equal(40, info.FlexConsumption.MaximumInstanceCount);
        Assert.Equal(2048, info.FlexConsumption.InstanceMemoryMB);
    }

    [Fact]
    public void ToFunctionAppInfo_ReturnsRouteAllAndNoFlexConfigForNonFlexApps()
    {
        var info = FunctionAppService.ToFunctionAppInfo(new WebSiteData(AzureLocation.EastUS)
        {
            Kind = "functionapp",
            OutboundVnetRouting = new OutboundVnetRouting { IsAllTrafficEnabled = true }
        });

        Assert.Null(info.FlexConsumption);
        Assert.Null(info.VirtualNetworkSubnetId);
        Assert.True(info.VnetRouteAllEnabled);
    }

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(null, true, true)]
    public void ToFunctionAppInfo_RouteAllReflectsApplicationTrafficAndAllTrafficOverride(bool? allTraffic, bool applicationTraffic, bool expected)
    {
        var info = FunctionAppService.ToFunctionAppInfo(new WebSiteData(AzureLocation.EastUS)
        {
            Kind = "functionapp",
            OutboundVnetRouting = new OutboundVnetRouting { IsAllTrafficEnabled = allTraffic, IsApplicationTrafficEnabled = applicationTraffic }
        });

        Assert.Equal(expected, info.VnetRouteAllEnabled);
    }

    [Theory]
    [InlineData("--subscription sub123", true)]
    [InlineData("--subscription sub123 --tenant tenant123", true)]
    [InlineData("", false)]
    public async Task ExecuteAsync_Listing_ValidatesInputCorrectly(string args, bool shouldSucceed)
    {
        // Arrange
        if (shouldSucceed)
        {
            var testFunctionApps = new List<FunctionAppInfo>
            {
                new("functionApp1", null, "eastus", "plan1", "Running", "functionapp1.azurewebsites.net", null),
                new("functionApp2", null, "westus", "plan2", "Stopped", "functionapp2.azurewebsites.net", null)
            };
            Service.GetFunctionApp(
                Arg.Any<string>(),
                Arg.Is<string?>(s => string.IsNullOrEmpty(s)),
                Arg.Is<string?>(s => string.IsNullOrEmpty(s)),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
                .Returns(testFunctionApps);
        }

        // Act
        var response = await ExecuteCommandAsync(args);

        // Assert
        Assert.Equal(shouldSucceed ? HttpStatusCode.OK : HttpStatusCode.BadRequest, response.Status);
        if (shouldSucceed)
        {
            Assert.NotNull(response.Results);
            Assert.Equal("Success", response.Message);
        }
        else
        {
            Assert.Contains("required", response.Message.ToLower());
        }
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsFunctionAppList()
    {
        // Arrange
        var expectedFunctionApps = new List<FunctionAppInfo>
        {
            new("functionApp1", "rg1", "eastus", "plan1", "Running", "functionapp1.azurewebsites.net", null),
            new("functionApp2", "rg2", "westus", "plan2", "Stopped", "functionapp2.azurewebsites.net", null)
        };
        Service.GetFunctionApp(
            Arg.Any<string>(),
            Arg.Is<string?>(s => string.IsNullOrEmpty(s)),
            Arg.Is<string?>(s => string.IsNullOrEmpty(s)),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .Returns(expectedFunctionApps);

        // Act
        var response = await ExecuteCommandAsync("--subscription sub123");

        // Assert
        // Verify the mock was called
        await Service.Received(1).GetFunctionApp(
            Arg.Any<string>(),
            Arg.Is<string?>(s => string.IsNullOrEmpty(s)),
            Arg.Is<string?>(s => string.IsNullOrEmpty(s)),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());

        var result = ValidateAndDeserializeResponse(response, FunctionAppJsonContext.Default.FunctionAppGetCommandResult);

        Assert.NotNull(result);
        Assert.Equal(expectedFunctionApps.Count, result.FunctionApps.Count);
        Assert.Equal(expectedFunctionApps[0].Name, result.FunctionApps[0].Name);
        Assert.Equal(expectedFunctionApps[0].ResourceGroupName, result.FunctionApps[0].ResourceGroupName);
        Assert.Equal(expectedFunctionApps[0].AppServicePlanName, result.FunctionApps[0].AppServicePlanName);
        Assert.Equal(expectedFunctionApps[0].Location, result.FunctionApps[0].Location);
        Assert.Equal(expectedFunctionApps[0].Status, result.FunctionApps[0].Status);
        Assert.Equal(expectedFunctionApps[0].DefaultHostName, result.FunctionApps[0].DefaultHostName);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsEmptyWhenNoFunctionApp()
    {
        // Arrange
        Service.GetFunctionApp(
            Arg.Any<string>(),
            Arg.Is<string?>(s => string.IsNullOrEmpty(s)),
            Arg.Is<string?>(s => string.IsNullOrEmpty(s)),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .Returns([]);

        // Act
        var response = await ExecuteCommandAsync("--subscription sub123");

        // Assert
        var result = ValidateAndDeserializeResponse(response, FunctionAppJsonContext.Default.FunctionAppGetCommandResult);

        Assert.Empty(result.FunctionApps);
        var output = JsonSerializer.SerializeToElement(response.Results);
        Assert.Empty(output.GetProperty("functionApps").EnumerateArray());
    }

    [Fact]
    public async Task ExecuteAsync_HandlesServiceErrors()
    {
        // Arrange
        Service.GetFunctionApp(
            Arg.Any<string>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .ThrowsAsync(new Exception("Test error"));

        // Act
        var response = await ExecuteCommandAsync("--subscription sub123");

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.Status);
        Assert.Contains("Test error", response.Message);
        Assert.Contains("troubleshooting", response.Message);
    }

    [Fact]
    public void Constructor_InitializesCommandCorrectly()
    {
        Assert.Equal("get", CommandDefinition.Name);
        Assert.NotNull(CommandDefinition.Description);
        Assert.NotEmpty(CommandDefinition.Description);
    }

    [Theory]
    [InlineData("--subscription sub123 --resource-group rg1 --function-app app1", true)]
    [InlineData("--subscription sub123 --function-app app1", true)]
    [InlineData("--resource-group rg1 --function-app app1", false)]
    public async Task ExecuteAsync_ValidatesInputCorrectly(string args, bool shouldSucceed)
    {
        if (shouldSucceed)
        {
            Service.GetFunctionApp(
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
                .Returns([new("app1", "rg1", "eastus", "plan1", "Running", "app1.azurewebsites.net", null)]);
        }

        var response = await ExecuteCommandAsync(args);

        Assert.Equal(shouldSucceed ? HttpStatusCode.OK : HttpStatusCode.BadRequest, response.Status);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsFunctionApp()
    {
        var expected = new FunctionAppInfo("app1", "rg1", "eastus", "plan1", "Running", "app1.azurewebsites.net", null);
        Service.GetFunctionApp(
            Arg.Any<string>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .Returns([expected]);

        var response = await ExecuteCommandAsync("--subscription sub123 --resource-group rg1 --function-app app1");

        var result = ValidateAndDeserializeResponse(response, FunctionAppJsonContext.Default.FunctionAppGetCommandResult);

        Assert.Equal(expected.Name, result.FunctionApps[0].Name);
        Assert.Equal(expected.ResourceGroupName, result.FunctionApps[0].ResourceGroupName);
    }

    [Fact]
    public async Task ExecuteAsync_WithoutResourceGroup_LooksUpFunctionAppByName()
    {
        Service.GetFunctionApp("sub123", "app1", Arg.Is<string?>(s => string.IsNullOrEmpty(s)), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns([new("app1", "rg1", "eastus", "plan1", "Running", "app1.azurewebsites.net", null)]);

        var response = await ExecuteCommandAsync("--subscription sub123 --function-app app1");

        var result = ValidateAndDeserializeResponse(response, FunctionAppJsonContext.Default.FunctionAppGetCommandResult);
        Assert.Equal("rg1", Assert.Single(result.FunctionApps).ResourceGroupName);
    }

    [Fact]
    public async Task ExecuteAsync_WithoutResourceGroup_ReturnsNotFoundMessage()
    {
        Service.GetFunctionApp(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new KeyNotFoundException("Function App 'app1' not found in subscription 'sub123'."));

        var response = await ExecuteCommandAsync("--subscription sub123 --function-app app1");

        Assert.Equal(HttpStatusCode.NotFound, response.Status);
        Assert.Contains("Function App 'app1' not found", response.Message);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsEmptyWhenNotFound()
    {
        Service.GetFunctionApp(
            Arg.Any<string>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .Returns((List<FunctionAppInfo>?)null);

        var response = await ExecuteCommandAsync("--subscription sub123 --resource-group rg1 --function-app app1");

        var result = ValidateAndDeserializeResponse(response, FunctionAppJsonContext.Default.FunctionAppGetCommandResult);
        Assert.Empty(result.FunctionApps);
    }
}
