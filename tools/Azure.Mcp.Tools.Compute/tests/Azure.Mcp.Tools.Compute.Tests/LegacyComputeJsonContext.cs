// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.Compute.Commands.Disk;
using Azure.Mcp.Tools.Compute.Commands.Vm;
using Azure.Mcp.Tools.Compute.Commands.Vmss;

namespace Azure.Mcp.Tools.Compute.Tests;

// Mirrors ComputeJsonContext before it adopted camelCase/WhenWritingNull defaults.
[JsonSerializable(typeof(DiskCreateCommand.DiskCreateCommandResult))]
[JsonSerializable(typeof(DiskDeleteCommand.DiskDeleteCommandResult))]
[JsonSerializable(typeof(DiskGetCommand.DiskGetCommandResult))]
[JsonSerializable(typeof(DiskUpdateCommand.DiskUpdateCommandResult))]
[JsonSerializable(typeof(VmCreateCommand.VmCreateCommandResult))]
[JsonSerializable(typeof(VmUpdateCommand.VmUpdateCommandResult))]
[JsonSerializable(typeof(VmGetCommand.VmGetResult))]
[JsonSerializable(typeof(VmDeleteCommand.VmDeleteCommandResult))]
[JsonSerializable(typeof(VmPowerStateCommand.VmPowerStateCommandResult))]
[JsonSerializable(typeof(VmssGetCommand.VmssGetResult))]
[JsonSerializable(typeof(VmssCreateCommand.VmssCreateCommandResult))]
[JsonSerializable(typeof(VmssDeleteCommand.VmssDeleteCommandResult))]
[JsonSerializable(typeof(VmssUpdateCommand.VmssUpdateCommandResult))]
internal sealed partial class LegacyComputeJsonContext : JsonSerializerContext;
