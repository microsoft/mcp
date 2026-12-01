// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Tools.AppService.Commands;
using Azure.Mcp.Tools.AppService.Commands.Database;
using Azure.Mcp.Tools.AppService.Commands.Webapp;
using Azure.Mcp.Tools.AppService.Commands.Webapp.Deployment;
using Azure.Mcp.Tools.AppService.Commands.Webapp.Diagnostic;
using Azure.Mcp.Tools.AppService.Commands.Webapp.Settings;
using Azure.Mcp.Tools.AppService.Models;
using Azure.ResourceManager.AppService.Models;
using Xunit;

namespace Azure.Mcp.Tools.AppService.Tests.Commands;

public sealed class AppServiceJsonContextTests()
{
    public static TheoryData<JsonTypeInfo, object, string> Results => new()
    {
        { AppServiceJsonContext.Default.AppSettingsGetResult, new AppSettingsGetCommand.AppSettingsGetResult(new Dictionary<string, string> { ["CUSTOM_SETTING"] = "value" }), "appSettings" },
        { AppServiceJsonContext.Default.AppSettingsUpdateResult, new AppSettingsUpdateCommand.AppSettingsUpdateResult("Updated"), "updateStatus" },
        { AppServiceJsonContext.Default.DatabaseAddResult, new DatabaseAddCommand.DatabaseAddResult(new()), "connectionInfo" },
        { AppServiceJsonContext.Default.DeploymentGetResult, new DeploymentGetCommand.DeploymentGetResult([]), "deployments" },
        { AppServiceJsonContext.Default.DetectorDiagnoseResult, new DetectorDiagnoseCommand.DetectorDiagnoseResult(new([], new("id", "name", "type", null, null, null))), "diagnoses" },
        { AppServiceJsonContext.Default.DetectorListResult, new DetectorListCommand.DetectorListResult([]), "detectors" },
        { AppServiceJsonContext.Default.WebappChangeStateResult, new WebappChangeStateCommand.WebappChangeStateResult("Stopped"), "stateChangeStatus" },
        { AppServiceJsonContext.Default.WebappGetResult, new WebappGetCommand.WebappGetResult([]), "webapps" }
    };

    [Theory]
    [MemberData(nameof(Results))]
    public void Results_UseCamelCaseInPayloadAndSchema(JsonTypeInfo typeInfo, object result, string propertyName)
    {
        var json = JsonSerializer.SerializeToElement(result, typeInfo);
        Assert.Equal(propertyName, Assert.Single(json.EnumerateObject()).Name);

        var schema = typeInfo.GetJsonSchemaAsNode();
        Assert.Equal(propertyName, Assert.Single(schema["properties"]!.AsObject()).Key);
    }

    [Fact]
    public void NestedResults_OmitNullsAndPreserveFalseZeroAndDictionaryKeys()
    {
        var deployment = new DeploymentGetCommand.DeploymentGetResult(
            [new("id", "type", "kind", false, 0, "author", "deployer", null, null)]);
        var json = JsonSerializer.SerializeToElement(deployment, AppServiceJsonContext.Default.DeploymentGetResult)
            .GetProperty("deployments")[0];
        Assert.False(json.GetProperty("active").GetBoolean());
        Assert.Equal(0, json.GetProperty("status").GetInt32());
        Assert.False(json.TryGetProperty("startTime", out _));
        Assert.False(json.TryGetProperty("endTime", out _));

        var webapps = new WebappGetCommand.WebappGetResult(
            [new("name", "type", "location", "kind", false, "Stopped", "rg", [], null, "sku")]);
        json = JsonSerializer.SerializeToElement(webapps, AppServiceJsonContext.Default.WebappGetResult)
            .GetProperty("webapps")[0];
        Assert.False(json.GetProperty("enabled").GetBoolean());
        Assert.False(json.TryGetProperty("lastModifiedTimeUtc", out _));

        var connection = new DatabaseAddCommand.DatabaseAddResult(new DatabaseConnectionInfo());
        json = JsonSerializer.SerializeToElement(connection, AppServiceJsonContext.Default.DatabaseAddResult);
        Assert.False(json.GetProperty("connectionInfo").GetProperty("isConfigured").GetBoolean());

        var settings = new AppSettingsGetCommand.AppSettingsGetResult(new Dictionary<string, string> { ["CUSTOM_SETTING"] = "value" });
        json = JsonSerializer.SerializeToElement(settings, AppServiceJsonContext.Default.AppSettingsGetResult);
        Assert.Equal("value", json.GetProperty("appSettings").GetProperty("CUSTOM_SETTING").GetString());
    }

    [Fact]
    public void DiagnosticResults_ApplyOutputPolicyToNestedSdkModels()
    {
        var result = new DetectorDiagnoseCommand.DetectorDiagnoseResult(new(
            [new DiagnosticDataset { Table = new DataTableResponseObject() }],
            new DetectorDetails("id", "name", "type", null, null, null)));

        var diagnoses = JsonSerializer.SerializeToElement(result, AppServiceJsonContext.Default.DetectorDiagnoseResult)
            .GetProperty("diagnoses");
        var dataset = diagnoses.GetProperty("datasets")[0];
        Assert.Equal(JsonValueKind.Object, dataset.GetProperty("table").ValueKind);
        Assert.False(dataset.TryGetProperty("Table", out _));
        Assert.False(dataset.TryGetProperty("renderingProperties", out _));
        Assert.Equal(["id", "name", "type"], diagnoses.GetProperty("detector").EnumerateObject().Select(static p => p.Name));

        var schema = AppServiceJsonContext.Default.DetectorDiagnoseResult.GetJsonSchemaAsNode();
        var datasetProperties = schema["properties"]!["diagnoses"]!["properties"]!["datasets"]!["items"]!["properties"]!.AsObject();
        Assert.True(datasetProperties.ContainsKey("table"));
        Assert.False(datasetProperties.ContainsKey("Table"));
    }
}
