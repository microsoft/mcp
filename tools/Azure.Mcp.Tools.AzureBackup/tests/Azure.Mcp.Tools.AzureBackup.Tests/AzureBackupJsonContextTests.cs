// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Reflection;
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
    public void ResultProperties_UseWhenWritingDefaultOnlyForNullableProperties()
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
        var invalid = new List<string>();
        var nullability = new NullabilityInfoContext();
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
                var member = Assert.IsAssignableFrom<PropertyInfo>(property.AttributeProvider);
                var isNullable = nullability.Create(member).ReadState == NullabilityState.Nullable;
                var condition = member.GetCustomAttribute<JsonIgnoreAttribute>()?.Condition;
                var isValid = condition == JsonIgnoreCondition.Never
                    || (isNullable ? condition == JsonIgnoreCondition.WhenWritingDefault : condition is null);
                if (!isValid)
                {
                    invalid.Add($"{type.FullName}.{property.Name} (nullable: {isNullable}, condition: {condition?.ToString() ?? "none"})");
                }
            }
        }

        Assert.True(invalid.Count == 0, string.Join(Environment.NewLine, invalid));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ContainerRegistration_RetainsFalseAndOmitsNulls(bool alreadyRegistered)
    {
        var result = new ContainerRegisterCommand.ContainerRegisterCommandResult(
            new ContainerRegisterResult(
                "Registered",
                new RegisteredContainerInfo("storage", null, null, null, null, null),
                alreadyRegistered,
                "done"));
        var registration = JsonSerializer.SerializeToElement(result, AzureBackupJsonContext.Default.ContainerRegisterCommandResult)
            .GetProperty("registration");

        Assert.Equal(alreadyRegistered, registration.GetProperty("alreadyRegistered").GetBoolean());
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
