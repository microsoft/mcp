// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Microsoft.Mcp.Tests;
using Microsoft.Mcp.Tests.Attributes;
using Microsoft.Mcp.Tests.Client;
using Microsoft.Mcp.Tests.Client.Helpers;
using Microsoft.Mcp.Tests.Generated.Models;
using Microsoft.Mcp.Tests.Helpers;
using Xunit;

namespace Azure.Mcp.Tools.FunctionApp.Tests;

public sealed class FunctionAppCommandTests(ITestOutputHelper output, TestProxyFixture fixture, LiveServerFixture liveServerFixture)
    : RecordedCommandTestsBase(output, fixture, liveServerFixture)
{
    public override List<BodyKeySanitizer> BodyKeySanitizers =>
    [
        ..base.BodyKeySanitizers,
        new BodyKeySanitizer(new BodyKeySanitizerBody("$..properties.customDomainVerificationId")),
        new BodyKeySanitizer(new BodyKeySanitizerBody("$..properties.inboundIpAddress")),
        new BodyKeySanitizer(new BodyKeySanitizerBody("$..properties.possibleInboundIpAddresses")),
        new BodyKeySanitizer(new BodyKeySanitizerBody("$..properties.inboundIpv6Address")),
        new BodyKeySanitizer(new BodyKeySanitizerBody("$..properties.possibleInboundIpv6Addresses")),
        new BodyKeySanitizer(new BodyKeySanitizerBody("$..properties.ftpsHostName")),
        new BodyKeySanitizer(new BodyKeySanitizerBody("$..properties.outboundIpAddresses")),
        new BodyKeySanitizer(new BodyKeySanitizerBody("$..properties.possibleOutboundIpAddresses")),
        new BodyKeySanitizer(new BodyKeySanitizerBody("$..properties.outboundIpv6Addresses")),
        new BodyKeySanitizer(new BodyKeySanitizerBody("$..properties.possibleOutboundIpv6Addresses")),
        new BodyKeySanitizer(new BodyKeySanitizerBody("$..properties.homeStamp")),
    ];

    [Fact]
    public async Task Should_list_function_apps_by_subscription()
    {
        var result = await CallToolAsync(
            "functionapp_get",
            new()
            {
                { "subscription", Settings.SubscriptionId }
            });

        var functionApps = result.AssertProperty("functionApps");
        Assert.Equal(JsonValueKind.Array, functionApps.ValueKind);

        Assert.True(functionApps.GetArrayLength() >= 2, "Expected at least two Function Apps in the test environment");

        foreach (var functionApp in functionApps.EnumerateArray())
        {
            Assert.Equal(JsonValueKind.Object, functionApp.ValueKind);

            var nameProperty = functionApp.AssertProperty("name");
            Assert.False(string.IsNullOrEmpty(nameProperty.GetString()));

            var rgProperty = functionApp.AssertProperty("resourceGroupName");
            Assert.False(string.IsNullOrEmpty(rgProperty.GetString()));

            var aspProperty = functionApp.AssertProperty("appServicePlanName");
            Assert.False(string.IsNullOrEmpty(aspProperty.GetString()));

            if (functionApp.TryGetProperty("location", out var locationProperty))
            {
                Assert.False(string.IsNullOrEmpty(locationProperty.GetString()));
            }

            if (functionApp.TryGetProperty("status", out var statusProperty))
            {
                Assert.False(string.IsNullOrEmpty(statusProperty.GetString()));
            }
        }
    }

    [Fact]
    [LiveTestOnly]
    public async Task Should_handle_empty_subscription_gracefully()
    {
        // An empty subscription falls back to the default subscription, and the function app
        // is then looked up by name across that subscription, returning either the app or a not-found error.
        var result = await CallToolAsync(
            "functionapp_get",
            new()
            {
                { "subscription", "" },
                { "function-app", Settings.ResourceBaseName }
            });

        Assert.True(result.HasValue);
        Assert.True(result.Value.TryGetProperty("functionApps", out _) || result.Value.TryGetProperty("message", out _));
    }

    [Fact]
    public async Task Should_handle_invalid_subscription_gracefully()
    {
        var result = await CallToolAsync(
            "functionapp_get",
            new()
            {
                { "subscription", "not-a-real-sub" }
            });

        Assert.True(result.HasValue);
        var errorDetails = result.Value;
        errorDetails.AssertProperty("message");
        var typeProperty = errorDetails.AssertProperty("type");
        Assert.Equal("KeyNotFoundException", typeProperty.GetString());
    }

    [Fact]
    [LiveTestOnly]
    public async Task Should_get_function_app_without_resource_group()
    {
        // These live tests are intentional: without them, no tests run in Live mode and the runner exits 
        // with code 8 (a failure). We don't want to treat 8 as success, since that could hide a real bug
        // where tests were never added.
        var listResult = await CallToolAsync(
            "functionapp_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName }
            });
        var name = listResult.AssertProperty("functionApps").EnumerateArray().First().AssertProperty("name").GetString();

        var result = await CallToolAsync(
            "functionapp_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "function-app", name }
            });

        var functionApp = Assert.Single(result.AssertProperty("functionApps").EnumerateArray());
        Assert.Equal(name, functionApp.AssertProperty("name").GetString());
        Assert.Equal(Settings.ResourceGroupName, functionApp.AssertProperty("resourceGroupName").GetString(), ignoreCase: true);
    }

    [Fact]
    [LiveTestOnly]
    public async Task Should_return_not_found_for_unknown_function_app_without_resource_group()
    {
        var result = await CallToolAsync(
            "functionapp_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "function-app", "nonexistent-functionapp" }
            });

        Assert.True(result.HasValue);
        result.Value.AssertProperty("message");
        Assert.Equal("KeyNotFoundException", result.Value.AssertProperty("type").GetString());
    }

    [Fact]
    public async Task Should_get_specific_function_app()
    {
        // List to obtain a real function app and its resource group
        var listResult = await CallToolAsync(
            "functionapp_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName }
            });

        var functionApps = listResult.AssertProperty("functionApps");
        Assert.True(functionApps.GetArrayLength() > 0, "Expected at least one Function App for get command test");

        var first = functionApps.EnumerateArray().First();
        var name = RegisterOrRetrieveVariable("functionAppName", first.AssertProperty("name").GetString()!);
        if (TestMode == TestMode.Playback)
        {
            name = string.Concat("Sanitized", name.AsSpan(name.IndexOf('-')));
        }
        var resourceGroup = first.AssertProperty("resourceGroupName").GetString();

        var getResult = await CallToolAsync(
            "functionapp_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", resourceGroup },
                { "function-app", name }
            });

        functionApps = getResult.AssertProperty("functionApps");
        Assert.Equal(JsonValueKind.Array, functionApps.ValueKind);
        Assert.Single(functionApps.EnumerateArray());

        var functionApp = functionApps.EnumerateArray().First();
        Assert.Equal(JsonValueKind.Object, functionApp.ValueKind);

        Assert.Equal(TestMode == TestMode.Playback ? "Sanitized" : name, functionApp.AssertProperty("name").GetString());
        Assert.Equal(resourceGroup, functionApp.AssertProperty("resourceGroupName").GetString());
        // Common useful properties
        if (functionApp.TryGetProperty("location", out var loc))
        {
            Assert.False(string.IsNullOrWhiteSpace(loc.GetString()));
        }
    }

    [Fact]
    public async Task Should_handle_nonexistent_function_app_gracefully()
    {
        var result = await CallToolAsync(
            "functionapp_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", "nonexistent-rg" },
                { "function-app", "nonexistent-functionapp" }
            });

        Assert.True(result.HasValue);
        var errorDetails = result.Value;
        errorDetails.AssertProperty("message");
        var typeProperty = errorDetails.AssertProperty("type");
        Assert.Equal("RequestFailedException", typeProperty.GetString());
    }

    [Fact]
    public async Task Should_validate_required_parameters_for_get_command()
    {
        // Missing subscription with resource-group and function-app falls back to default subscription
        // but resource group 'rg-test' doesn't exist, resulting in an error
        var missingSub = await CallToolAsync(
            "functionapp_get",
            new()
            {
                { "resource-group", "rg-test" },
                { "function-app", "name-test" }
            },
        resultProcessor: e => e.TryGetProperty("status", out var property) ? property : null);
        Assert.True(missingSub.HasValue);
        Assert.Equal(400, missingSub.Value.GetInt32());
    }
}
