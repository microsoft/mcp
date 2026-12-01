// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Fabric.Mcp.Tools.OneLake.Models;

// Keep Fabric API payloads independent of MCP result null omission.
[JsonSerializable(typeof(CreateItemRequest))]
[JsonSerializable(typeof(OneLakeItem))]
[JsonSerializable(typeof(Workspace))]
[JsonSerializable(typeof(OperationState))]
[JsonSerializable(typeof(DataAccessRoleListResponse))]
[JsonSerializable(typeof(DataAccessRole))]
[JsonSerializable(typeof(ShortcutListResponse))]
[JsonSerializable(typeof(OneLakeShortcut))]
[JsonSerializable(typeof(BulkCreateShortcutsRequest))]
[JsonSerializable(typeof(BulkCreateShortcutResponse))]
[JsonSerializable(typeof(OneLakeSettings))]
[JsonSerializable(typeof(OneLakeDiagnosticSettings))]
[JsonSerializable(typeof(ImmutabilityPolicy))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
internal partial class OneLakeWireJsonContext : JsonSerializerContext;
