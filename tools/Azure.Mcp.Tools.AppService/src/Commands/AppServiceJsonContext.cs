// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.AppService.Commands.Database;
using Azure.Mcp.Tools.AppService.Commands.Webapp;
using Azure.Mcp.Tools.AppService.Commands.Webapp.Deployment;
using Azure.Mcp.Tools.AppService.Commands.Webapp.Diagnostic;
using Azure.Mcp.Tools.AppService.Commands.Webapp.Settings;
using Azure.ResourceManager.AppService.Models;

namespace Azure.Mcp.Tools.AppService.Commands;

[JsonSerializable(typeof(AppSettingsGetCommand.AppSettingsGetResult))]
[JsonSerializable(typeof(AppSettingsUpdateCommand.AppSettingsUpdateResult))]
[JsonSerializable(typeof(DatabaseAddCommand.DatabaseAddResult))]
[JsonSerializable(typeof(DeploymentGetCommand.DeploymentGetResult))]
[JsonSerializable(typeof(DetectorDiagnoseCommand.DetectorDiagnoseResult))]
[JsonSerializable(typeof(DetectorListCommand.DetectorListResult))]
[JsonSerializable(typeof(WebappChangeStateCommand.WebappChangeStateResult))]
[JsonSerializable(typeof(WebappGetCommand.WebappGetResult))]
[JsonSerializable(typeof(IList<DiagnosticDataset>))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    Converters = [typeof(DiagnosticDatasetJsonConverter)])]
public partial class AppServiceJsonContext : JsonSerializerContext;
