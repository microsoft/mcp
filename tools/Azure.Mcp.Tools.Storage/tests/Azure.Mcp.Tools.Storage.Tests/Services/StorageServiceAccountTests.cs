// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Azure.Core;
using Azure.Mcp.Tests.Helpers;
using Azure.Mcp.Tools.Storage.Commands;
using Azure.Mcp.Tools.Storage.Services;
using Azure.Mcp.Tools.Storage.Services.Models;
using Azure.ResourceManager;
using Microsoft.Mcp.Core.Services.Host;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Storage.Tests.Services;

public class StorageServiceAccountTests
{
    [Fact]
    public void StorageAccountContent_MatchesPreviousSerializationPolicy()
    {
        var content = new StorageAccountCreateOrUpdateContent
        {
            Location = "eastus",
            Sku = new() { Name = "Standard_LRS", Capacity = 0 },
            Properties = new()
            {
                IsHnsEnabled = false,
                AllowBlobPublicAccess = false,
                EnableHttpsTrafficOnly = false,
                CreatedOn = default(DateTimeOffset)
            }
        };
        var previousContext = new StorageJsonContext(new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault
        });

        var previous = JsonSerializer.SerializeToElement(content, previousContext.StorageAccountCreateOrUpdateContent);
        var current = JsonSerializer.SerializeToElement(content, StorageJsonContext.Default.StorageAccountCreateOrUpdateContent);

        Assert.True(JsonElement.DeepEquals(previous, current));
        Assert.Equal(0, current.GetProperty("sku").GetProperty("capacity").GetInt32());
        var properties = current.GetProperty("properties");
        Assert.False(properties.GetProperty("isHnsEnabled").GetBoolean());
        Assert.False(properties.GetProperty("allowBlobPublicAccess").GetBoolean());
        Assert.False(properties.GetProperty("supportsHttpsTrafficOnly").GetBoolean());
        Assert.Equal(default, properties.GetProperty("creationTime").GetDateTimeOffset());
        Assert.False(properties.TryGetProperty("accessTier", out _));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateStorageAccount_PreservesArmRequestProperties(bool enabled)
    {
        const string subscription = "00000000-0000-0000-0000-000000000001";
        const string resourceId = $"/subscriptions/{subscription}/resourceGroups/test-rg/providers/Microsoft.Storage/storageAccounts/testaccount";
        Task<string>? requestBody = null;
        using var handler = new StorageTestHttpMessageHandler((request, cancellationToken) =>
        {
            if (request.Method == HttpMethod.Put)
            {
                Assert.Null(requestBody);
                Assert.Equal(resourceId, request.RequestUri!.AbsolutePath);
                requestBody = request.Content!.ReadAsStringAsync(cancellationToken);
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    $$"""
                    {
                      "id": "{{resourceId}}",
                      "name": "testaccount",
                      "type": "Microsoft.Storage/storageAccounts",
                      "location": "eastus",
                      "kind": "StorageV2",
                      "sku": {"name": "Standard_LRS", "tier": "Standard"},
                      "properties": {"provisioningState": "Succeeded", "allowSharedKeyAccess": false}
                    }
                    """, Encoding.UTF8, "application/json")
            };
        });
        using var httpClient = new HttpClient(handler);
        var azureService = AzureServiceTestHelpers.CreateAzureService();
        azureService.IsSubscriptionId(subscription).Returns(true);
        AzureServiceTestHelpers.ConfigureArmClientOptions(azureService, httpClient, ArmEnvironment.AzurePublicCloud);
        var credential = Substitute.For<TokenCredential>();
        credential.GetTokenAsync(Arg.Any<TokenRequestContext>(), Arg.Any<CancellationToken>())
            .Returns(new AccessToken("test-token", DateTimeOffset.UtcNow.AddHours(1)));
        azureService.GetTokenCredentialAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(credential);
        var service = new StorageService(azureService, Substitute.For<IFileSystem>());

