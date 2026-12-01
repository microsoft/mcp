// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Tools.AzureBackup.Commands;
using Azure.Mcp.Tools.AzureBackup.Commands.Container;
using Azure.Mcp.Tools.AzureBackup.Models;
using Microsoft.Mcp.Core.Models.Command;
using Xunit;

namespace Azure.Mcp.Tools.AzureBackup.Tests;

public class AzureBackupJsonContextTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ContainerRegistration_RetainsBooleanAndOmitsNulls(bool alreadyRegistered)
    {
        var result = new ContainerRegisterCommand.ContainerRegisterCommandResult(
            new ContainerRegisterResult(
                "Registered",
                new RegisteredContainerInfo("storage", null, null, null, null, null),
                alreadyRegistered,
                "done"));
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            ResponseResult.Create(result, AzureBackupJsonContext.Default.ContainerRegisterCommandResult).Write(writer);
        }

        using var document = JsonDocument.Parse(stream.ToArray());
        var registration = document.RootElement.GetProperty("registration");
        Assert.Equal(alreadyRegistered, registration.GetProperty("alreadyRegistered").GetBoolean());
        Assert.False(registration.GetProperty("container").TryGetProperty("friendlyName", out _));
        Assert.False(registration.TryGetProperty("AlreadyRegistered", out _));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(null)]
    public void ContainerDetails_OmitsNullsButRetainsZero(int? protectedItemCount)
    {
        var container = new BackupContainerInfo("storage", null, null, null, null, null, null, protectedItemCount);
        var result = new ContainerGetCommand.ContainerGetCommandResult(true, container);
        var payload = JsonSerializer.SerializeToElement(result, AzureBackupJsonContext.Default.ContainerGetCommandResult)
            .GetProperty("container");

        Assert.False(payload.TryGetProperty("friendlyName", out _));
        Assert.Equal(protectedItemCount.HasValue, payload.TryGetProperty("protectedItemCount", out var count));
        if (protectedItemCount.HasValue)
        {
            Assert.Equal(0, count.GetInt32());
        }
    }

    [Fact]
    public void ContainerGet_Unregistered_RetainsExplicitFalseAndNullContainer()
    {
        var result = new ContainerGetCommand.ContainerGetCommandResult(false, null);
        var payload = JsonSerializer.SerializeToElement(result, AzureBackupJsonContext.Default.ContainerGetCommandResult);

        Assert.False(payload.GetProperty("registered").GetBoolean());
        Assert.Equal(JsonValueKind.Null, payload.GetProperty("container").ValueKind);
    }
}