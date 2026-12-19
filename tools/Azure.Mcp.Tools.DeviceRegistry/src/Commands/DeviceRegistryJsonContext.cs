// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.DeviceRegistry.Commands.Namespace;
using Azure.Mcp.Tools.DeviceRegistry.Models;
using Azure.Mcp.Tools.DeviceRegistry.Services.Models;

namespace Azure.Mcp.Tools.DeviceRegistry.Commands;

[JsonSerializable(typeof(DeviceRegistryNamespaceData))]
[JsonSerializable(typeof(DeviceRegistryNamespaceInfo))]
[JsonSerializable(typeof(DeviceRegistryNamespaceProperties))]
[JsonSerializable(typeof(NamespaceListCommand.NamespaceListCommandResult))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class DeviceRegistryJsonContext : JsonSerializerContext;
