// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;
using Azure.Mcp.Tools.AzureBackup.Commands;
using Azure.Mcp.Tools.AzureBackup.Commands.Container;
using Azure.Mcp.Tools.AzureBackup.Models;
using Xunit;

namespace Azure.Mcp.Tools.AzureBackup.Tests;

public class AzureBackupJsonContextTests
{
    [Fact]
    public void AllResultProperties_PreservePreviousWhenWritingDefaultBehavior()
    {
        var context = AzureBackupJsonContext.Default;
        var rootTypes = typeof(AzureBackupJsonContext)
            .GetCustomAttributesData()
            .Where(attribute => attribute.AttributeType == typeof(JsonSerializableAttribute))
            .Select(attribute => (Type)attribute.ConstructorArguments[0].Value!)
            .ToList();
        Assert.NotEmpty(rootTypes);

        var visited = new HashSet<Type>();
        var pending = new Queue<Type>(rootTypes);
        var missing = new List<string>();
        while (pending.TryDequeue(out var type))
        {
            if (!visited.Add(type) || context.GetTypeInfo(type) is not { } typeInfo)
            {
                continue;
            }

            if (typeInfo.ElementType is { } elementType)
            {
                pending.Enqueue(elementType);
            }

            if (typeInfo.KeyType is { } keyType)
            {
                pending.Enqueue(keyType);
            }

            foreach (var property in typeInfo.Properties)
            {
                pending.Enqueue(property.PropertyType);
                // Explicit conditions keep prior output and outputSchema "required" behavior independent of the context default.
                var condition = property.AttributeProvider?
                    .GetCustomAttributes(typeof(JsonIgnoreAttribute), false)
                    .Cast<JsonIgnoreAttribute>()
                    .SingleOrDefault()?.Condition;
                if (condition is not (JsonIgnoreCondition.WhenWritingDefault or JsonIgnoreCondition.Never))
                {
                    missing.Add($"{type.FullName}.{property.Name}");
                }
            }
        }

        Assert.True(missing.Count == 0, string.Join(Environment.NewLine, missing));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ContainerRegistration_OmitsFalseAndNullsAsBefore(bool alreadyRegistered)
    {
        var result = new ContainerRegisterCommand.ContainerRegisterCommandResult(
            new ContainerRegisterResult(
                "Registered",
                new RegisteredContainerInfo("storage", null, null, null, null, null),
                alreadyRegistered,
                "done"));
        var registration = JsonSerializer.SerializeToElement(result, AzureBackupJsonContext.Default.ContainerRegisterCommandResult)
            .GetProperty("registration");

        Assert.Equal(alreadyRegistered, registration.TryGetProperty("alreadyRegistered", out var value));
        if (alreadyRegistered)
        {
            Assert.True(value.GetBoolean());
        }

        Assert.False(registration.GetProperty("container").TryGetProperty("friendlyName", out _));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(null)]
    public void ContainerDetails_OmitsNullButRetainsNullableZero(int? protectedItemCount)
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
