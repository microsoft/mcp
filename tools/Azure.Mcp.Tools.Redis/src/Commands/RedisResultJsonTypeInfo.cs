// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Mcp.Core.Models.Identity;

namespace Azure.Mcp.Tools.Redis.Commands;

internal static class RedisResultJsonTypeInfo
{
    private static readonly JsonSerializerOptions s_options = CreateOptions();

    internal static JsonTypeInfo<ResourceCreateCommand.ResourceCreateCommandResult> CreateResult =>
        (JsonTypeInfo<ResourceCreateCommand.ResourceCreateCommandResult>)s_options.GetTypeInfo(typeof(ResourceCreateCommand.ResourceCreateCommandResult));

    internal static JsonTypeInfo<ResourceListCommand.ResourceListCommandResult> ListResult =>
        (JsonTypeInfo<ResourceListCommand.ResourceListCommandResult>)s_options.GetTypeInfo(typeof(ResourceListCommand.ResourceListCommandResult));

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(RedisJsonContext.Default.Options)
        {
            TypeInfoResolver = RedisJsonContext.Default.WithAddedModifier(PreserveIdentityDefaults)
        };
        options.MakeReadOnly();
        return options;
    }

    private static void PreserveIdentityDefaults(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Type == typeof(SystemAssignedIdentityInfo))
        {
            // This model is shared with other tool areas, which can serialize false differently.
            typeInfo.Properties.Single(static property => property.Name == "enabled" && property.PropertyType == typeof(bool)).ShouldSerialize =
                static (_, value) => value is true;
        }
    }
}
