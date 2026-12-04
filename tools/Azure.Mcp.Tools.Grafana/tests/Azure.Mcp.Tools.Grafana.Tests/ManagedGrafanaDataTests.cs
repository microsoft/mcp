// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Mcp.Tools.Grafana.Services.Models;
using Xunit;

namespace Azure.Mcp.Tools.Grafana.Tests;

public sealed class ManagedGrafanaDataTests
{
    [Fact]
    public void FromJson_PreservesResourceGraphWireNamesAndNulls()
    {
        using var document = JsonDocument.Parse("""
            {
                "id": "/subscriptions/sub123/resourceGroups/rg-test/providers/Microsoft.Dashboard/grafana/workspace",
                "name": "workspace",
                "type": "Microsoft.Dashboard/grafana",
                "location": "eastus",
                "tags": null,
                "properties": {
                    "endpoint": "https://workspace.grafana.azure.com",
                    "grafanaVersion": "11",
                    "publicNetworkAccess": "Disabled",
                    "zoneRedundancy": "Disabled",
                    "apiKey": null
                }
            }
            """);

        var workspace = ManagedGrafanaData.FromJson(document.RootElement);

        Assert.NotNull(workspace);
        Assert.Equal(document.RootElement.GetProperty("id").GetString(), workspace.ResourceId);
        Assert.Equal("workspace", workspace.ResourceName);
        Assert.Equal("Microsoft.Dashboard/grafana", workspace.ResourceType);
        Assert.Equal("eastus", workspace.Location);
        Assert.Null(workspace.Tags);
        Assert.Null(workspace.Identity);
        Assert.NotNull(workspace.Properties);
        Assert.Equal("https://workspace.grafana.azure.com", workspace.Properties.Endpoint);
        Assert.Equal("11", workspace.Properties.GrafanaVersion);
        Assert.Equal("Disabled", workspace.Properties.PublicNetworkAccess);
        Assert.Equal("Disabled", workspace.Properties.ZoneRedundancy);
        Assert.Null(workspace.Properties.ApiKey);
    }
}
