// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tools.SignalR.Commands;
using Azure.Mcp.Tools.SignalR.Commands.Runtime;
using Azure.Mcp.Tools.SignalR.Models;
using Azure.Mcp.Tools.SignalR.Services;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Azure.Mcp.Tools.SignalR.Tests.Runtime;

public class RuntimeGetCommandTests : SubscriptionCommandUnitTestsBase<RuntimeGetCommand, ISignalRService>
{
    [Fact]
    public void Constructor_InitializesCommandCorrectly()
    {
        Assert.Equal("get", CommandDefinition.Name);
        Assert.NotNull(CommandDefinition.Description);
        Assert.NotEmpty(CommandDefinition.Description);
    }

    [Theory]
    [InlineData("--subscription sub1", true)]
    [InlineData("--subscription sub1 --resource-group rg1", true)] // signalr is optional
    [InlineData("--subscription sub1 --resource-group rg1 --signalr s1", true)] // all provided
    [InlineData("--resource-group rg1 --signalr s1", false)] // subscription is required
    [InlineData("", false)]
    public async Task ExecuteAsync_ValidatesInputCorrectly(string args, bool shouldSucceed)
    {
        // Arrange
        if (shouldSucceed)
        {
            var runtimes = new List<Models.Runtime>
            {
                new()
                {
                    Name = "s1",
                    Location = "loc",
                    Identity = new Models.Identity
                    {
                        Type = "SystemAssigned"
                    },
                    Properties = new RuntimeProperties
                    {
                        ProvisioningState = "Succeeded",
                        HostName = "host",
                        NetworkAcls = new NetworkAcls
                        {
                            DefaultAction = "Allow",
                            PublicNetwork = new PublicNetwork
                            {
                                Allow = ["ClientConnection", "ServerConnection"]
                            }
                        },
                        UpstreamTemplates =
                        [
                            new()
                            {
                                Auth = new AuthSettings
                                {
                                    Type = "ManagedIdentity",
                                    Resource = "resource"
                                },
                                CategoryPattern = "category",
                                EventPattern = "event",
                                HubPattern = "hub",
                                UrlTemplate = "https://example.com/{userId}",
                            }
                        ]
                    }
                }
            };
            Service.GetRuntimeAsync(
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
                .Returns(runtimes);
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
    public async Task ExecuteAsync_ReturnsEmptyWhenNoRuntimes()
    {
        // Arrange
        Service.GetRuntimeAsync(
            Arg.Any<string>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .Returns([]);

        // Act
        var response = await ExecuteCommandAsync("--subscription", "sub1");

        // Assert
        var result = ValidateAndDeserializeResponse(response, SignalRJsonContext.Default.RuntimeGetCommandResult);

        Assert.Empty(result.Runtimes);
    }

    [Fact]
    public async Task ExecuteAsync_SerializesNestedResultsWithPreviousNamesAndNullProperties()
    {
        Service.GetRuntimeAsync(
            Arg.Any<string>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .Returns(
            [
                new Models.Runtime
                {
                    Name = "s1",
                    Identity = new Models.Identity
                    {
                        Type = "SystemAssigned",
                        ManagedIdentityInfo = new()
                        {
                            SystemAssignedIdentity = new() { PrincipalId = "principal" }
                        }
                    },
                    Properties = new RuntimeProperties
                    {
                        ExternalIP = "192.0.2.1",
                        PublicPort = 0,
                        NetworkAcls = new NetworkAcls
                        {
                            DefaultAction = "Deny",
                            PublicNetwork = new PublicNetwork { Allow = [] },
                            PrivateEndpoints = [new PrivateEndpoint { Name = "endpoint", Deny = [] }]
                        },
                        UpstreamTemplates =
                        [
                            new UpstreamTemplate
                            {
                                Auth = new AuthSettings { Type = "ManagedIdentity" },
                                UrlTemplate = "https://example.com/{userId}"
                            }
                        ]
                    },
                    Sku = new Sku { Capacity = 0 },
                    Tags = new Dictionary<string, string> { ["EnvironmentName"] = "Test" }
                }
            ]);

        var response = await ExecuteCommandAsync("--subscription", "sub1");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.NotNull(response.Results);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            response.Results.Write(writer);
        }

        var expected = JsonNode.Parse(
            """
            {"runtimes":[{
              "id":null,
              "identity":{"type":"SystemAssigned","managedIdentityInfo":{
                "systemAssignedIdentity":{"enabled":false,"tenantId":null,"principalId":"principal"},
                "userAssignedIdentities":null}},
              "kind":null,
              "location":null,
              "name":"s1",
              "properties":{
                "externalIP":"192.0.2.1",
                "hostName":null,
                "networkAcls":{
                  "defaultAction":"Deny",
                  "privateEndpoints":[{"name":"endpoint","allow":null,"deny":[]}],
                  "publicNetwork":{"allow":[],"deny":null}},
                "provisioningState":null,
                "publicNetworkAccess":null,
                "publicPort":0,
                "serverPort":null,
                "upstreamTemplates":[{
                  "auth":{"type":"ManagedIdentity","resource":null},
                  "categoryPattern":null,
                  "eventPattern":null,
                  "hubPattern":null,
                  "urlTemplate":"https://example.com/{userId}"}]},
              "sku":{"capacity":0,"name":null,"size":null,"tier":null},
              "tags":{"EnvironmentName":"Test"}}]}
            """);
        var actual = JsonNode.Parse(stream.ToArray());
        Assert.True(JsonNode.DeepEquals(expected, actual), actual!.ToJsonString());
    }

    [Fact]
    public void IdentityConverter_PreservesSharedIdentityNullProperties()
    {
        var identity = new Models.Identity
        {
            ManagedIdentityInfo = new()
            {
                SystemAssignedIdentity = new() { Enabled = true, PrincipalId = "system" },
                UserAssignedIdentities = [new() { PrincipalId = "user" }]
            }
        };

        var json = JsonSerializer.Serialize(identity, SignalRJsonContext.Default.Identity);

        Assert.Equal(
            """{"type":null,"managedIdentityInfo":{"systemAssignedIdentity":{"enabled":true,"tenantId":null,"principalId":"system"},"userAssignedIdentities":[{"clientId":null,"principalId":"user"}]}}""",
            json);

        var roundTrip = JsonSerializer.Deserialize(json, SignalRJsonContext.Default.Identity);
        var systemIdentity = roundTrip?.ManagedIdentityInfo?.SystemAssignedIdentity;
        Assert.NotNull(systemIdentity);
        Assert.True(systemIdentity.Enabled);
        Assert.Null(systemIdentity.TenantId);
        Assert.Equal("system", systemIdentity.PrincipalId);
        var userIdentities = roundTrip?.ManagedIdentityInfo?.UserAssignedIdentities;
        Assert.NotNull(userIdentities);
        var userIdentity = Assert.Single(userIdentities);
        Assert.Null(userIdentity.ClientId);
        Assert.Equal("user", userIdentity.PrincipalId);
    }

    [Fact]
    public void ResultSerialization_OmitsNullForNonNullableRuntimes()
    {
        var result = JsonSerializer.Deserialize("""{"runtimes":null}""", SignalRJsonContext.Default.RuntimeGetCommandResult);

        Assert.NotNull(result);
        Assert.Equal("{}", JsonSerializer.Serialize(result, SignalRJsonContext.Default.RuntimeGetCommandResult));
    }

    [Fact]
    public void ResultSchema_UsesCamelCaseForNestedRuntimeProperties()
    {
        var schema = SignalRJsonContext.Default.RuntimeGetCommandResult.GetJsonSchemaAsNode();
        var runtime = schema["properties"]!["runtimes"]!["items"]!["properties"]!.AsObject();
        Assert.Equal(["id", "identity", "kind", "location", "name", "properties", "sku", "tags"], runtime.Select(property => property.Key));
        var properties = runtime["properties"]!["properties"]!.AsObject();
        Assert.Equal(
            ["externalIP", "hostName", "networkAcls", "provisioningState", "publicNetworkAccess", "publicPort", "serverPort", "upstreamTemplates"],
            properties.Select(property => property.Key));
        Assert.NotNull(properties["networkAcls"]!["properties"]!["defaultAction"]);
        Assert.NotNull(properties["upstreamTemplates"]!["items"]!["properties"]!["urlTemplate"]);
    }

    [Fact]
    public async Task ExecuteAsync_HandlesServiceErrors()
    {
        // Arrange
        Service.GetRuntimeAsync(
            Arg.Any<string>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .ThrowsAsync(new Exception("Test error"));

        // Act
        var response = await ExecuteCommandAsync("--subscription", "sub1");

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.Status);
        Assert.Contains("Test error", response.Message);
        Assert.Contains("troubleshooting", response.Message);
    }

    [Fact]
    public async Task ExecuteAsync_Handles404NotFound()
    {
        // Arrange
        var notFoundException = new RequestFailedException(404, "Not Found");
        Service.GetRuntimeAsync(
            Arg.Any<string>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .ThrowsAsync(notFoundException);

        // Act
        var response = await ExecuteCommandAsync("--subscription", "sub1");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.Status);
    }

    [Fact]
    public async Task ExecuteAsync_Handles403Forbidden()
    {
        // Arrange
        var forbiddenException = new RequestFailedException(403, "Forbidden");
        Service.GetRuntimeAsync(
            Arg.Any<string>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .ThrowsAsync(forbiddenException);

        // Act
        var response = await ExecuteCommandAsync("--subscription", "sub1");

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.Status);
    }
}
