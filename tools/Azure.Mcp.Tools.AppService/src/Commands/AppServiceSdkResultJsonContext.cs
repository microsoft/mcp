// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.ResourceManager.AppService.Models;

namespace Azure.Mcp.Tools.AppService.Commands;

// SDK result models cannot carry property-level attributes, so they keep the default
// serializer settings (PascalCase names, nulls written) used before the result context migration.
[JsonSerializable(typeof(IList<DiagnosticDataset>))]
internal sealed partial class AppServiceSdkResultJsonContext : JsonSerializerContext;
