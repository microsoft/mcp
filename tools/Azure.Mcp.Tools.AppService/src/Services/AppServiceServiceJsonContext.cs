// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.AppService.Models;

namespace Azure.Mcp.Tools.AppService.Services;

// Keep service deserialization independent of MCP result naming and omission policies.
[JsonSerializable(typeof(IList<DiagnosticDataset>))]
internal partial class AppServiceServiceJsonContext : JsonSerializerContext;
