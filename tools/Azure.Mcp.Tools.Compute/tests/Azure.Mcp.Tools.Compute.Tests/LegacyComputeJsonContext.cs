// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.Compute.Commands.Disk;
using Azure.Mcp.Tools.Compute.Commands.Vm;
using Azure.Mcp.Tools.Compute.Commands.Vmss;

namespace Azure.Mcp.Tools.Compute.Tests;

// Mirrors ComputeJsonContext's pre-migration output: PascalCase names and written nulls, except the
// VM/VMSS get wrapper properties, which were previously omitted via property-level WhenWritingNull.
// Every other nullable result property now pins JsonIgnoreCondition.Never, which overrides this default.
// Model properties previously used explicit JsonPropertyName values equal to their camel-case names; those
// redundant attributes were removed, so the CamelCase policy reproduces the pre-migration names here.
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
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
