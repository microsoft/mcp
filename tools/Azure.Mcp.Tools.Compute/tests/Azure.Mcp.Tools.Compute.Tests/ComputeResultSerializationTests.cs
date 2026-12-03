// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Tools.Compute.Commands;
using Azure.Mcp.Tools.Compute.Commands.Disk;
using Azure.Mcp.Tools.Compute.Commands.Vm;
using Azure.Mcp.Tools.Compute.Commands.Vmss;
using Azure.Mcp.Tools.Compute.Models;
using Xunit;

namespace Azure.Mcp.Tools.Compute.Tests;

public class ComputeResultSerializationTests
{
    private static readonly VmInfo SparseVm = new("vm", null, null, null, null, null, null, null, null);
    private static readonly VmssInfo SparseVmss = new("vmss", null, null, new VmssSkuInfo(null, null, 0), 0, null, null, false, null, null);

    [Fact]
    public void DiskResults_MatchLegacySerialization()
    {
        DiskInfo sparseDisk = new();
        DiskInfo zeroDisk = new() { Name = "disk", DiskSizeGB = 0, Tags = [] };

        AssertMatchesLegacy(new DiskCreateCommand.DiskCreateCommandResult(sparseDisk), ComputeJsonContext.Default.DiskCreateCommandResult, LegacyComputeJsonContext.Default.DiskCreateCommandResult);
        AssertMatchesLegacy(new DiskCreateCommand.DiskCreateCommandResult(null!), ComputeJsonContext.Default.DiskCreateCommandResult, LegacyComputeJsonContext.Default.DiskCreateCommandResult);
        AssertMatchesLegacy(new DiskUpdateCommand.DiskUpdateCommandResult(zeroDisk), ComputeJsonContext.Default.DiskUpdateCommandResult, LegacyComputeJsonContext.Default.DiskUpdateCommandResult);
        AssertMatchesLegacy(new DiskGetCommand.DiskGetCommandResult([sparseDisk, zeroDisk]), ComputeJsonContext.Default.DiskGetCommandResult, LegacyComputeJsonContext.Default.DiskGetCommandResult);
        AssertMatchesLegacy(new DiskGetCommand.DiskGetCommandResult([]), ComputeJsonContext.Default.DiskGetCommandResult, LegacyComputeJsonContext.Default.DiskGetCommandResult);
        AssertMatchesLegacy(new DiskDeleteCommand.DiskDeleteCommandResult(false, null!), ComputeJsonContext.Default.DiskDeleteCommandResult, LegacyComputeJsonContext.Default.DiskDeleteCommandResult);
    }

    [Fact]
    public void VmResults_MatchLegacySerialization()
    {
        var instanceView = new VmInstanceView(
            "vm", null, null, new VmAgentInfo(null, [new StatusInfo("Ready", null, null, null, null)]),
            null, null, null);

        AssertMatchesLegacy(new VmGetCommand.VmGetResult(SparseVm, instanceView, null), ComputeJsonContext.Default.VmGetResult, LegacyComputeJsonContext.Default.VmGetResult);
        AssertMatchesLegacy(new VmGetCommand.VmGetResult(null, null, []), ComputeJsonContext.Default.VmGetResult, LegacyComputeJsonContext.Default.VmGetResult);
        AssertMatchesLegacy(new VmCreateCommand.VmCreateCommandResult(new("vm", null, null, null, null, null, null, null, null, null)), ComputeJsonContext.Default.VmCreateCommandResult, LegacyComputeJsonContext.Default.VmCreateCommandResult);
        AssertMatchesLegacy(new VmUpdateCommand.VmUpdateCommandResult(new("vm", null, null, null, null, null, null, null, [], new Dictionary<string, string>())), ComputeJsonContext.Default.VmUpdateCommandResult, LegacyComputeJsonContext.Default.VmUpdateCommandResult);
        AssertMatchesLegacy(new VmPowerStateCommand.VmPowerStateCommandResult(new("vm", null, "rg", "start", "Started", false)), ComputeJsonContext.Default.VmPowerStateCommandResult, LegacyComputeJsonContext.Default.VmPowerStateCommandResult);
        AssertMatchesLegacy(new VmDeleteCommand.VmDeleteCommandResult(null!, false), ComputeJsonContext.Default.VmDeleteCommandResult, LegacyComputeJsonContext.Default.VmDeleteCommandResult);
    }

    [Fact]
    public void VmssResults_MatchLegacySerialization()
    {
        var instance = new VmssVmInfo("0", null, null, null, null, null, null, null, null);

        AssertMatchesLegacy(new VmssGetCommand.VmssGetResult(SparseVmss, instance, null), ComputeJsonContext.Default.VmssGetResult, LegacyComputeJsonContext.Default.VmssGetResult);
        AssertMatchesLegacy(new VmssGetCommand.VmssGetResult(null, null, [SparseVmss]), ComputeJsonContext.Default.VmssGetResult, LegacyComputeJsonContext.Default.VmssGetResult);
        AssertMatchesLegacy(new VmssCreateCommand.VmssCreateCommandResult(new("vmss", null, null, null, null, null, 0, null, null, null)), ComputeJsonContext.Default.VmssCreateCommandResult, LegacyComputeJsonContext.Default.VmssCreateCommandResult);
        AssertMatchesLegacy(new VmssUpdateCommand.VmssUpdateCommandResult(new("vmss", null, null, null, null, null, null, [], null)), ComputeJsonContext.Default.VmssUpdateCommandResult, LegacyComputeJsonContext.Default.VmssUpdateCommandResult);
        AssertMatchesLegacy(new VmssDeleteCommand.VmssDeleteCommandResult("deleted", false), ComputeJsonContext.Default.VmssDeleteCommandResult, LegacyComputeJsonContext.Default.VmssDeleteCommandResult);
    }

    [Fact]
    public void DiskGet_KeepsPascalCaseNullsAndZero()
    {
        var result = new DiskGetCommand.DiskGetCommandResult([new() { Name = "disk", DiskSizeGB = 0 }]);

        var payload = JsonSerializer.SerializeToElement(result, ComputeJsonContext.Default.DiskGetCommandResult);

        var disk = Assert.Single(payload.GetProperty("Disks").EnumerateArray());
        Assert.Equal(0, disk.GetProperty("DiskSizeGB").GetInt32());
        Assert.Equal(JsonValueKind.Null, disk.GetProperty("Location").ValueKind);
    }

    [Fact]
    public void VmGet_KeepsExplicitNamesNullsAndOmittedWrappers()
    {
        var payload = JsonSerializer.SerializeToElement(new VmGetCommand.VmGetResult(SparseVm, null, null), ComputeJsonContext.Default.VmGetResult);

        Assert.Equal(JsonValueKind.Null, payload.GetProperty("Vm").GetProperty("id").ValueKind);
        Assert.False(payload.TryGetProperty("InstanceView", out _));
        Assert.False(payload.TryGetProperty("Vms", out _));
    }

    private static void AssertMatchesLegacy<T>(T value, JsonTypeInfo<T> current, JsonTypeInfo<T> legacy) =>
        Assert.Equal(JsonSerializer.Serialize(value, legacy), JsonSerializer.Serialize(value, current));
}
