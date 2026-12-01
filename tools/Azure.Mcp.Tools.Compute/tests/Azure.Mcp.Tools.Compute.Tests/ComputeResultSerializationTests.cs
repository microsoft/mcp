// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Tools.Compute.Commands;
using Azure.Mcp.Tools.Compute.Commands.Disk;
using Azure.Mcp.Tools.Compute.Commands.Vm;
using Azure.Mcp.Tools.Compute.Commands.Vmss;
using Azure.Mcp.Tools.Compute.Models;
using Microsoft.Mcp.Core.Models.Command;
using Xunit;

namespace Azure.Mcp.Tools.Compute.Tests;

public class ComputeResultSerializationTests
{
    [Fact]
    public void DiskGet_UsesCamelCaseAndOmitsNullsWhilePreservingZeroAndTagKeys()
    {
        var result = new DiskGetCommand.DiskGetCommandResult(
            [new() { Name = "disk", DiskSizeGB = 0, Tags = new() { ["OwnerTeam"] = "compute" } }]);

        var payload = JsonSerializer.SerializeToElement(result, ComputeJsonContext.Default.DiskGetCommandResult);

        var disk = Assert.Single(payload.GetProperty("disks").EnumerateArray());
        Assert.False(payload.TryGetProperty("Disks", out _));
        Assert.Equal("disk", disk.GetProperty("name").GetString());
        Assert.Equal(0, disk.GetProperty("diskSizeGB").GetInt32());
        Assert.False(disk.TryGetProperty("location", out _));
        Assert.Equal("compute", disk.GetProperty("tags").GetProperty("OwnerTeam").GetString());
    }

    [Fact]
    public void VmGet_PreservesExplicitNamesAndOmitsNullBranchesAndNestedProperties()
    {
        var vm = new VmInfo("vm", null, null, "Standard_B2s", null, "Linux", null, [], null);
        var instanceView = new VmInstanceView(
            "vm", null, null, new VmAgentInfo(null, [new StatusInfo("Ready", null, null, null, null)]),
            null, null, null);
        var result = new VmGetCommand.VmGetResult(vm, instanceView, null);

        var payload = JsonSerializer.SerializeToElement(result, ComputeJsonContext.Default.VmGetResult);

        var serializedVm = payload.GetProperty("vm");
        Assert.Equal("Standard_B2s", serializedVm.GetProperty("vmSize").GetString());
        Assert.Equal("Linux", serializedVm.GetProperty("osType").GetString());
        Assert.False(serializedVm.TryGetProperty("id", out _));
        Assert.Empty(serializedVm.GetProperty("zones").EnumerateArray());
        Assert.False(payload.TryGetProperty("vms", out _));
        var agent = payload.GetProperty("instanceView").GetProperty("vmAgent");
        Assert.False(agent.TryGetProperty("vmAgentVersion", out _));
        var status = Assert.Single(agent.GetProperty("statuses").EnumerateArray());
        Assert.Equal("Ready", status.GetProperty("code").GetString());
        Assert.False(status.TryGetProperty("message", out _));
        Assert.False(status.TryGetProperty("time", out _));
    }

    [Fact]
    public void VmssGet_PreservesFalseAndZeroAndOmitsNullBranches()
    {
        var vmss = new VmssInfo(
            "vmss", null, null, new VmssSkuInfo(null, null, 0), 0, null, null, false, null, null);
        var result = new VmssGetCommand.VmssGetResult(vmss, null, null);

        var payload = JsonSerializer.SerializeToElement(result, ComputeJsonContext.Default.VmssGetResult);

        var serializedVmss = payload.GetProperty("vmss");
        Assert.Equal(0, serializedVmss.GetProperty("capacity").GetInt64());
        Assert.False(serializedVmss.GetProperty("overprovision").GetBoolean());
        var sku = serializedVmss.GetProperty("sku");
        Assert.Equal(0, sku.GetProperty("capacity").GetInt64());
        Assert.False(sku.TryGetProperty("tier", out _));
        Assert.False(serializedVmss.TryGetProperty("id", out _));
        Assert.False(payload.TryGetProperty("vmInstance", out _));
        Assert.False(payload.TryGetProperty("vmssList", out _));
    }

    [Fact]
    public void VmPowerState_PreservesFalseAndOmitsNullStatusUriInResponseResult()
    {
        var result = new VmPowerStateCommand.VmPowerStateCommandResult(
            new("vm", null, "rg", "start", "Started", false));
        var responseResult = ResponseResult.Create(result, ComputeJsonContext.Default.VmPowerStateCommandResult);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            responseResult.Write(writer);
        }

        using var document = JsonDocument.Parse(stream.ToArray());
        var powerState = document.RootElement.GetProperty("powerState");
        Assert.False(powerState.GetProperty("completed").GetBoolean());
        Assert.False(powerState.TryGetProperty("statusUri", out _));
    }

    [Fact]
    public void DiskDelete_PreservesFalseAndUsesCamelCase()
    {
        var result = new DiskDeleteCommand.DiskDeleteCommandResult(false, "disk");

        var payload = JsonSerializer.SerializeToElement(result, ComputeJsonContext.Default.DiskDeleteCommandResult);

        Assert.False(payload.GetProperty("deleted").GetBoolean());
        Assert.Equal("disk", payload.GetProperty("diskName").GetString());
    }
}
