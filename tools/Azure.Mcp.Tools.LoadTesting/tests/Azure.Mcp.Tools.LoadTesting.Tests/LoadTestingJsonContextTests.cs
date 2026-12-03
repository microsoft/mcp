// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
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
    [Fact]
    public void TestResults_MatchPreMigrationSerialization()
    {
        var test = CreateTest();

        AssertMatchesLegacy(new TestCreateCommand.TestCreateCommandResult(test),
            LoadTestJsonContext.Default.TestCreateCommandResult, LegacyLoadTestJsonContext.Default.TestCreateCommandResult);
        var json = AssertMatchesLegacy(new TestGetCommand.TestGetCommandResult(test),
            LoadTestJsonContext.Default.TestGetCommandResult, LegacyLoadTestJsonContext.Default.TestGetCommandResult);

        var result = json.GetProperty("Test");
        Assert.False(result.GetProperty("publicIPDisabled").GetBoolean());
        Assert.Equal("", result.GetProperty("description").GetString());
        var optional = result.GetProperty("loadTestConfiguration").GetProperty("optionalLoadTestConfig");
        Assert.Equal(0, optional.GetProperty("virtualUsers").GetInt32());
        Assert.Equal(JsonValueKind.Null, optional.GetProperty("duration").ValueKind);
        Assert.Equal(JsonValueKind.Null, optional.GetProperty("endpointUrl").ValueKind);
        var artifacts = result.GetProperty("inputArtifacts");
        Assert.Equal(JsonValueKind.Null, artifacts.GetProperty("testScriptFileInfo").ValueKind);
        Assert.Equal(JsonValueKind.Null, artifacts.GetProperty("additionalFileInfo")[0].GetProperty("expireDateTime").ValueKind);
    }

    [Fact]
    public void ResourceResults_MatchPreMigrationSerialization()
    {
        var resource = new TestResource
        {
            Id = "resource-1",
            Name = "",
            Location = null,
            DataPlaneUri = "example.cus.loadtesting.azure.com",
            ProvisioningState = null
        };

        var created = AssertMatchesLegacy(new TestResourceCreateCommand.TestResourceCreateCommandResult(resource),
            LoadTestJsonContext.Default.TestResourceCreateCommandResult, LegacyLoadTestJsonContext.Default.TestResourceCreateCommandResult);
        AssertMatchesLegacy(new TestResourceListCommand.TestResourceListCommandResult([resource]),
            LoadTestJsonContext.Default.TestResourceListCommandResult, LegacyLoadTestJsonContext.Default.TestResourceListCommandResult);
        AssertMatchesLegacy(new TestResourceListCommand.TestResourceListCommandResult([]),
            LoadTestJsonContext.Default.TestResourceListCommandResult, LegacyLoadTestJsonContext.Default.TestResourceListCommandResult);

        Assert.Equal("""{"LoadTest":{"Id":"resource-1","Name":"","Location":null,"DataPlaneUri":"example.cus.loadtesting.azure.com","ProvisioningState":null}}""",
            created.GetRawText());
    }

    [Fact]
    public void RunResults_MatchPreMigrationSerialization()
    {
        var run = new TestRun
        {
            TestId = "test-1",
            TestRunId = "run-1",
            Description = null,
            Duration = 0,
            VirtualUsers = null,
            DisplayName = "",
            StartDateTime = DateTimeOffset.Parse("2026-01-01T00:00:00Z")
        };

        var created = AssertMatchesLegacy(new TestRunCreateOrUpdateCommand.TestRunCreateOrUpdateCommandResult(run),
            LoadTestJsonContext.Default.TestRunCreateOrUpdateCommandResult, LegacyLoadTestJsonContext.Default.TestRunCreateOrUpdateCommandResult);
        AssertMatchesLegacy(new TestRunGetCommand.TestRunGetCommandResult([run, new TestRun()]),
            LoadTestJsonContext.Default.TestRunGetCommandResult, LegacyLoadTestJsonContext.Default.TestRunGetCommandResult);

        var result = created.GetProperty("TestRun");
        Assert.Equal(0, result.GetProperty("duration").GetInt32());
        Assert.Equal("", result.GetProperty("displayName").GetString());
        Assert.Equal(JsonValueKind.Null, result.GetProperty("description").ValueKind);
        Assert.Equal(JsonValueKind.Null, result.GetProperty("virtualUsers").ValueKind);
        Assert.Equal(JsonValueKind.Null, result.GetProperty("endDateTime").ValueKind);
    }

    [Fact]
    public void NullWrapperResults_MatchPreMigrationSerialization()
    {
        AssertMatchesLegacy(new TestGetCommand.TestGetCommandResult(null!),
            LoadTestJsonContext.Default.TestGetCommandResult, LegacyLoadTestJsonContext.Default.TestGetCommandResult);
        AssertMatchesLegacy(new TestResourceListCommand.TestResourceListCommandResult(null!),
            LoadTestJsonContext.Default.TestResourceListCommandResult, LegacyLoadTestJsonContext.Default.TestResourceListCommandResult);
        var runs = AssertMatchesLegacy(new TestRunGetCommand.TestRunGetCommandResult(null!),
            LoadTestJsonContext.Default.TestRunGetCommandResult, LegacyLoadTestJsonContext.Default.TestRunGetCommandResult);

        Assert.Equal("""{"TestRuns":null}""", runs.GetRawText());
    }

    private static Test CreateTest()
    {
        var test = new Test
        {
            TestId = "test-1",
            Description = "",
            Kind = null!,
            EnvironmentVariables = new() { ["KeepThisCase"] = "value" },
            LoadTestConfiguration = new()
            {
                OptionalLoadTestConfig = new() { VirtualUsers = 0, EndpointUrl = null }
            }
        };
        test.InputArtifacts.AdditionalFileInfo!.Add(new AdditionalFileInfo { FileName = null, Url = "" });
        return test;
    }

    private static JsonElement AssertMatchesLegacy<T>(T result, JsonTypeInfo<T> typeInfo, JsonTypeInfo<T> legacyTypeInfo)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            ResponseResult.Create(result, typeInfo).Write(writer);
        }

        var actual = stream.ToArray();
        Assert.Equal(Encoding.UTF8.GetString(JsonSerializer.SerializeToUtf8Bytes(result, legacyTypeInfo)), Encoding.UTF8.GetString(actual));
        Assert.True(JsonNode.DeepEquals(JsonSchemaExporter.GetJsonSchemaAsNode(legacyTypeInfo), JsonSchemaExporter.GetJsonSchemaAsNode(typeInfo)));

        using var document = JsonDocument.Parse(actual);
        return document.RootElement.Clone();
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
}
