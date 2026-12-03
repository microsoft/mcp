// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Microsoft.Mcp.Core.Models.Identity;

namespace Azure.Mcp.Tools.SignalR.Commands;

/// <summary>
/// Serializes shared core identity models without null omission so SignalR results keep emitting null identity fields.
/// </summary>
[JsonSerializable(typeof(ManagedIdentityInfo))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
internal sealed partial class SignalRManagedIdentityJsonContext : JsonSerializerContext;
