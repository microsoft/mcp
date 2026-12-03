// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text;
using System.Text.Json;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Tools.Extension.Commands;
using Azure.Mcp.Tools.Extension.Models;
using Microsoft.Mcp.Core.Models.Command;
using Xunit;

namespace Azure.Mcp.Tools.Extension.Tests;

public sealed class ExtensionJsonContextTests
{
    [Fact]
    public void CliGenerateResult_UsesCamelCaseAndWritesNulls()
    {
        AssertResult(new CliGenerateResult("az group list", "az"), ExtensionJsonContext.Default.CliGenerateResult,
            """{"command":"az group list","cliType":"az"}""");
        AssertResult(new CliGenerateResult(null!, "az"), ExtensionJsonContext.Default.CliGenerateResult,
            """{"command":null,"cliType":"az"}""");
    }

    [Fact]
    public void CliInstallResult_UsesCamelCaseAndWritesNulls()
    {
        AssertResult(new CliInstallResult("Install Azure CLI", "az"), ExtensionJsonContext.Default.CliInstallResult,
            """{"installationInstructions":"Install Azure CLI","cliType":"az"}""");
        AssertResult(new CliInstallResult(null!, "az"), ExtensionJsonContext.Default.CliInstallResult,
            """{"installationInstructions":null,"cliType":"az"}""");
    }

    [Fact]
    public void AzqrReportResult_UsesCamelCaseAndRetainsNullsAndEmptyStrings()
    {
        AssertResult(new AzqrReportResult("report.xlsx", "report.json", ""), ExtensionJsonContext.Default.AzqrReportResult,
            """{"xlsxReportPath":"report.xlsx","jsonReportPath":"report.json","stdout":""}""");
        AssertResult(new AzqrReportResult(null!, "report.json", null!), ExtensionJsonContext.Default.AzqrReportResult,
            """{"xlsxReportPath":null,"jsonReportPath":"report.json","stdout":null}""");
    }

    [Theory]
    [InlineData("generate", new[] { "command", "cliType" })]
    [InlineData("install", new[] { "installationInstructions", "cliType" })]
    [InlineData("azqr", new[] { "xlsxReportPath", "jsonReportPath", "stdout" })]
    public void ResultSchema_UsesSerializedPropertyNames(string command, string[] expectedProperties)
    {
        JsonTypeInfo typeInfo = command switch
        {
            "generate" => ExtensionJsonContext.Default.CliGenerateResult,
            "install" => ExtensionJsonContext.Default.CliInstallResult,
            "azqr" => ExtensionJsonContext.Default.AzqrReportResult,
            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };

        var schema = JsonSchemaExporter.GetJsonSchemaAsNode(typeInfo);

        Assert.Contains("object", schema["type"]!.AsArray().Select(type => type!.GetValue<string>()));
        Assert.Equal(expectedProperties, schema["properties"]!.AsObject().Select(property => property.Key));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public void AzureCliGenerateRequest_PreservesExternalWireContract(bool? enableParameterInjection)
    {
        var request = new AzureCliGenerateRequest("list resources", [new("previous question", "user")], enableParameterInjection);
        var json = JsonSerializer.SerializeToElement(request, ExtensionJsonContext.Default.AzureCliGenerateRequest);

        Assert.Equal(new[] { "question", "history", "enable_parameter_injection" }, json.EnumerateObject().Select(property => property.Name));
        Assert.Equal("list resources", json.GetProperty("question").GetString());
        var history = json.GetProperty("history")[0];
        Assert.Equal("previous question", history.GetProperty("content").GetString());
        Assert.Equal("user", history.GetProperty("role").GetString());
        var flag = json.GetProperty("enable_parameter_injection");
        if (enableParameterInjection.HasValue)
        {
            Assert.Equal(enableParameterInjection.Value, flag.GetBoolean());
        }
        else
        {
            Assert.Equal(JsonValueKind.Null, flag.ValueKind);
        }
    }

    [Fact]
    public void AzureCliGenerateRequest_WritesNullProperties()
    {
        var request = new AzureCliGenerateRequest(null!, [new(null!, null!)], null);
        var json = JsonSerializer.Serialize(request, ExtensionJsonContext.Default.AzureCliGenerateRequest);

        Assert.Equal("""{"question":null,"history":[{"content":null,"role":null}],"enable_parameter_injection":null}""", json);
    }

    [Fact]
    public void JsonElement_PreservesOpaquePayloadNamesAndDefaultValues()
    {
        const string payload = """{"External_Name":null,"enabled":false,"count":0}""";
        using var document = JsonDocument.Parse(payload);

        AssertResult(document.RootElement, ExtensionJsonContext.Default.JsonElement, payload);
    }

    private static void AssertResult<T>(T result, JsonTypeInfo<T> typeInfo, string expectedJson)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            ResponseResult.Create(result, typeInfo).Write(writer);
        }

        Assert.Equal(expectedJson, Encoding.UTF8.GetString(stream.ToArray()));
    }
}
