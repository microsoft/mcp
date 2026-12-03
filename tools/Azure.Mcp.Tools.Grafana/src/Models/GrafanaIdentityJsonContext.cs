// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Microsoft.Mcp.Core.Models.Identity;

namespace Azure.Mcp.Tools.Grafana.Models;

// Preserve the historical handling of default values in shared identity models.
[JsonSerializable(typeof(ManagedIdentityInfo))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault)]
internal sealed partial class GrafanaIdentityJsonContext : JsonSerializerContext;
