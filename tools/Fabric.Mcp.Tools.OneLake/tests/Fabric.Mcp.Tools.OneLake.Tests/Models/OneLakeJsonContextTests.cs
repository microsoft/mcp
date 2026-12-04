// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Fabric.Mcp.Tools.OneLake.Commands.File;
using Fabric.Mcp.Tools.OneLake.Commands.Security;
using Fabric.Mcp.Tools.OneLake.Commands.Settings;
using Fabric.Mcp.Tools.OneLake.Models;
using Microsoft.Mcp.Core.Models.Command;
using Xunit;

namespace Fabric.Mcp.Tools.OneLake.Tests.Models;

public sealed class OneLakeJsonContextTests
{
    // Settings used by the result contexts and Fabric API payloads before WhenWritingNull was added.
    private static readonly JsonSerializerOptions s_previousOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver
        {
            Modifiers = { OmitPreviouslyIgnoredNulls }
        }
    };

    // Result-only properties that previously used property-level WhenWritingNull, now covered by the context default.
    private static void OmitPreviouslyIgnoredNulls(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Type != typeof(DataAccessRoleListCommand.DataAccessRoleListCommandResult))
        {
            return;
        }

        foreach (var property in typeInfo.Properties)
        {
            if (property.Name is "continuationToken" or "continuationUri")
            {
                property.ShouldSerialize = static (_, value) => value is not null;
            }
        }
    }

    public static TheoryData<string> ResultContexts => [nameof(OneLakeJsonContext), nameof(MinimalJsonContext)];

    [Theory]
    [MemberData(nameof(ResultContexts))]
    public void ResultContexts_UseUpdatedSettings(string contextName)
    {
        var options = GetContext(contextName).Options;

        Assert.Same(JsonNamingPolicy.CamelCase, options.PropertyNamingPolicy);
        Assert.True(options.WriteIndented);
        Assert.Equal(JsonIgnoreCondition.WhenWritingNull, options.DefaultIgnoreCondition);
    }

    [Fact]
    public void WireContext_KeepsPreviousSettings()
    {
        var options = OneLakeWireJsonContext.Default.Options;

        Assert.Same(JsonNamingPolicy.CamelCase, options.PropertyNamingPolicy);
        Assert.True(options.WriteIndented);
        Assert.Equal(JsonIgnoreCondition.Never, options.DefaultIgnoreCondition);
    }

    [Theory]
    [MemberData(nameof(ResultContexts))]
    [InlineData(nameof(OneLakeWireJsonContext))]
    public void Contexts_PreservePreviousOutputAndSchemaForEveryReachableType(string contextName)
    {
        var context = GetContext(contextName);
        var types = GetReachableObjectTypes(context);
        Assert.NotEmpty(types);

        foreach (var type in types)
        {
            var value = CreateDefaultInstance(type);

            Assert.Equal(
                JsonSerializer.Serialize(value, type, s_previousOptions),
                JsonSerializer.Serialize(value, context.GetTypeInfo(type)!));
            Assert.Equal(
                s_previousOptions.GetJsonSchemaAsNode(type).ToJsonString(),
                context.GetTypeInfo(type)!.GetJsonSchemaAsNode().ToJsonString());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BlobListResult_WritesNullsAndPreservesDefaultsAndExplicitNames(bool minimal)
    {
        var typeInfo = minimal
            ? MinimalJsonContext.Default.BlobListCommandResult
            : OneLakeJsonContext.Default.BlobListCommandResult;
        var result = new BlobListCommand.BlobListCommandResult(
            [new OneLakeFileInfo { Name = "empty.txt", Size = 0, ETag = "etag-value" }], "", null);

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            ResponseResult.Create(result, typeInfo).Write(writer);
        }

        using var document = JsonDocument.Parse(stream.ToArray());
        var output = document.RootElement;
        Assert.Equal(["files", "basePath", "rawResponse"], output.EnumerateObject().Select(static property => property.Name));
        Assert.Equal(string.Empty, output.GetProperty("basePath").GetString());
        Assert.Equal(JsonValueKind.Null, output.GetProperty("rawResponse").ValueKind);
        var file = output.GetProperty("files")[0];
        Assert.False(file.GetProperty("isDirectory").GetBoolean());
        Assert.Equal(0, file.GetProperty("size").GetInt64());
        Assert.Equal("etag-value", file.GetProperty("etag").GetString());
        Assert.Equal(JsonValueKind.Null, file.GetProperty("lastModified").ValueKind);
        Assert.Equal(JsonValueKind.Null, file.GetProperty("contentType").ValueKind);
    }

    [Fact]
    public void SettingsResult_WritesNullsButKeepsExplicitlyOmittedDestination()
    {
        var result = new SettingsGetCommand.SettingsGetCommandResult(new OneLakeSettings
        {
            ImmutabilityPolicies = [new ImmutabilityPolicy { RetentionDays = 0 }],
            Diagnostics = new OneLakeDiagnosticSettings { Status = "Disabled" }
        });

        var output = JsonSerializer.SerializeToElement(result, OneLakeJsonContext.Default.SettingsGetCommandResult);

        var settings = output.GetProperty("settings");
        var policy = settings.GetProperty("immutabilityPolicies")[0];
        Assert.Equal(0, policy.GetProperty("retentionDays").GetInt32());
        Assert.Equal(JsonValueKind.Null, policy.GetProperty("scope").ValueKind);
        Assert.Equal(JsonValueKind.Null, settings.GetProperty("lifecycle").ValueKind);
        Assert.False(settings.GetProperty("diagnostics").TryGetProperty("destination", out _));
    }

    [Theory]
    [InlineData(nameof(OneLakeJsonContext), false)]
    [InlineData(nameof(OneLakeWireJsonContext), true)]
    public void Workspace_RuntimeNullsForNonNullableProperties_AreOmittedOnlyFromResults(string contextName, bool written)
    {
        var workspace = new Workspace { Id = null!, DisplayName = null!, Type = null! };

        var output = JsonSerializer.SerializeToElement(workspace, GetContext(contextName).GetTypeInfo(typeof(Workspace))!);

        Assert.Equal(written, output.TryGetProperty("id", out _));
        Assert.Equal(written, output.TryGetProperty("displayName", out _));
        Assert.Equal(written, output.TryGetProperty("type", out _));
    }

    private static JsonSerializerContext GetContext(string contextName) => contextName switch
    {
        nameof(OneLakeJsonContext) => OneLakeJsonContext.Default,
        nameof(MinimalJsonContext) => MinimalJsonContext.Default,
        nameof(OneLakeWireJsonContext) => OneLakeWireJsonContext.Default,
        _ => throw new ArgumentOutOfRangeException(nameof(contextName))
    };

    private static List<Type> GetReachableObjectTypes(JsonSerializerContext context)
    {
        var pending = new Queue<Type>(context.GetType().GetCustomAttributesData()
            .Where(static attribute => attribute.AttributeType == typeof(JsonSerializableAttribute))
            .Select(static attribute => (Type)attribute.ConstructorArguments[0].Value!));
        var visited = new HashSet<Type>();
        var objectTypes = new List<Type>();

        while (pending.TryDequeue(out var type))
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            if (!visited.Add(type) || context.GetTypeInfo(type) is not { } typeInfo)
            {
                continue;
            }

            if (typeInfo.Kind == JsonTypeInfoKind.Object && !type.IsAbstract && type.IsClass)
            {
                objectTypes.Add(type);
                foreach (var property in typeInfo.Properties)
                {
                    pending.Enqueue(property.PropertyType);
                }
            }
            else if (typeInfo.ElementType is { } elementType)
            {
                pending.Enqueue(elementType);
                if (typeInfo.KeyType is { } keyType)
                {
                    pending.Enqueue(keyType);
                }
            }
        }

        return objectTypes;
    }

    // Leaves nullable members null and value members at their defaults so null handling is exercised,
    // while honoring non-nullable reference annotations.
    private static object CreateDefaultInstance(Type type, int depth = 0)
    {
        var value = RuntimeHelpers.GetUninitializedObject(type);
        var nullability = new NullabilityInfoContext();
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!property.CanWrite || property.GetIndexParameters().Length > 0)
            {
                continue;
            }

            if (property.PropertyType == typeof(JsonElement))
            {
                property.SetValue(value, JsonDocument.Parse("{}").RootElement.Clone());
            }
            else if (!property.PropertyType.IsValueType
                && nullability.Create(property).WriteState == NullabilityState.NotNull)
            {
                property.SetValue(value, CreateNonNullValue(property.PropertyType, depth));
            }
        }

        return value;
    }

    private static object CreateNonNullValue(Type type, int depth)
    {
        if (type == typeof(string))
        {
            return string.Empty;
        }

        if (type.IsArray)
        {
            return Array.CreateInstance(type.GetElementType()!, 0);
        }

        if (type.IsInterface && type.IsGenericType)
        {
            var arguments = type.GetGenericArguments();
            var concrete = arguments.Length == 2
                ? typeof(Dictionary<,>).MakeGenericType(arguments)
                : typeof(List<>).MakeGenericType(arguments);
            return Activator.CreateInstance(concrete)!;
        }

        if (type.GetConstructor(Type.EmptyTypes) is not null && typeof(System.Collections.IEnumerable).IsAssignableFrom(type))
        {
            return Activator.CreateInstance(type)!;
        }

        Assert.True(depth < 8, $"Unexpected nesting depth while creating {type}.");
        return CreateDefaultInstance(type, depth + 1);
    }
}