        var result = await service.CreateStorageAccount(
            "testaccount", "test-rg", "eastus", subscription,
            enableHierarchicalNamespace: enabled, allowSharedKeyAccess: enabled,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.HasData);
        Assert.Equal("testaccount", result.Name);
        Assert.NotNull(result.Properties);
        Assert.False(Assert.IsType<JsonElement>(result.Properties["allowSharedKeyAccess"]).GetBoolean());
        Assert.NotNull(requestBody);
        using var document = JsonDocument.Parse(await requestBody);
        var root = document.RootElement;
        Assert.Equal("eastus", root.GetProperty("location").GetString());
        Assert.Equal("Standard_LRS", root.GetProperty("sku").GetProperty("name").GetString());
        var properties = root.GetProperty("properties");
        Assert.Equal(enabled, properties.GetProperty("isHnsEnabled").GetBoolean());
        Assert.Equal(enabled, properties.GetProperty("allowSharedKeyAccess").GetBoolean());
        Assert.False(properties.GetProperty("allowBlobPublicAccess").GetBoolean());
        Assert.True(properties.GetProperty("supportsHttpsTrafficOnly").GetBoolean());
        Assert.Equal("TLS1_2", properties.GetProperty("minimumTlsVersion").GetString());
        Assert.False(properties.TryGetProperty("enableHttpsTrafficOnly", out _));
        Assert.False(properties.TryGetProperty("provisioningState", out _));
        Assert.False(properties.TryGetProperty("creationTime", out _));
    }

    [Fact]
    public void StorageAccountData_ParsesArmPropertyNamesAndDefaults()
    {
        using var document = JsonDocument.Parse(
            """
            {
              "id": "/subscriptions/sub/resourceGroups/rg/providers/Microsoft.Storage/storageAccounts/account",
              "name": "account",
              "type": "Microsoft.Storage/storageAccounts",
              "location": "eastus",
              "properties": {
                "isHnsEnabled": false,
                "allowBlobPublicAccess": false,
                "supportsHttpsTrafficOnly": true,
                "provisioningState": "Succeeded",
                "creationTime": "2026-01-01T00:00:00Z"
              }
            }
            """);

        var account = StorageAccountData.FromJson(document.RootElement);

        Assert.NotNull(account);
        Assert.Equal("account", account.ResourceName);
        Assert.Equal("Microsoft.Storage/storageAccounts", account.ResourceType);
        Assert.Equal("eastus", account.Location);
        Assert.NotNull(account.Properties);
        Assert.False(account.Properties.IsHnsEnabled);
        Assert.False(account.Properties.AllowBlobPublicAccess);
        Assert.True(account.Properties.EnableHttpsTrafficOnly);
        Assert.Equal("Succeeded", account.Properties.StorageAccountProvisioningState);
        Assert.Equal(DateTimeOffset.Parse("2026-01-01T00:00:00Z"), account.Properties.CreatedOn);
        Assert.Null(account.Properties.AllowSharedKeyAccess);
        Assert.Null(account.Properties.NetworkAcls);
        Assert.Null(account.Properties.PublicNetworkAccess);
    }

    [Fact]
    public void StorageAccountData_ParsesNetworkAcls()
    {
        using var document = JsonDocument.Parse(
            """
            {
              "name": "account",
              "properties": {
                "publicNetworkAccess": "Enabled",
                "networkAcls": {
                  "defaultAction": "Deny",
                  "bypass": "AzureServices, Logging",
                  "ipRules": [{ "value": "203.0.113.0/24", "action": "Allow" }],
                  "virtualNetworkRules": [{ "id": "/subscriptions/sub/resourceGroups/rg/providers/Microsoft.Network/virtualNetworks/vnet/subnets/default", "action": "Allow", "state": "Succeeded" }],
                  "resourceAccessRules": [{ "tenantId": "tenant", "resourceId": "/subscriptions/sub/resourceGroups/rg/providers/Microsoft.StorageSync/storageSyncServices/sync" }]
                }
              }
            }
            """);

        var account = StorageAccountData.FromJson(document.RootElement);

        Assert.NotNull(account?.Properties);
        Assert.Equal("Enabled", account.Properties.PublicNetworkAccess);
        var acls = account.Properties.NetworkAcls;
        Assert.NotNull(acls);
        Assert.Equal("Deny", acls.DefaultAction);
        Assert.Equal("AzureServices, Logging", acls.Bypass);
        var ipRule = Assert.Single(acls.IpRules!);
        Assert.Equal("203.0.113.0/24", ipRule.Value);
        Assert.Equal("Allow", ipRule.Action);
        var vnetRule = Assert.Single(acls.VirtualNetworkRules!);
        Assert.EndsWith("/subnets/default", vnetRule.Id);
        Assert.Equal("Succeeded", vnetRule.State);
        var resourceRule = Assert.Single(acls.ResourceAccessRules!);
        Assert.Equal("tenant", resourceRule.TenantId);
        Assert.EndsWith("/storageSyncServices/sync", resourceRule.ResourceId);
    }
}
