// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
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
    private const string SparseDiskJson = """{"Name":null,"Id":null,"ResourceGroup":null,"Location":null,"SkuName":null,"SkuTier":null,"DiskSizeGB":null,"DiskState":null,"TimeCreated":null,"OSType":null,"ProvisioningState":null,"Tags":null}""";
    private const string ZeroDiskJson = """{"Name":"disk","Id":null,"ResourceGroup":null,"Location":null,"SkuName":null,"SkuTier":null,"DiskSizeGB":0,"DiskState":null,"TimeCreated":null,"OSType":null,"ProvisioningState":null,"Tags":{}}""";
    private const string SparseVmJson = """{"name":"vm","id":null,"location":null,"vmSize":null,"provisioningState":null,"osType":null,"licenseType":null,"zones":null,"tags":null}""";
    private const string InstanceViewJson = """{"name":"vm","powerState":null,"provisioningState":null,"vmAgent":{"vmAgentVersion":null,"statuses":[{"code":"Ready","level":null,"displayStatus":null,"message":null,"time":null}]},"disks":null,"extensions":null,"statuses":null}""";
    private const string SparseVmssJson = """{"name":"vmss","id":null,"location":null,"sku":{"name":null,"tier":null,"capacity":0},"capacity":0,"provisioningState":null,"upgradePolicy":null,"overprovision":false,"zones":null,"tags":null}""";
    private const string VmssInstanceJson = """{"instanceId":"0","name":null,"id":null,"location":null,"vmSize":null,"provisioningState":null,"osType":null,"zones":null,"tags":null}""";

    [Fact]
    public void DiskResults_MatchPreMigrationContract()
    {
        DiskInfo sparseDisk = new();
        DiskInfo zeroDisk = new() { Name = "disk", DiskSizeGB = 0, Tags = [] };

        AssertMatchesContract(new DiskCreateCommand.DiskCreateCommandResult(sparseDisk), ComputeJsonContext.Default.DiskCreateCommandResult, $$"""{"Disk":{{SparseDiskJson}}}""");
        AssertMatchesContract(new DiskUpdateCommand.DiskUpdateCommandResult(zeroDisk), ComputeJsonContext.Default.DiskUpdateCommandResult, $$"""{"Disk":{{ZeroDiskJson}}}""");
        AssertMatchesContract(new DiskGetCommand.DiskGetCommandResult([sparseDisk, zeroDisk]), ComputeJsonContext.Default.DiskGetCommandResult, $$"""{"Disks":[{{SparseDiskJson}},{{ZeroDiskJson}}]}""");
        AssertMatchesContract(new DiskGetCommand.DiskGetCommandResult([]), ComputeJsonContext.Default.DiskGetCommandResult, """{"Disks":[]}""");
        AssertMatchesContract(new DiskDeleteCommand.DiskDeleteCommandResult(false, "disk"), ComputeJsonContext.Default.DiskDeleteCommandResult, """{"Deleted":false,"DiskName":"disk"}""");
    }

    [Fact]
    public void VmResults_MatchPreMigrationContract()
    {
        var instanceView = new VmInstanceView(
            "vm", null, null, new VmAgentInfo(null, [new StatusInfo("Ready", null, null, null, null)]),
            null, null, null);

        AssertMatchesContract(new VmGetCommand.VmGetResult(SparseVm, instanceView, null), ComputeJsonContext.Default.VmGetResult, $$"""{"Vm":{{SparseVmJson}},"InstanceView":{{InstanceViewJson}}}""");
        AssertMatchesContract(new VmGetCommand.VmGetResult(null, null, []), ComputeJsonContext.Default.VmGetResult, """{"Vms":[]}""");
        AssertMatchesContract(new VmCreateCommand.VmCreateCommandResult(new("vm", null, null, null, null, null, null, null, null, null)), ComputeJsonContext.Default.VmCreateCommandResult,
            """{"Vm":{"name":"vm","id":null,"location":null,"vmSize":null,"provisioningState":null,"osType":null,"publicIpAddress":null,"privateIpAddress":null,"zones":null,"tags":null}}""");
        AssertMatchesContract(new VmUpdateCommand.VmUpdateCommandResult(new("vm", null, null, null, null, null, null, null, [], new Dictionary<string, string>())), ComputeJsonContext.Default.VmUpdateCommandResult,
            """{"Vm":{"name":"vm","id":null,"location":null,"vmSize":null,"provisioningState":null,"powerState":null,"osType":null,"licenseType":null,"zones":[],"tags":{}}}""");
        AssertMatchesContract(new VmPowerStateCommand.VmPowerStateCommandResult(new("vm", null, "rg", "start", "Started", false)), ComputeJsonContext.Default.VmPowerStateCommandResult,
            """{"PowerState":{"name":"vm","id":null,"resourceGroup":"rg","powerAction":"start","message":"Started","completed":false,"statusUri":null}}""");
        AssertMatchesContract(new VmDeleteCommand.VmDeleteCommandResult("deleted", false), ComputeJsonContext.Default.VmDeleteCommandResult, """{"Message":"deleted","Success":false}""");
    }

    [Fact]
    public void VmssResults_MatchPreMigrationContract()
    {
        var instance = new VmssVmInfo("0", null, null, null, null, null, null, null, null);

        AssertMatchesContract(new VmssGetCommand.VmssGetResult(SparseVmss, instance, null), ComputeJsonContext.Default.VmssGetResult, $$"""{"Vmss":{{SparseVmssJson}},"VmInstance":{{VmssInstanceJson}}}""");
        AssertMatchesContract(new VmssGetCommand.VmssGetResult(null, null, [SparseVmss]), ComputeJsonContext.Default.VmssGetResult, $$"""{"VmssList":[{{SparseVmssJson}}]}""");
        AssertMatchesContract(new VmssCreateCommand.VmssCreateCommandResult(new("vmss", null, null, null, null, null, 0, null, null, null)), ComputeJsonContext.Default.VmssCreateCommandResult,
            """{"Vmss":{"name":"vmss","id":null,"location":null,"vmSize":null,"provisioningState":null,"osType":null,"capacity":0,"upgradePolicy":null,"zones":null,"tags":null}}""");
        AssertMatchesContract(new VmssUpdateCommand.VmssUpdateCommandResult(new("vmss", null, null, null, null, null, null, [], null)), ComputeJsonContext.Default.VmssUpdateCommandResult,
            """{"Vmss":{"name":"vmss","id":null,"location":null,"vmSize":null,"provisioningState":null,"capacity":null,"upgradePolicy":null,"zones":[],"tags":null}}""");
        AssertMatchesContract(new VmssDeleteCommand.VmssDeleteCommandResult("deleted", false), ComputeJsonContext.Default.VmssDeleteCommandResult, """{"Message":"deleted","Success":false}""");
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

    private static void AssertMatchesContract<T>(T value, JsonTypeInfo<T> typeInfo, string expected)
    {
        var actual = JsonSerializer.SerializeToNode(value, typeInfo);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), actual), $"Expected {expected}, got {actual}");
    }
}
