// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Tools.DeviceRegistry.Services.Models;
using Xunit;

namespace Azure.Mcp.Tools.DeviceRegistry.Tests;

public class DeviceRegistryNamespaceDataTests
{
    [Fact]
    public void FromJson_PreservesResourceGraphPropertyNames()
    {
        using var document = JsonDocument.Parse("""
            {
                "id": "/subscriptions/sub123/resourceGroups/rg1/providers/Microsoft.DeviceRegistry/namespaces/adr-ns-01",
                "type": "Microsoft.DeviceRegistry/namespaces",
                "name": "adr-ns-01",
                "location": "northeurope",
                "resourceGroup": "rg1",
                "properties": {
                    "provisioningState": "Succeeded",
                    "uuid": "cefe124a-6971-4c90-a7a9-99be82def1ab"
                }
            }
            """);

        var data = DeviceRegistryNamespaceData.FromJson(document.RootElement);

        Assert.NotNull(data);
        Assert.Equal(document.RootElement.GetProperty("id").GetString(), data.Id);
        Assert.Equal("Microsoft.DeviceRegistry/namespaces", data.Type);
        Assert.Equal("adr-ns-01", data.Name);
        Assert.Equal("northeurope", data.Location);
        Assert.Equal("rg1", data.ResourceGroup);
        Assert.NotNull(data.Properties);
        Assert.Equal("Succeeded", data.Properties.ProvisioningState);
        Assert.Equal("cefe124a-6971-4c90-a7a9-99be82def1ab", data.Properties.Uuid);
    }

    [Fact]
    public void FromJson_AllowsMissingOptionalProperties()
    {
        using var document = JsonDocument.Parse("""{"name":"adr-ns-01"}""");

        var data = DeviceRegistryNamespaceData.FromJson(document.RootElement);

        Assert.NotNull(data);
        Assert.Equal("adr-ns-01", data.Name);
        Assert.Null(data.Id);
        Assert.Null(data.Type);
        Assert.Null(data.Location);
        Assert.Null(data.ResourceGroup);
        Assert.Null(data.Properties);
    }
}
