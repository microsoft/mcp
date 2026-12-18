// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;
using Azure.Mcp.Tools.FileShares.Commands.FileShare;
using Azure.Mcp.Tools.FileShares.Commands.PrivateEndpointConnection;
using Azure.Mcp.Tools.FileShares.Commands.Snapshot;
using Azure.Mcp.Tools.FileShares.Models;

namespace Azure.Mcp.Tools.FileShares;

[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSerializable(typeof(FileShareCheckNameAvailabilityCommand.FileShareCheckNameAvailabilityCommandResult))]
[JsonSerializable(typeof(FileShareCreateCommand.FileShareCreateCommandResult))]
[JsonSerializable(typeof(FileShareDataSchema))]
[JsonSerializable(typeof(FileShareDeleteCommand.FileShareDeleteCommandResult))]
[JsonSerializable(typeof(FileShareGetCommand.FileShareGetCommandResult))]
[JsonSerializable(typeof(FileShareInfo))]
[JsonSerializable(typeof(FileShareLimits))]
[JsonSerializable(typeof(FileShareLimitsResult))]
[JsonSerializable(typeof(FileShareProvisioningConstants))]
[JsonSerializable(typeof(FileShareProvisioningRecommendationResult))]
[JsonSerializable(typeof(FileShareSnapshotInfo))]
[JsonSerializable(typeof(FileShareUpdateCommand.FileShareUpdateCommandResult))]
[JsonSerializable(typeof(FileShareUsageDataResult))]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(List<FileShareInfo>))]
[JsonSerializable(typeof(List<FileShareSnapshotInfo>))]
[JsonSerializable(typeof(List<PrivateEndpointConnectionInfo>))]
[JsonSerializable(typeof(LiveSharesUsageData))]
[JsonSerializable(typeof(PrivateEndpointConnectionDataSchema))]
[JsonSerializable(typeof(PrivateEndpointConnectionGetCommand.PrivateEndpointConnectionGetCommandResult))]
[JsonSerializable(typeof(PrivateEndpointConnectionInfo))]
[JsonSerializable(typeof(PrivateEndpointConnectionUpdateCommand.PrivateEndpointConnectionUpdateCommandResult))]
[JsonSerializable(typeof(SnapshotCreateCommand.SnapshotCreateCommandResult))]
[JsonSerializable(typeof(SnapshotDeleteCommand.SnapshotDeleteCommandResult))]
[JsonSerializable(typeof(SnapshotGetCommand.SnapshotGetCommandResult))]
[JsonSerializable(typeof(SnapshotUpdateCommand.SnapshotUpdateCommandResult))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal partial class FileSharesJsonContext : JsonSerializerContext;
