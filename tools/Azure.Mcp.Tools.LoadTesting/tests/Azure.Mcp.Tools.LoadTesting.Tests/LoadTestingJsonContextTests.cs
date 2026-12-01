// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text;
using System.Text.Json;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Tools.LoadTesting.Commands;
using Azure.Mcp.Tools.LoadTesting.Commands.LoadTest;
using Azure.Mcp.Tools.LoadTesting.Commands.LoadTestResource;
using Azure.Mcp.Tools.LoadTesting.Commands.LoadTestRun;
using Azure.Mcp.Tools.LoadTesting.Models.LoadTest;
using Azure.Mcp.Tools.LoadTesting.Models.LoadTestResource;
using Azure.Mcp.Tools.LoadTesting.Models.LoadTestRun;
using Azure.Mcp.Tools.LoadTesting.Services;
using Microsoft.Mcp.Core.Models.Command;
using Xunit;

namespace Azure.Mcp.Tools.LoadTesting.Tests;

public class LoadTestingJsonContextTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TestResults_UseCamelCaseAndOmitNestedNulls(bool create)
    {
        var test = new Test
        {
            TestId = "test-1",
            EnvironmentVariables = new() { ["KeepThisCase"] = "value" },
            LoadTestConfiguration = new()
            {
                OptionalLoadTestConfig = new() { VirtualUsers = 0, EndpointUrl = null }
            }
        };

        var result = create
            ? SerializeResult(new TestCreateCommand.TestCreateCommandResult(test),
                LoadTestJsonContext.Default.TestCreateCommandResult, "test")
            : SerializeResult(new TestGetCommand.TestGetCommandResult(test),
                LoadTestJsonContext.Default.TestGetCommandResult, "test");

        Assert.Equal("test-1", result.GetProperty("testId").GetString());
        Assert.Equal("value", result.GetProperty("environmentVariables").GetProperty("KeepThisCase").GetString());
        Assert.False(result.GetProperty("publicIPDisabled").GetBoolean());
        Assert.Equal("", result.GetProperty("description").GetString());
        var configuration = result.GetProperty("loadTestConfiguration");
        Assert.False(configuration.GetProperty("splitAllCSVs").GetBoolean());
        Assert.False(configuration.GetProperty("quickStartTest").GetBoolean());
        var optional = configuration.GetProperty("optionalLoadTestConfig");
        Assert.Equal(0, optional.GetProperty("virtualUsers").GetInt32());
        Assert.False(optional.TryGetProperty("duration", out _));
        Assert.False(optional.TryGetProperty("endpointUrl", out _));
        var artifacts = result.GetProperty("inputArtifacts");
        Assert.False(artifacts.TryGetProperty("testScriptFileInfo", out _));
        Assert.Empty(artifacts.GetProperty("additionalFileInfo").EnumerateArray());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ResourceResults_UseCamelCaseForWrapperAndMetadata(bool create)
    {
        var resource = new TestResource
        {
            Id = "resource-1",
            Name = "load-testing",
            Location = null,
            DataPlaneUri = "example.cus.loadtesting.azure.com",
            ProvisioningState = null
        };

        var result = create
            ? SerializeResult(new TestResourceCreateCommand.TestResourceCreateCommandResult(resource),
                LoadTestJsonContext.Default.TestResourceCreateCommandResult, "loadTest")
            : SerializeResult(new TestResourceListCommand.TestResourceListCommandResult([resource]),
                LoadTestJsonContext.Default.TestResourceListCommandResult, "loadTest")[0];

        Assert.Equal(["id", "name", "dataPlaneUri"], result.EnumerateObject().Select(property => property.Name));
        Assert.Equal("resource-1", result.GetProperty("id").GetString());
        Assert.Equal("load-testing", result.GetProperty("name").GetString());
        Assert.Equal("example.cus.loadtesting.azure.com", result.GetProperty("dataPlaneUri").GetString());

        JsonTypeInfo typeInfo = create
            ? LoadTestJsonContext.Default.TestResourceCreateCommandResult
            : LoadTestJsonContext.Default.TestResourceListCommandResult;
        var resourceSchema = JsonSchemaExporter.GetJsonSchemaAsNode(typeInfo)["properties"]!["loadTest"]!;
        if (!create)
        {
            resourceSchema = resourceSchema["items"]!;
        }
        Assert.Equal(["id", "name", "location", "dataPlaneUri", "provisioningState"],
            resourceSchema["properties"]!.AsObject().Select(property => property.Key));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RunResults_OmitNullsAndPreserveZeroAndEmptyString(bool create)
    {
        var run = new TestRun
        {
            TestId = "test-1",
            TestRunId = "run-1",
            Description = null,
            Duration = 0,
            VirtualUsers = null,
            DisplayName = ""
        };

        var result = create
            ? SerializeResult(new TestRunCreateOrUpdateCommand.TestRunCreateOrUpdateCommandResult(run),
                LoadTestJsonContext.Default.TestRunCreateOrUpdateCommandResult, "testRun")
            : SerializeResult(new TestRunGetCommand.TestRunGetCommandResult([run]),
                LoadTestJsonContext.Default.TestRunGetCommandResult, "testRuns")[0];

        Assert.Equal("test-1", result.GetProperty("testId").GetString());
        Assert.Equal("run-1", result.GetProperty("testRunId").GetString());
        Assert.Equal(0, result.GetProperty("duration").GetInt32());
        Assert.Equal("", result.GetProperty("displayName").GetString());
        Assert.False(result.TryGetProperty("description", out _));
        Assert.False(result.TryGetProperty("virtualUsers", out _));
        Assert.False(result.TryGetProperty("startDateTime", out _));
        Assert.False(result.TryGetProperty("endDateTime", out _));
    }

    [Theory]
    [InlineData(RequestDataLevel.NONE, 0, false)]
    [InlineData(RequestDataLevel.ERRORS, 1, true)]
    public void TestRunRequest_PreservesServiceRequestBytes(RequestDataLevel level, int serializedLevel, bool debug)
    {
        var request = new TestRunRequest
        {
            TestId = "test-1",
            DisplayName = "run",
            EnvironmentVariables = new Dictionary<string, string> { ["KeepThisCase"] = "value" },
            DebugLogsEnabled = debug,
            RequestDataLevel = level
        };
        var expected = $$"""{"testId":"test-1","displayName":"run","secrets":{},"certificate":null,"environmentVariables":{"KeepThisCase":"value"},"description":null,"loadTestConfiguration":{"engineInstances":1,"splitAllCSVs":false,"quickStartTest":false,"optionalLoadTestConfig":null},"debugLogsEnabled":{{debug.ToString().ToLowerInvariant()}},"requestDataLevel":{{serializedLevel}}}""";

        Assert.Equal(Encoding.UTF8.GetBytes(expected),
            JsonSerializer.SerializeToUtf8Bytes(request, LoadTestingServiceJsonContext.Default.TestRunRequest));
    }

    [Fact]
    public void TestRequestPayload_PreservesServiceRequestBytes()
    {
        var request = new TestRequestPayload
        {
            TestId = "test-1",
            DisplayName = "test",
            Description = null,
            LoadTestConfiguration = new()
            {
                QuickStartTest = true,
                OptionalLoadTestConfig = new()
                {
                    Duration = 1200,
                    EndpointUrl = "https://example.com",
                    RampUpTime = 60,
                    VirtualUsers = 50
                }
            }
        };
        const string expected = """{"testId":"test-1","description":null,"displayName":"test","loadTestConfiguration":{"engineInstances":1,"splitAllCSVs":false,"quickStartTest":true,"optionalLoadTestConfig":{"duration":1200,"endpointUrl":"https://example.com","maxResponseTimeInMs":null,"rampUpTime":60,"requestsPerSecond":null,"virtualUsers":50}},"kind":"URL","secrets":{},"certificate":null,"environmentVariables":{},"passFailCriteria":{"passFailMetrics":{},"passFailServerMetrics":{}},"autoStopCriteria":{"autoStopDisabled":false,"errorRate":90,"errorRateTimeWindowInSeconds":60,"maximumVirtualUsersPerEngine":5000},"subnetId":null,"publicIPDisabled":false,"keyvaultReferenceIdentityType":"SystemAssigned","keyvaultReferenceIdentityId":null,"metricsReferenceIdentityType":"SystemAssigned","metricsReferenceIdentityId":null,"engineBuiltinIdentityType":"None","engineBuiltinIdentityIds":null}""";

        Assert.Equal(Encoding.UTF8.GetBytes(expected),
            JsonSerializer.SerializeToUtf8Bytes(request, LoadTestingServiceJsonContext.Default.TestRequestPayload));
    }

    private static JsonElement SerializeResult<T>(T result, JsonTypeInfo<T> typeInfo, string propertyName)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            ResponseResult.Create(result, typeInfo).Write(writer);
        }

        using var document = JsonDocument.Parse(stream.ToArray());
        Assert.Equal(propertyName, Assert.Single(document.RootElement.EnumerateObject()).Name);
        var schema = JsonSchemaExporter.GetJsonSchemaAsNode(typeInfo);
        Assert.Equal(propertyName, Assert.Single(schema["properties"]!.AsObject()).Key);
        return document.RootElement.GetProperty(propertyName).Clone();
    }
}
