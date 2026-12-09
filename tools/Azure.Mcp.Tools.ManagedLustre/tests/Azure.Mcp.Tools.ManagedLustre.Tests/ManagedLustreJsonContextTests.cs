// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Tools.ManagedLustre.Commands;
using Azure.Mcp.Tools.ManagedLustre.Models;
using Xunit;

namespace Azure.Mcp.Tools.ManagedLustre.Tests;

public sealed class ManagedLustreJsonContextTests
{
    [Fact]
    public void FileSystem_PreservesPropertyNamesAndNullOmission()
    {
        var empty = new LustreFileSystem(
            null, null, null, null, null, null, null, null, null, null,
            null, null, null, null, null, null, null, null, null);
        var populated = empty with
        {
            Name = "fs",
            Id = "id",
            ResourceGroupName = "rg",
            SubscriptionId = "sub",
            Location = "eastus",
            ProvisioningState = "Succeeded",
            State = "Available",
            MgsAddress = "10.0.0.5",
            SkuTier = "Premium",
            StorageCapacityTiB = 48,
            MaintenanceDay = "Monday",
            MaintenanceTime = "01:00",
            SubnetId = "subnet",
            HsmDataContainer = "data",
            HsmLogContainer = "logs",
            RootSquashMode = "None",
            NoSquashNidList = "nid",
            SquashUid = 0,
            SquashGid = 0
        };

        AssertPayload(empty, "{}", ManagedLustreJsonContext.Default.LustreFileSystem);
        AssertPayload(populated,
            """{"name":"fs","id":"id","resourceGroupName":"rg","subscriptionId":"sub","location":"eastus","provisioningState":"Succeeded","state":"Available","mgsAddress":"10.0.0.5","skuTier":"Premium","storageCapacityTiB":48,"maintenanceDay":"Monday","maintenanceTime":"01:00","subnetId":"subnet","hsmDataContainer":"data","hsmLogContainer":"logs","rootSquashMode":"None","noSquashNidList":"nid","squashUid":0,"squashGid":0}""",
            ManagedLustreJsonContext.Default.LustreFileSystem);
    }

    [Fact]
    public void AutoexportJob_PreservesSingleAndListPayloads()
    {
        var job = new AutoexportJob { Name = "job" };
        AssertJobPayloads(
            new(job, null), new(null, [job]), new(null, []), new(null, null),
            ManagedLustreJsonContext.Default.AutoexportJobGetResult);
    }

    [Fact]
    public void AutoimportJob_PreservesSingleAndListPayloads()
    {
        var job = new AutoimportJob { Name = "job" };
        AssertJobPayloads(
            new(job, null), new(null, [job]), new(null, []), new(null, null),
            ManagedLustreJsonContext.Default.AutoimportJobGetResult);
    }

    [Fact]
    public void ExpansionJob_PreservesSingleAndListPayloads()
    {
        var job = new ExpansionJob { Name = "job" };
        AssertJobPayloads(
            new(job, null), new(null, [job]), new(null, []), new(null, null),
            ManagedLustreJsonContext.Default.ExpansionJobGetResult);
    }

    [Fact]
    public void ImportJob_PreservesSingleAndListPayloads()
    {
        var job = new ImportJob { Name = "job" };
        AssertJobPayloads(
            new(job, null), new(null, [job]), new(null, []), new(null, null),
            ManagedLustreJsonContext.Default.ImportJobGetResult);
    }

    private static void AssertJobPayloads<T>(T single, T list, T emptyList, T empty, JsonTypeInfo<T> typeInfo)
    {
        AssertPayload(single, """{"job":{"name":"job"}}""", typeInfo);
        AssertPayload(list, """{"jobs":[{"name":"job"}]}""", typeInfo);
        AssertPayload(emptyList, """{"jobs":[]}""", typeInfo);
        AssertPayload(empty, "{}", typeInfo);
    }

    private static void AssertPayload<T>(T value, string expected, JsonTypeInfo<T> typeInfo)
    {
        var json = JsonSerializer.Serialize(value, typeInfo);
        Assert.Equal(expected, json);
        var roundTripped = JsonSerializer.Deserialize(json, typeInfo);
        Assert.NotNull(roundTripped);
        Assert.Equal(expected, JsonSerializer.Serialize(roundTripped, typeInfo));
    }
}
