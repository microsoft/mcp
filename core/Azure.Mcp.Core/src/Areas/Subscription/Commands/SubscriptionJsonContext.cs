// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Core.Areas.Subscription.Models;

namespace Azure.Mcp.Core.Areas.Subscription.Commands;

[JsonSerializable(typeof(SubscriptionInfo))]
[JsonSerializable(typeof(SubscriptionListCommand.SubscriptionListCommandResult))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
#pragma warning disable MSMCPJSON002 // Core areas maintain separate serialization contexts.
internal partial class SubscriptionJsonContext : JsonSerializerContext;
#pragma warning restore MSMCPJSON002
