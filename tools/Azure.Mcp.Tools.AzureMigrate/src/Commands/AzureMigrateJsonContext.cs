// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.AzureMigrate.Commands.Inventory;
using Azure.Mcp.Tools.AzureMigrate.Commands.PlatformLandingZone;
using Azure.Mcp.Tools.AzureMigrate.Models;

namespace Azure.Mcp.Tools.AzureMigrate.Commands;

[JsonSerializable(typeof(CreateInventoryCommand.CreateInventoryCommandResult))]
[JsonSerializable(typeof(GetGuidanceCommand.GetGuidanceCommandResult))]
[JsonSerializable(typeof(PlatformLandingZoneGenerationPayload))]
[JsonSerializable(typeof(PlatformLandingZoneParameters))]
[JsonSerializable(typeof(RequestCommand.RequestCommandResult))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
#pragma warning disable MSMCPJSON002 // Keep command and landing-zone contracts separate from Migrate project ARM contracts.
internal partial class AzureMigrateJsonContext : JsonSerializerContext;
#pragma warning restore MSMCPJSON002
