// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tools.IoTOperations.Commands;
using Azure.Mcp.Tools.IoTOperations.Commands.Instance;
using Azure.Mcp.Tools.IoTOperations.Models;
using Azure.Mcp.Tools.IoTOperations.Services;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Azure.Mcp.Tools.IoTOperations.Tests.Instance;

public class InstanceGetCommandTests : SubscriptionCommandUnitTestsBase<InstanceGetCommand, IIoTOperationsService>
{
    private const string Subscription = "sub123";
    private const string ResourceGroup = "rg1";
    private const string InstanceName = "aio-01";

    private static IoTOperationsInstanceInfo CreateInstance() =>
        new(
            Name: InstanceName,
            Id: $"/subscriptions/{Subscription}/resourceGroups/{ResourceGroup}/providers/Microsoft.IoTOperations/instances/{InstanceName}",
            Location: "eastus2",
            ResourceGroup: ResourceGroup,
            Type: "microsoft.iotoperations/instances",
            ProvisioningState: "Succeeded",
            Version: "1.4.62",
            Description: "An AIO instance.",
            SchemaRegistryResourceId: "/subscriptions/sub123/resourceGroups/rg1/providers/Microsoft.DeviceRegistry/schemaRegistries/sr1");

    [Fact]
    public void Constructor_InitializesCommandCorrectly()
    {
        Assert.Equal("get", CommandDefinition.Name);
        Assert.NotNull(CommandDefinition.Description);
        Assert.NotEmpty(CommandDefinition.Description);
        Assert.Null(Command.ResultTypeInfo);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsInstance_WhenValidArgsProvided()
    {
        Service.GetInstanceAsync(
            Arg.Is(Subscription),
            Arg.Is(ResourceGroup),
            Arg.Is(InstanceName),
            Arg.Any<CancellationToken>())
            .Returns(CreateInstance());

        var response = await ExecuteCommandAsync(
            "--subscription", Subscription,
            "--resource-group", ResourceGroup,
            "--instance", InstanceName);

        var result = ValidateAndDeserializeResponse(response, IoTOperationsJsonContext.Default.InstanceGetCommandResult);

        Assert.NotNull(result.Instance);
        Assert.Equal(InstanceName, result.Instance.Name);
        Assert.Equal("Succeeded", result.Instance.ProvisioningState);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task ExecuteAsync_WritesCamelCaseAndOmitsNullFields(string? description)
    {
        Service.GetInstanceAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(CreateInstance() with { Description = description, SchemaRegistryResourceId = null });

        var response = await ExecuteCommandAsync(
            "--subscription", Subscription,
            "--resource-group", ResourceGroup,
            "--instance", InstanceName);

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.NotNull(response.Results);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            response.Results.Write(writer);
        }
        using var document = JsonDocument.Parse(stream.ToArray());
        var instance = document.RootElement.GetProperty("instance");
        Assert.Equal(ResourceGroup, instance.GetProperty("resourceGroup").GetString());
        Assert.False(instance.TryGetProperty("schemaRegistryResourceId", out _));
        Assert.Equal(description is not null, instance.TryGetProperty("description", out var value));
        if (description is not null)
        {
            Assert.Equal(description, value.GetString());
        }
    }

    [Theory]
    [InlineData("--subscription sub123 --resource-group rg1 --instance aio-01", true)]
    [InlineData("--subscription sub123 --resource-group rg1", false)] // missing instance
    [InlineData("--subscription sub123 --instance aio-01", false)] // missing resource group
    [InlineData("--subscription sub123 --resource-group rg1 --instance AB", true)] // format is not validated by command
    [InlineData("--subscription sub123 --resource-group rg1 --instance -bad-", true)] // format is not validated by command
    [InlineData("", false)] // missing everything
    public async Task ExecuteAsync_ValidatesInputCorrectly(string args, bool shouldSucceed)
    {
        if (shouldSucceed)
        {
            Service.GetInstanceAsync(
                Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(CreateInstance());
        }

        var response = await ExecuteCommandAsync(args);

        Assert.Equal(shouldSucceed ? HttpStatusCode.OK : HttpStatusCode.BadRequest, response.Status);
        if (!shouldSucceed)
        {
            Assert.NotEmpty(response.Message);
        }
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsNotFound_WhenInstanceMissing()
    {
        Service.GetInstanceAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new KeyNotFoundException("IoT Operations instance 'aio-01' not found."));

        var response = await ExecuteCommandAsync(
            "--subscription", Subscription,
            "--resource-group", ResourceGroup,
            "--instance", InstanceName);

        Assert.Equal(HttpStatusCode.NotFound, response.Status);
        Assert.Contains("not found", response.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExecuteAsync_HandlesServiceErrors()
    {
        Service.GetInstanceAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new Exception("Test error"));

        var response = await ExecuteCommandAsync(
            "--subscription", Subscription,
            "--resource-group", ResourceGroup,
            "--instance", InstanceName);

        Assert.Equal(HttpStatusCode.InternalServerError, response.Status);
        Assert.Contains("Test error", response.Message);
    }

    [Fact]
    public async Task ExecuteAsync_HandlesAuthorizationFailure()
    {
        Service.GetInstanceAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException((int)HttpStatusCode.Forbidden, "Authorization failed"));

        var response = await ExecuteCommandAsync(
            "--subscription", Subscription,
            "--resource-group", ResourceGroup,
            "--instance", InstanceName);

        Assert.Equal(HttpStatusCode.Forbidden, response.Status);
    }
}
