// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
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
    public async Task ExecuteAsync_SerializesNestedResultsWithCamelCaseAndWithoutNullProperties()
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

        using var document = JsonDocument.Parse(stream.ToArray());
        var runtimes = document.RootElement.GetProperty("runtimes");
        var runtime = Assert.Single(runtimes.EnumerateArray());
        Assert.Equal(["identity", "name", "properties", "sku", "tags"],
            runtime.EnumerateObject().Select(property => property.Name).Order());
        Assert.Equal("s1", runtime.GetProperty("name").GetString());
        var identity = runtime.GetProperty("identity");
        Assert.Equal("SystemAssigned", identity.GetProperty("type").GetString());
        Assert.Equal(
            """{"systemAssignedIdentity":{"enabled":false,"principalId":"principal"}}""",
            identity.GetProperty("managedIdentityInfo").GetRawText());
        Assert.Equal("""{"capacity":0}""", runtime.GetProperty("sku").GetRawText());
        Assert.Equal("Test", runtime.GetProperty("tags").GetProperty("EnvironmentName").GetString());

        var properties = runtime.GetProperty("properties");
        Assert.Equal(["externalIP", "networkAcls", "publicPort", "upstreamTemplates"],
            properties.EnumerateObject().Select(property => property.Name).Order());
        Assert.Equal("192.0.2.1", properties.GetProperty("externalIP").GetString());
        Assert.Equal(0, properties.GetProperty("publicPort").GetInt32());
        var networkAcls = properties.GetProperty("networkAcls");
        Assert.Equal("Deny", networkAcls.GetProperty("defaultAction").GetString());
        Assert.Equal("""{"allow":[]}""", networkAcls.GetProperty("publicNetwork").GetRawText());
        var endpoint = Assert.Single(networkAcls.GetProperty("privateEndpoints").EnumerateArray());
        Assert.Equal(["deny", "name"], endpoint.EnumerateObject().Select(property => property.Name).Order());
        Assert.Equal("endpoint", endpoint.GetProperty("name").GetString());
        Assert.Empty(endpoint.GetProperty("deny").EnumerateArray());
        var upstream = Assert.Single(properties.GetProperty("upstreamTemplates").EnumerateArray());
        Assert.Equal(["auth", "urlTemplate"], upstream.EnumerateObject().Select(property => property.Name));
        Assert.Equal("""{"type":"ManagedIdentity"}""", upstream.GetProperty("auth").GetRawText());
        Assert.Equal("https://example.com/{userId}", upstream.GetProperty("urlTemplate").GetString());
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
