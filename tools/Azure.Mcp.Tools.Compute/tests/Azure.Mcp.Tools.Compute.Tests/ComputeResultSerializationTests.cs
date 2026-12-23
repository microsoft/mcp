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
        AssertMatchesLegacy(new DiskUpdateCommand.DiskUpdateCommandResult(zeroDisk), ComputeJsonContext.Default.DiskUpdateCommandResult, LegacyComputeJsonContext.Default.DiskUpdateCommandResult);
        AssertMatchesLegacy(new DiskGetCommand.DiskGetCommandResult([sparseDisk, zeroDisk]), ComputeJsonContext.Default.DiskGetCommandResult, LegacyComputeJsonContext.Default.DiskGetCommandResult);
        AssertMatchesLegacy(new DiskGetCommand.DiskGetCommandResult([]), ComputeJsonContext.Default.DiskGetCommandResult, LegacyComputeJsonContext.Default.DiskGetCommandResult);
        AssertMatchesLegacy(new DiskDeleteCommand.DiskDeleteCommandResult(false, "disk"), ComputeJsonContext.Default.DiskDeleteCommandResult, LegacyComputeJsonContext.Default.DiskDeleteCommandResult);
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
        AssertMatchesLegacy(new VmDeleteCommand.VmDeleteCommandResult("deleted", false), ComputeJsonContext.Default.VmDeleteCommandResult, LegacyComputeJsonContext.Default.VmDeleteCommandResult);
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

    [Fact]
    public void VmssGet_OmitsNullWrappers()
    {
        var payload = JsonSerializer.SerializeToElement(new VmssGetCommand.VmssGetResult(null, null, [SparseVmss]), ComputeJsonContext.Default.VmssGetResult);

        Assert.False(payload.TryGetProperty("Vmss", out _));
        Assert.False(payload.TryGetProperty("VmInstance", out _));
        Assert.Equal(JsonValueKind.Array, payload.GetProperty("VmssList").ValueKind);
    }

    [Fact]
    public void ModelProperties_KeepPreMigrationCamelCaseNames()
    {
        var instanceView = new VmInstanceView(
            "vm", null, null, new VmAgentInfo(null, [new StatusInfo(null, null, null, null, null)]),
            [new DiskInstanceView(null, null)], [new ExtensionInstanceView(null, null, null, null)], null);
        var vm = JsonSerializer.SerializeToElement(new VmGetCommand.VmGetResult(SparseVm, instanceView, null), ComputeJsonContext.Default.VmGetResult);
        var vmss = JsonSerializer.SerializeToElement(new VmssGetCommand.VmssGetResult(SparseVmss, null, null), ComputeJsonContext.Default.VmssGetResult);

        AssertNames(vm.GetProperty("Vm"), "name", "id", "location", "vmSize", "provisioningState", "osType", "licenseType", "zones", "tags");
        var view = vm.GetProperty("InstanceView");
        AssertNames(view, "name", "powerState", "provisioningState", "vmAgent", "disks", "extensions", "statuses");
        AssertNames(view.GetProperty("vmAgent"), "vmAgentVersion", "statuses");
        AssertNames(view.GetProperty("vmAgent").GetProperty("statuses")[0], "code", "level", "displayStatus", "message", "time");
        AssertNames(view.GetProperty("disks")[0], "name", "statuses");
        AssertNames(view.GetProperty("extensions")[0], "name", "type", "typeHandlerVersion", "statuses");
        AssertNames(vmss.GetProperty("Vmss"), "name", "id", "location", "sku", "capacity", "provisioningState", "upgradePolicy", "overprovision", "zones", "tags");
        AssertNames(vmss.GetProperty("Vmss").GetProperty("sku"), "name", "tier", "capacity");
    }

    private static void AssertNames(JsonElement element, params string[] expected) =>
        Assert.Equal(expected, element.EnumerateObject().Select(property => property.Name));

    private static void AssertMatchesLegacy<T>(T value, JsonTypeInfo<T> current, JsonTypeInfo<T> legacy) =>
        Assert.Equal(JsonSerializer.Serialize(value, legacy), JsonSerializer.Serialize(value, current));
}
