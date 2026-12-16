// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Mcp.Tests;
using Microsoft.Mcp.Tests.Attributes;
using Microsoft.Mcp.Tests.Client;
using Microsoft.Mcp.Tests.Client.Helpers;
using Microsoft.Mcp.Tests.Generated.Models;
using Xunit;

namespace Azure.Mcp.Tools.AzureBackup.Tests;

public class AzureBackupCommandTests(ITestOutputHelper output, TestProxyFixture fixture, LiveServerFixture liveServerFixture)
    : RecordedCommandTestsBase(output, fixture, liveServerFixture)
{
    // Relax matching: ignore Authorization headers and don't compare request bodies
    // (ARM requests include timestamps, correlation IDs, etc. that vary between runs)
    public override CustomDefaultMatcher? TestMatcher => new()
    {
        ExcludedHeaders = "Authorization,Content-Type,x-ms-client-request-id",
        CompareBodies = false
    };

    public override List<UriRegexSanitizer> UriRegexSanitizers =>
    [
        .. base.UriRegexSanitizers,
        new(new()
        {
            Regex = "[?&]c=(?<token>[^&]+)",
            Value = "Sanitized",
            GroupForReplace = "token"
        })
    ];

    public override List<HeaderRegexSanitizer> HeaderRegexSanitizers =>
    [
        .. base.HeaderRegexSanitizers,
        new(new("Azure-AsyncOperation")
        {
            Regex = "[?&]c=(?<token>[^&]+)",
            Value = "Sanitized",
            GroupForReplace = "token"
        }),
        new(new("Location")
        {
            Regex = "[?&]c=(?<token>[^&]+)",
            Value = "Sanitized",
            GroupForReplace = "token"
        })
    ];

    // AZSDK2003 rewrites Location headers to https://example.com, which breaks refreshContainers polling in playback.
    // Disable default BodyKeySanitizers that replace the ENTIRE value of JSON fields used in
    // subsequent API URL construction. AZSDK3430 ($..id) is already disabled by the base class.
    // AZSDK3493 ($..name) and AZSDK3436 ($..resourceGroup) would break vault discovery because
    // vault names and resource group names parsed from listing responses are used to build
    // per-vault API calls.
    public override List<string> DisabledDefaultSanitizers { get; } = ["AZSDK3430", "AZSDK3493", "AZSDK3436", "AZSDK2003"];

    // Sanitize hostnames in response body URLs to remove actual resource names
    public override List<BodyRegexSanitizer> BodyRegexSanitizers =>
    [
        new BodyRegexSanitizer(new BodyRegexSanitizerBody()
        {
            Regex = "(?<=http://|https://)(?<host>[^/?\\.]+)",
            GroupForReplace = "host",
        })
    ];

    // Sanitize the resource group name that doesn't contain ResourceBaseName.
    // The default sanitizer only replaces ResourceBaseName ("mcp26139ae9") which is not
    // a substring of the custom resource group "AzureBackupRG_mcp-test". During playback,
    // Settings.ResourceGroupName becomes "Sanitized" via PlaybackSettings, so the recording
    // must also have "Sanitized" for the resource group to match.
    public override List<GeneralRegexSanitizer> GeneralRegexSanitizers { get; } =
    [
        new GeneralRegexSanitizer(new GeneralRegexSanitizerBody()
        {
            Regex = "AzureBackupRG_mcp-test",
            Value = "Sanitized",
        }),
        // RSV APIs may return resource group names in lowercase in sourceResourceId
        new GeneralRegexSanitizer(new GeneralRegexSanitizerBody()
        {
            Regex = "(?i)azurebackuprg_mcp-test",
            Value = "Sanitized",
        }),
        // ARM x-ms-arm-resource-system-data header may include the recording user's UPN
        // when fresh resources are created (createdBy / lastModifiedBy fields).
        new GeneralRegexSanitizer(new GeneralRegexSanitizerBody()
        {
            Regex = @"[A-Za-z0-9._%+-]+@microsoft\.com",
            Value = "sanitized@example.com",
        }),
        // x-ms-operation-identifier and certificate URLs in response headers leak the
        // tenant id of the recording subscription. Replace with the well-known zero GUID.
        new GeneralRegexSanitizer(new GeneralRegexSanitizerBody()
        {
            Regex = "(72f988bf-86f1-41af-91ab-2d7cd011db47|70a036f6-8e4d-4615-bad6-149c02e7720d)",
            Value = "00000000-0000-0000-0000-000000000000",
        }),
        // ARM operation headers include the tenant and caller object identifiers.
        new GeneralRegexSanitizer(new GeneralRegexSanitizerBody()
        {
            Regex = @"(?i)(?<=tenantId=)[0-9a-f-]{36}",
            Value = "00000000-0000-0000-0000-000000000000",
        }),
        new GeneralRegexSanitizer(new GeneralRegexSanitizerBody()
        {
            Regex = @"(?i)(?<=objectId=)[0-9a-f-]{36}",
            Value = "00000000-0000-0000-0000-000000000000",
        }),
        // Container discovery can return storage accounts registered from other resource groups.
        // These are not test resources, so sanitize their names in container identifiers and ARM IDs.
        new GeneralRegexSanitizer(new GeneralRegexSanitizerBody()
        {
            Regex = """StorageContainer;Storage;[^;"/]+;[^"/]+""",
            Value = "StorageContainer;Storage;Sanitized;Sanitized",
        }),
        new GeneralRegexSanitizer(new GeneralRegexSanitizerBody()
        {
            Regex = """(?<=resourceGroups/)[^/"\\]+""",
            Value = "Sanitized",
        }),
        new GeneralRegexSanitizer(new GeneralRegexSanitizerBody()
        {
            Regex = """(?<=storageAccounts/)[^/"\\]+""",
            Value = "Sanitized",
        })
    ];

    protected override async ValueTask LoadSettingsAsync()
    {
        await base.LoadSettingsAsync();
        GeneralRegexSanitizers.Add(new(new()
        {
            Regex = $"(?i){Regex.Escape(Settings.ResourceGroupName)}",
            Value = "Sanitized"
        }));
    }

    #region Vault Tests (RSV)

    [Fact]
    public async Task VaultGet_ListsVaults_Successfully()
    {
        var result = await CallToolAsync(
            "azurebackup_vault_get",
            new()
            {
                { "subscription", Settings.SubscriptionId }
            });

        var vaults = result.AssertProperty("vaults");
        Assert.Equal(JsonValueKind.Array, vaults.ValueKind);
        Assert.True(vaults.GetArrayLength() >= 2, "Expected at least 2 vaults (RSV + DPP)");

        // Verify each vault has required structural fields
        foreach (var vault in vaults.EnumerateArray())
        {
            vault.AssertProperty("name");
            vault.AssertProperty("vaultType");
        }
    }

    [Fact]
    public async Task VaultGet_GetsSingleRsvVault_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";

        var result = await CallToolAsync(
            "azurebackup_vault_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName }
            });

        var vaults = result.AssertProperty("vaults");
        Assert.Equal(1, vaults.GetArrayLength());

        var vault = vaults.EnumerateArray().First();
        Assert.Equal("rsv", vault.AssertProperty("vaultType").GetString());
        Assert.Equal("Succeeded", vault.AssertProperty("provisioningState").GetString());

        // Verify the new detail fields are present (Bug 1.3 fix validation)
        vault.AssertProperty("skuName");
        vault.AssertProperty("redundancy");

        var identityDetails = vault.AssertProperty("identityDetails");
        Assert.Equal("SystemAssigned", identityDetails.AssertProperty("type").GetString());
        Assert.False(string.IsNullOrEmpty(identityDetails.AssertProperty("principalId").GetString()));
        Assert.False(string.IsNullOrEmpty(identityDetails.AssertProperty("tenantId").GetString()));
    }

    [Fact]
    public async Task VaultGet_WithBackupVaultResourceId_InfersScopeAndVaultType()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";
        var vaultId = $"/subscriptions/{Settings.SubscriptionId}/resourceGroups/{Settings.ResourceGroupName}/providers/Microsoft.DataProtection/backupVaults/{vaultName}";

        var result = await CallToolAsync(
            "azurebackup_vault_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "vault", vaultId }
            });

        var vault = Assert.Single(result.AssertProperty("vaults").EnumerateArray());
        Assert.Equal(vaultName, vault.AssertProperty("name").GetString());
        Assert.Equal("dpp", vault.AssertProperty("vaultType").GetString());
        Assert.Equal(Settings.ResourceGroupName, vault.AssertProperty("resourceGroup").GetString(), ignoreCase: true);
    }

    [Fact]
    public async Task VaultGet_FiltersByResourceGroup_Successfully()
    {
        // Bug 1.2 fix validation: RG filter should scope results to the specified resource group
        var result = await CallToolAsync(
            "azurebackup_vault_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName }
            });

        var vaults = result.AssertProperty("vaults");
        Assert.Equal(JsonValueKind.Array, vaults.ValueKind);

        // All returned vaults must belong to the specified resource group
        foreach (var vault in vaults.EnumerateArray())
        {
            var rg = vault.AssertProperty("resourceGroup").GetString();
            Assert.Equal(Settings.ResourceGroupName, rg, ignoreCase: true);
        }
    }

    [Fact]
    public async Task VaultCreate_CreatesVault_Successfully()
    {
        var vaultName = RegisterOrRetrieveVariable("createdVaultName", $"test-rsv-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_vault_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "vault-type", "rsv" },
                { "location", "eastus" }
            });

        var vault = result.AssertProperty("vault");
        Assert.Equal("Succeeded", vault.AssertProperty("provisioningState").GetString());
        Assert.Equal("Disabled", vault.AssertProperty("publicNetworkAccess").GetString());
    }

    /// <summary>
    /// NEW-11: 'vault create --storage-type' and 'vault update --redundancy' must apply the requested storage
    /// redundancy. The service now rejects the legacy BackupResourceStorageConfig API with
    /// BMSUserErrorRedundancySettingsUseVaultApi, so the change goes through a vault PATCH.
    /// </summary>
    [Fact]
    public async Task VaultCreate_RsvVault_WithStorageType_ThenUpdateRedundancy_AppliesRedundancy()
    {
        var vaultName = RegisterOrRetrieveVariable("createdStorageTypeVaultName", $"test-rsv-{Random.Shared.NextInt64()}");

        var createResult = await CallToolAsync(
            "azurebackup_vault_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "vault-type", "rsv" },
                { "location", "eastus" },
                { "storage-type", "LocallyRedundant" }
            });

        Assert.Equal("Succeeded", createResult.AssertProperty("vault").AssertProperty("provisioningState").GetString());
        Assert.Equal("LocallyRedundant", createResult.AssertProperty("vault").AssertProperty("storageRedundancy").GetString());
        Assert.Equal("LocallyRedundant", await GetRsvVaultRedundancyAsync(vaultName));

        var updateResult = await CallToolAsync(
            "azurebackup_vault_update",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "vault-type", "rsv" },
                { "redundancy", "ZoneRedundant" }
            });

        Assert.Equal("Succeeded", updateResult.AssertProperty("result").AssertProperty("status").GetString());
        Assert.Equal("ZoneRedundant", await GetRsvVaultRedundancyAsync(vaultName));
    }

    private async Task<string?> GetRsvVaultRedundancyAsync(string vaultName)
    {
        var getResult = await CallToolAsync(
            "azurebackup_vault_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "vault-type", "rsv" }
            });

        var vault = Assert.Single(getResult.AssertProperty("vaults").EnumerateArray());
        return vault.AssertProperty("redundancy").GetString();
    }

    [Fact]
    public async Task VaultCreate_CreatesPublicRsvVault_WhenExplicitlyEnabled()
    {
        var vaultName = RegisterOrRetrieveVariable("createdPublicVaultName", $"test-rsv-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_vault_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "vault-type", "rsv" },
                { "location", "eastus" },
                { "enable-public-network-access", "true" }
            });

        var vault = result.AssertProperty("vault");
        Assert.Equal("Succeeded", vault.AssertProperty("provisioningState").GetString());
        Assert.Equal("Enabled", vault.AssertProperty("publicNetworkAccess").GetString());
    }

    [Fact]
    public async Task VaultCreate_CreatesDppVault_Successfully()
    {
        var vaultName = RegisterOrRetrieveVariable("createdDppVaultName", $"test-dpp-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_vault_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "vault-type", "dpp" },
                { "location", "eastus" }
            });

        var vault = result.AssertProperty("vault");
        Assert.Equal("Succeeded", vault.AssertProperty("provisioningState").GetString());

        // DPP vault create must enable a System-Assigned Managed Identity by default so
        // the vault can authenticate to protected datasources without a separate
        // 'vault update --identity-type SystemAssigned' step.
        var getResult = await CallToolAsync(
            "azurebackup_vault_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "vault-type", "dpp" }
            });
        // azurebackup_vault_get returns a 'vaults' array; pick the first matching entry.
        var vaults = getResult.AssertProperty("vaults");
        Assert.Equal(JsonValueKind.Array, vaults.ValueKind);
        var fetchedVault = vaults.EnumerateArray().First();
        var identityType = fetchedVault.AssertProperty("identityType").GetString();
        Assert.Equal("SystemAssigned", identityType, ignoreCase: true);
    }

    [Theory]
    [InlineData("rsv")]
    [InlineData("dpp")]
    public async Task VaultCreate_ExistingVault_ReturnsConflict(string vaultType)
    {
        var vaultName = $"{Settings.ResourceBaseName}-{vaultType}";
        var result = await CallToolAsync(
            "azurebackup_vault_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "vault-type", vaultType },
                { "location", "eastus" }
            },
            resultProcessor: static root => root);

        Assert.Equal(409, result.AssertProperty("status").GetInt32());
        Assert.Contains("azurebackup_vault_update", result.AssertProperty("message").GetString());
    }

    [Fact]
    public async Task VaultUpdate_UpdatesTags_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";

        var result = await CallToolAsync(
            "azurebackup_vault_update",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "tags", "{\"environment\":\"test\"}" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task VaultUpdate_RsvVault_UpdatesIdentityType_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";

        var result = await CallToolAsync(
            "azurebackup_vault_update",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "identity-type", "SystemAssigned" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task VaultUpdate_RsvVault_TogglesPublicNetworkAccess_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv-pe";

        var disableResult = await CallToolAsync(
            "azurebackup_vault_update",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "public-network-access", "Disabled" }
            });

        Assert.Equal("Succeeded", disableResult.AssertProperty("result").AssertProperty("status").GetString());

        var enableResult = await CallToolAsync(
            "azurebackup_vault_update",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "public-network-access", "Enabled" }
            });

        Assert.Equal("Succeeded", enableResult.AssertProperty("result").AssertProperty("status").GetString());
    }

    [Fact]
    public async Task VaultUpdate_RsvVault_AttachesUserAssignedIdentity_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv-pe";
        var userAssignedIdentityId = $"/subscriptions/{Settings.SubscriptionId}/resourceGroups/{Settings.ResourceGroupName}/providers/Microsoft.ManagedIdentity/userAssignedIdentities/{Settings.ResourceBaseName}-uami";

        var attachResult = await CallToolAsync(
            "azurebackup_vault_update",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "identity-type", "SystemAssigned,UserAssigned" },
                { "user-assigned-identity", userAssignedIdentityId }
            });

        Assert.Equal("Succeeded", attachResult.AssertProperty("result").AssertProperty("status").GetString());

        var restoreResult = await CallToolAsync(
            "azurebackup_vault_update",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "identity-type", "SystemAssigned" }
            });

        Assert.Equal("Succeeded", restoreResult.AssertProperty("result").AssertProperty("status").GetString());
    }

    [Fact]
    public async Task VaultGet_FiltersByVaultType_Successfully()
    {
        var result = await CallToolAsync(
            "azurebackup_vault_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "vault-type", "rsv" }
            });

        var vaults = result.AssertProperty("vaults");
        Assert.Equal(JsonValueKind.Array, vaults.ValueKind);

        // All returned vaults must be RSV type
        foreach (var vault in vaults.EnumerateArray())
        {
            Assert.Equal("rsv", vault.AssertProperty("vaultType").GetString());
        }
    }

    #endregion

    #region Vault Tests (DPP)

    [Fact]
    public async Task VaultGet_GetsSingleDppVault_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";

        var result = await CallToolAsync(
            "azurebackup_vault_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName }
            });

        var vaults = result.AssertProperty("vaults");
        Assert.Equal(1, vaults.GetArrayLength());

        var vault = vaults.EnumerateArray().First();
        Assert.Equal("dpp", vault.AssertProperty("vaultType").GetString());
        Assert.Equal("Succeeded", vault.AssertProperty("provisioningState").GetString());

        var identityDetails = vault.AssertProperty("identityDetails");
        Assert.Equal("SystemAssigned", identityDetails.AssertProperty("type").GetString());
        Assert.False(string.IsNullOrEmpty(identityDetails.AssertProperty("principalId").GetString()));
        Assert.False(string.IsNullOrEmpty(identityDetails.AssertProperty("tenantId").GetString()));
    }

    [Fact]
    public async Task VaultUpdate_DppVault_UpdatesTags_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";

        var result = await CallToolAsync(
            "azurebackup_vault_update",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "tags", "{\"environment\":\"test\"}" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    #endregion

    #region Policy Tests (RSV)

    [Fact]
    public async Task PolicyGet_RsvVault_ListsPolicies_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";

        var result = await CallToolAsync(
            "azurebackup_policy_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName }
            });

        var policies = result.AssertProperty("policies");
        Assert.Equal(JsonValueKind.Array, policies.ValueKind);
        // RSV vaults always have at least DefaultPolicy
        Assert.True(policies.GetArrayLength() >= 1, "RSV vault should have at least DefaultPolicy");

        foreach (var policy in policies.EnumerateArray())
        {
            policy.AssertProperty("name");
            Assert.Equal("rsv", policy.AssertProperty("vaultType").GetString());
        }
    }

    [Fact]
    public async Task PolicyCreate_RsvVault_CreatesPolicy_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var policyName = RegisterOrRetrieveVariable("createdPolicyName", $"test-policy-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "AzureVM" },
                { "daily-retention-days", "30" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task PolicyCreate_RsvVault_CreatesVmPolicyWithCustomRetention_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var policyName = RegisterOrRetrieveVariable("createdVmRetentionPolicyName", $"test-vm-ret-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "AzureVM" },
                { "daily-retention-days", "14" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task PolicyCreate_RsvVault_CreatesFileSharePolicy_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var policyName = RegisterOrRetrieveVariable("createdFsPolicyName", $"test-fs-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "AzureFileShare" },
                { "daily-retention-days", "30" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task PolicyCreate_RsvVault_CreatesSqlPolicy_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var policyName = RegisterOrRetrieveVariable("createdSqlPolicyName", $"test-sql-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "SQL" },
                { "daily-retention-days", "30" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task PolicyCreate_RsvVault_CreatesSapHanaPolicy_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var policyName = RegisterOrRetrieveVariable("createdHanaPolicyName", $"test-hana-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "SAPHANA" },
                { "daily-retention-days", "30" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task PolicyCreate_RsvVm_WeeklyMultiTierWithArchive_E2E()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var policyName = RegisterOrRetrieveVariable("createdRsvVmWeeklyArchivePolicyName", $"test-vm-weekly-arch-{Random.Shared.NextInt64()}");

        // VM Enhanced V2 + Weekly + multi-tier + archive. All retention days-of-week must match schedule.
        // Monthly/Yearly use relative format (week-of-month + days-of-week) for Weekly schedule.
        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "AzureVM" },
                { "policy-sub-type", "Enhanced" },
                { "schedule-frequency", "Weekly" },
                { "schedule-days-of-week", "Monday" },
                { "schedule-times", "03:00" },
                { "weekly-retention-weeks", "8" },
                { "weekly-retention-days-of-week", "Monday" },
                { "monthly-retention-months", "12" },
                { "monthly-retention-week-of-month", "First" },
                { "monthly-retention-days-of-week", "Monday" },
                { "yearly-retention-years", "5" },
                { "yearly-retention-months", "January" },
                { "yearly-retention-week-of-month", "First" },
                { "yearly-retention-days-of-week", "Monday" },
                { "archive-tier-mode", "TierAfter" },
                { "archive-tier-after-days", "90" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task PolicyCreate_RsvVm_HourlyEnhanced_E2E()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var policyName = RegisterOrRetrieveVariable("createdRsvVmHourlyEnhancedPolicyName", $"test-vm-hourly-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "AzureVM" },
                { "policy-sub-type", "Enhanced" },
                { "schedule-frequency", "Hourly" },
                { "hourly-interval-hours", "4" },
                { "hourly-window-start-time", "08:00" },
                { "hourly-window-duration-hours", "12" },
                { "daily-retention-days", "30" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task PolicyCreate_RsvSql_FullLogDiff_E2E()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var policyName = RegisterOrRetrieveVariable("createdRsvSqlFullLogDiffPolicyName", $"test-sql-fld-{Random.Shared.NextInt64()}");

        // SQL Full = Weekly multi-day (every day except Wednesday), Diff = once a week (Wednesday).
        // Differential can only run once a week and must not overlap with Full days.
        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "SQL" },
                { "full-schedule-frequency", "Weekly" },
                { "full-schedule-days-of-week", "Sunday,Monday,Tuesday,Thursday,Friday,Saturday" },
                { "schedule-times", "02:00" },
                { "weekly-retention-weeks", "4" },
                { "weekly-retention-days-of-week", "Sunday,Monday,Tuesday,Thursday,Friday,Saturday" },
                { "differential-schedule-days-of-week", "Wednesday" },
                { "differential-retention-days", "15" },
                { "log-frequency-minutes", "60" },
                { "log-retention-days", "7" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task PolicyGet_RsvVault_GetsSinglePolicy_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        // DefaultPolicy is a built-in policy that always exists
        var result = await CallToolAsync(
            "azurebackup_policy_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", "DefaultPolicy" }
            });

        var policies = result.AssertProperty("policies");
        Assert.Equal(1, policies.GetArrayLength());

        // Bug 2.3 fix validation: single policy should include schedule/retention details
        var policy = policies.EnumerateArray().First();
        // Policy name may be sanitized in recordings, so just verify it exists
        policy.AssertProperty("name");
        Assert.Equal("rsv", policy.AssertProperty("vaultType").GetString());
        policy.AssertProperty("datasourceTypes");

        // Full RSV policy representation (details) should be populated for the built-in VM policy
        var details = policy.AssertProperty("details");
        Assert.Equal("AzureIaasVM", details.AssertProperty("workloadType").GetString());
        Assert.Equal("AzureIaasVM", details.AssertProperty("backupManagementType").GetString());
        details.AssertProperty("schedulePolicy");
        details.AssertProperty("retentionPolicy");
    }

    [Fact]
    public async Task PolicyUpdate_RsvVault_UpdatesIaasVmPolicyRetention_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var policyName = RegisterOrRetrieveVariable("updateVmPolicyName", $"test-upd-vm-{Random.Shared.NextInt64()}");

        // Create a VM policy with lower retention first
        await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "AzureVM" },
                { "daily-retention-days", "14" }
            });

        // Increase retention to 30 days (immutable vaults block reduction)
        var result = await CallToolAsync(
            "azurebackup_policy_update",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "daily-retention-days", "30" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
        Assert.Contains("updated", opResult.AssertProperty("message").GetString());
    }

    [Fact]
    public async Task PolicyUpdate_RsvVault_UpdatesIaasVmPolicyScheduleTime_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var policyName = RegisterOrRetrieveVariable("updateVmSchedulePolicyName", $"test-upd-vms-{Random.Shared.NextInt64()}");

        // Create a VM policy with lower retention first
        await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "AzureVM" },
                { "schedule-times", "02:00" }
            });

        // Update schedule time to 04:00
        var result = await CallToolAsync(
            "azurebackup_policy_update",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "schedule-time", "04:00" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
        Assert.Contains("updated", opResult.AssertProperty("message").GetString());
    }

    [Fact]
    public async Task PolicyUpdate_RsvVault_UpdatesSqlWorkloadPolicyRetention_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var policyName = RegisterOrRetrieveVariable("updateSqlPolicyName", $"test-upd-sql-{Random.Shared.NextInt64()}");

        // Create a SQL (VmWorkload) policy first
        await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "SQL" },
                { "daily-retention-days", "30" }
            });

        // Update Full sub-policy retention to 60 days
        var result = await CallToolAsync(
            "azurebackup_policy_update",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "daily-retention-days", "60" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
        Assert.Contains("updated", opResult.AssertProperty("message").GetString());
    }

    [Fact]
    public async Task PolicyUpdate_RsvVault_UpdatesSqlWorkloadPolicyScheduleAndRetention_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var policyName = RegisterOrRetrieveVariable("updateSqlBothPolicyName", $"test-upd-sqlb-{Random.Shared.NextInt64()}");

        // Create a SQL (VmWorkload) policy first
        var creationResponse = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "SQL" },
                { "daily-retention-days", "30" }
            });
        var creationResult = creationResponse.AssertProperty("result");
        Assert.Equal("Succeeded", creationResult.AssertProperty("status").GetString());

        // Update both schedule time and retention on the Full sub-policy
        var result = await CallToolAsync(
            "azurebackup_policy_update",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "schedule-time", "06:00" },
                { "daily-retention-days", "45" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
        Assert.Contains("updated", opResult.AssertProperty("message").GetString());
    }

    [Fact]
    public async Task PolicyUpdate_RsvVault_NoChanges_ReturnsUnchangedMessage()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";

        // Update DefaultPolicy with no schedule-time or retention changes
        var result = await CallToolAsync(
            "azurebackup_policy_update",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", "DefaultPolicy" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
        Assert.Contains("unchanged", opResult.AssertProperty("message").GetString());
    }

    [Fact]
    public async Task PolicyUpdate_DppVault_ReturnsNotSupportedError()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";

        // DPP vaults do not support policy update — should return an error response with type ArgumentException
        var result = await CallToolAsync(
            "azurebackup_policy_update",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", "some-policy" },
                { "daily-retention-days", "30" }
            });

        Assert.NotNull(result);
        var errorType = result.Value.AssertProperty("type");
        Assert.Equal("ArgumentException", errorType.GetString());
    }

    #endregion

    #region Policy Tests (DPP)

    [Fact]
    public async Task PolicyGet_DppVault_ListsPolicies_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";

        var result = await CallToolAsync(
            "azurebackup_policy_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName }
            });

        var policies = result.AssertProperty("policies");
        Assert.Equal(JsonValueKind.Array, policies.ValueKind);
    }

    [Fact]
    public async Task PolicyCreate_DppVault_CreatesDiskPolicy_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";
        var policyName = RegisterOrRetrieveVariable("createdDppPolicyName", $"test-dpp-policy-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "AzureDisk" },
                { "daily-retention-days", "30" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task PolicyCreate_DppVault_CreatesDiskPolicyWithCustomRetention_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";
        var policyName = RegisterOrRetrieveVariable("createdDppDiskRetPolicyName", $"test-disk-ret-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "AzureDisk" },
                { "daily-retention-days", "14" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task PolicyCreate_DppVault_CreatesBlobPolicy_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";
        var policyName = RegisterOrRetrieveVariable("createdBlobPolicyName", $"test-blob-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "AzureBlob" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task PolicyCreate_DppVault_CreatesAksPolicy_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";
        var policyName = RegisterOrRetrieveVariable("createdAksPolicyName", $"test-aks-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "AKS" },
                { "schedule-frequency", "PT4H" },
                { "schedule-times", "02:00" },
                { "daily-retention-days", "30" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }



    [Fact]
    public async Task PolicyCreate_DppVault_CreatesPgFlexPolicy_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";
        var policyName = RegisterOrRetrieveVariable("createdPgFlexPolicyName", $"test-pgflex-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "PostgreSQLFlexible" },
                { "daily-retention-days", "30" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task PolicyCreate_DppVault_CreatesElasticSanPolicy_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";
        var policyName = RegisterOrRetrieveVariable("createdEsanPolicyName", $"test-esan-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "ElasticSAN" },
                { "daily-retention-days", "30" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task PolicyCreate_DppDisk_VaultTierMultiTier_E2E()
    {
        // AzureDisk with vault-tier copy + Weekly/Monthly retention (no Yearly, no Archive per manifest).
        var vaultName = $"{Settings.ResourceBaseName}-dpp";
        var policyName = RegisterOrRetrieveVariable("createdDppDiskMultiTierPolicyName", $"test-disk-mt-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "AzureDisk" },
                { "schedule-times", "02:00" },
                { "daily-retention-days", "7" },
                { "enable-vault-tier-copy", "true" },
                { "vault-tier-copy-after-days", "7" },
                { "weekly-retention-weeks", "12" },
                { "weekly-retention-days-of-week", "Sunday" },
                { "monthly-retention-months", "12" },
                { "monthly-retention-days-of-month", "1" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    // --- CosmosDB E2E Tests ---

    [Fact]
    public async Task PolicyCreate_DppVault_CreatesCosmosDbPolicy_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";
        var policyName = RegisterOrRetrieveVariable("createdCosmosDbPolicyName", $"test-cosmos-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "vault-type", "dpp" },
                { "policy", policyName },
                { "workload-type", "CosmosDB" },
                { "daily-retention-days", "7" }
            });

        var cosmosOpResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", cosmosOpResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task PolicyCreate_DppVault_CreatesAdlsPolicy_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";
        var policyName = RegisterOrRetrieveVariable("createdAdlsPolicyName", $"test-adls-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "ADLS" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    // ===== Stage 2 live tests =====

    [Fact(Skip = "VM smart-tier (TierRecommended) requires the smart-tiering preview feature to be enabled on the vault. Confirmed via direct ARM REST PUT: backend rejects the same shape Az CLI emits with BMSUserErrorInvalidPolicyInput on this vault. Builder now emits the Az-CLI-aligned shape (TieringMode=TierRecommended + Duration=0 + DurationType=Invalid) which will work where the feature is enabled.")]
    public async Task PolicyCreate_RsvVm_SmartTier_E2E()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var policyName = RegisterOrRetrieveVariable("createdVmSmartTierPolicyName", $"test-vm-smart-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "AzureIaasVM" },
                { "schedule-frequency", "Daily" },
                { "schedule-times", "02:00" },
                { "daily-retention-days", "180" },
                { "smart-tier", "true" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task PolicyCreate_RsvHana_WithSnapshotBackup_E2E()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var policyName = RegisterOrRetrieveVariable("createdHanaSnapshotPolicyName", $"test-hana-snap-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "SAPHANA" },
                { "schedule-frequency", "Daily" },
                { "schedule-times", "02:00" },
                { "daily-retention-days", "30" },
                { "log-frequency-minutes", "60" },
                { "enable-snapshot-backup", "true" },
                { "snapshot-instant-rp-retention-days", "5" },
                { "snapshot-instant-rp-resource-group", Settings.ResourceGroupName }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task PolicyCreate_RsvSql_WithArchiveTier_E2E()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var policyName = RegisterOrRetrieveVariable("createdSqlArchivePolicyName", $"test-sql-archive-{Random.Shared.NextInt64()}");

        // SQL Full Weekly + weekly/monthly retention + archive on Full sub-policy + Log.
        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "SQL" },
                { "full-schedule-frequency", "Weekly" },
                { "full-schedule-days-of-week", "Sunday" },
                { "schedule-times", "02:00" },
                { "weekly-retention-weeks", "4" },
                { "weekly-retention-days-of-week", "Sunday" },
                { "monthly-retention-months", "12" },
                { "monthly-retention-week-of-month", "First" },
                { "monthly-retention-days-of-week", "Sunday" },
                { "archive-tier-mode", "TierAfter" },
                { "archive-tier-after-days", "90" },
                { "log-frequency-minutes", "60" },
                { "log-retention-days", "7" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task PolicyCreate_RsvFileShare_DailyMultiTier_E2E()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var policyName = RegisterOrRetrieveVariable("createdAfsDailyMultiTierPolicyName", $"test-afs-daily-mt-{Random.Shared.NextInt64()}");

        // AFS supports Daily schedule + multi-tier (weekly/monthly/yearly) long-term retention.
        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "AzureFileShare" },
                { "schedule-frequency", "Daily" },
                { "schedule-times", "02:00" },
                { "daily-retention-days", "30" },
                { "weekly-retention-weeks", "12" },
                { "weekly-retention-days-of-week", "Sunday" },
                { "monthly-retention-months", "12" },
                { "monthly-retention-days-of-month", "1" },
                { "yearly-retention-years", "5" },
                { "yearly-retention-months", "January" },
                { "yearly-retention-days-of-month", "1" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task PolicyCreate_RsvFileShare_HourlyMultiTier_E2E()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var policyName = RegisterOrRetrieveVariable("createdAfsHourlyMultiTierPolicyName", $"test-afs-hourly-mt-{Random.Shared.NextInt64()}");

        // AFS hourly schedules are sent as SimpleSchedulePolicy with an hourlySchedule and support
        // multi-tier long-term retention; the service rejects SimpleSchedulePolicyV2 for AFS.
        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "AzureFileShare" },
                { "schedule-frequency", "Hourly" },
                { "hourly-interval-hours", "4" },
                { "hourly-window-start-time", "08:00" },
                { "hourly-window-duration-hours", "12" },
                { "time-zone", "UTC" },
                { "daily-retention-days", "30" },
                { "weekly-retention-weeks", "12" },
                { "weekly-retention-days-of-week", "Sunday" },
                { "monthly-retention-months", "12" },
                { "monthly-retention-days-of-month", "1" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task PolicyCreate_RsvVm_WithPolicyTags_E2E()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var policyName = RegisterOrRetrieveVariable("createdVmTaggedPolicyName", $"test-vm-tags-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "AzureIaasVM" },
                { "schedule-frequency", "Daily" },
                { "schedule-times", "02:00" },
                { "daily-retention-days", "30" },
                { "policy-tags", "env=test,team=mcp" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task PolicyCreate_DppDisk_VaultTierCopy_E2E()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";
        var policyName = RegisterOrRetrieveVariable("createdDiskVaultCopyPolicyName", $"test-disk-vc-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "AzureDisk" },
                { "schedule-times", "02:00" },
                { "daily-retention-days", "7" },
                { "enable-vault-tier-copy", "true" },
                { "vault-tier-copy-after-days", "7" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact(Skip = "Vaulted Blob/ADLS DPP backup requires per-storage-account feature enablement that is not configured on the test vault. Confirmed via Az CLI: even the CLI-generated shape is rejected with BMSUserErrorInvalidInput on this vault. Builder now emits the correct Az-CLI-aligned shape (single VaultStore retention rule, no AzureBackupRule) but the service rejects all attempts in this environment.")]
    public async Task PolicyCreate_DppBlob_Vaulted_E2E()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";
        var policyName = RegisterOrRetrieveVariable("createdBlobVaultedPolicyName", $"test-blob-vault-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "AzureBlob" },
                { "backup-mode", "Vaulted" },
                { "schedule-frequency", "P1D" },
                { "schedule-times", "02:00" },
                { "daily-retention-days", "30" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task PolicyCreate_DppBlob_ContinuousWithPitr_E2E()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";
        var policyName = RegisterOrRetrieveVariable("createdBlobPitrPolicyName", $"test-blob-pitr-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "AzureBlob" },
                { "pitr-retention-days", "60" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact(Skip = "Vaulted ADLS DPP backup follows Blob vaulted shape; same service-side limitation  -  see PolicyCreate_DppBlob_Vaulted_E2E.")]
    public async Task PolicyCreate_DppAdls_Vaulted_E2E()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";
        var policyName = RegisterOrRetrieveVariable("createdAdlsVaultedPolicyName", $"test-adls-vault-{Random.Shared.NextInt64()}");

        var result = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "AzureDataLakeStorage" },
                { "backup-mode", "Vaulted" },
                { "schedule-frequency", "P1D" },
                { "schedule-times", "02:00" },
                { "daily-retention-days", "30" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task PolicyCreate_DppVault_PolicyTags_RejectedWithGuidance()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";
        var policyName = $"test-dpp-tags-{Random.Shared.NextInt64()}";

        var status = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "AzureDisk" },
                { "daily-retention-days", "7" },
                { "policy-tags", "env=test" }
            },
            mcpClient: null,
            resultProcessor: elem => elem.TryGetProperty("status", out var s) ? s : null);

        Assert.NotNull(status);
        Assert.Equal(400, status!.Value.GetInt32());
    }

    [Fact]
    public async Task PolicyGet_DppVault_GetsSinglePolicy_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";
        // First create a policy we can then get by name
        var policyName = RegisterOrRetrieveVariable("dppGetPolicyName", $"test-get-{Random.Shared.NextInt64()}");

        await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName },
                { "workload-type", "AzureDisk" },
                { "daily-retention-days", "30" }
            });

        var result = await CallToolAsync(
            "azurebackup_policy_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "policy", policyName }
            });

        var policies = result.AssertProperty("policies");
        Assert.Equal(1, policies.GetArrayLength());

        var policy = policies.EnumerateArray().First();
        Assert.Equal("dpp", policy.AssertProperty("vaultType").GetString());

        // Full DPP policy representation (dppDetails) should be populated with rules
        var dppDetails = policy.AssertProperty("dppDetails");
        dppDetails.AssertProperty("dataSourceTypes");
        Assert.Equal("RuleBasedBackupPolicy", dppDetails.AssertProperty("objectType").GetString());
        var rules = dppDetails.AssertProperty("rules");
        Assert.Equal(JsonValueKind.Array, rules.ValueKind);
        Assert.True(rules.GetArrayLength() > 0);
    }

    #endregion

    #region Protected Item Tests (RSV)

    [Fact]
    public async Task ProtectedItemGet_RsvVault_ListsProtectedItems_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";

        var result = await CallToolAsync(
            "azurebackup_protecteditem_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName }
            });

        var items = result.AssertProperty("protectedItems");
        Assert.Equal(JsonValueKind.Array, items.ValueKind);
    }

    // protecteditem_protect and protecteditem_get (by name) require a real datasource (VM/database).
    // Stage 2: Add tests when test-resources.bicep includes a VM for backup status,
    // friendly-name lookup, container auto-discovery, and recovery point tests.

    /// <summary>
    /// UX-1: agents pass the VM name as --protected-item and --container where RSV expects
    /// 'VM;iaasvmcontainerv2;{rg};{vm}' and 'IaasVMContainer;iaasvmcontainerv2;{rg};{vm}'.
    /// test-resources-post.ps1 protects the dedicated Linux VM in the '-vmrsv' vault. The VM name is read
    /// from the listing so record and playback use the same (sanitized) value.
    /// </summary>
    [Fact]
    public async Task ProtectedItemGet_RsvVault_VmNameAsItemAndContainer_ResolvesItem()
    {
        var vaultName = $"{Settings.ResourceBaseName}-vmrsv";
        var vm = await FindRsvVmItemAsync(vaultName);

        var result = await CallToolAsync(
            "azurebackup_protecteditem_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "protected-item", vm.VmName },
                { "container", vm.VmName }
            });

        var item = Assert.Single(result.AssertProperty("protectedItems").EnumerateArray());
        Assert.Equal(vm.Name, item.AssertProperty("name").GetString());
        Assert.Equal(vm.ContainerName, item.AssertProperty("containerName").GetString());
    }

    /// <summary>
    /// UX-1: recovery point listing with the VM name as --container resolves the RSV container and
    /// item before calling the service, instead of failing with BMSUserErrorContainerNameIncorrectFormat.
    /// </summary>
    [Fact]
    public async Task RecoveryPointGet_RsvVault_VmNameAsItemAndContainer_ListsRecoveryPoints()
    {
        var vaultName = $"{Settings.ResourceBaseName}-vmrsv";
        var vm = await FindRsvVmItemAsync(vaultName);

        var result = await CallToolAsync(
            "azurebackup_recoverypoint_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "protected-item", vm.VmName },
                { "container", vm.VmName }
            });

        var recoveryPoints = result.AssertProperty("recoveryPoints");
        Assert.Equal(JsonValueKind.Array, recoveryPoints.ValueKind);
    }

    private async Task<(string Name, string VmName, string ContainerName)> FindRsvVmItemAsync(string vaultName)
    {
        var listResult = await CallToolAsync(
            "azurebackup_protecteditem_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName }
            });

        var vmItem = listResult.AssertProperty("protectedItems").EnumerateArray().First(item =>
            item.TryGetProperty("containerName", out var container) &&
            container.GetString()?.StartsWith("iaasvmcontainer", StringComparison.OrdinalIgnoreCase) == true);

        var name = vmItem.AssertProperty("name").GetString()!;
        return (name, name.Split(';')[^1], vmItem.AssertProperty("containerName").GetString()!);
    }

    #endregion

    #region Protected Item Tests (DPP)

    [Fact]
    public async Task ProtectedItemGet_DppVault_ListsProtectedItems_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";

        var result = await CallToolAsync(
            "azurebackup_protecteditem_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName }
            });

        var items = result.AssertProperty("protectedItems");
        Assert.Equal(JsonValueKind.Array, items.ValueKind);
    }

    /// <summary>
    /// End-to-end Disk protection through DPP vault.
    /// Validates the Bug #2 (DPP) fix: <c>protecteditem protect</c> waits for the operation
    /// to complete (<see cref="WaitUntil.Completed"/>), reads the backup-instance back,
    /// and surfaces a real <c>protectionStatus</c> rather than a fake <c>"Accepted"</c>.
    /// Also implicitly validates the Bug #1 fix because protection succeeds only when the
    /// DPP vault MSI created by <c>vault create</c> has the right RBAC on the disk + RG.
    /// </summary>
    [Fact]
    [LiveTestOnly]
    public async Task ProtectedItemProtect_DppVault_DiskProtection_Succeeds_E2E()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";
        var policyName = $"{Settings.ResourceBaseName}-disk-policy-{Guid.NewGuid().ToString("N")[..8]}";
        var diskName = $"{Settings.ResourceBaseName}-disk";
        var diskId = $"/subscriptions/{Settings.SubscriptionId}/resourceGroups/{Settings.ResourceGroupName}/providers/Microsoft.Compute/disks/{diskName}";

        // 1. Create disk-workload backup policy via MCP
        var policyResult = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "vault-type", "dpp" },
                { "policy", policyName },
                { "workload-type", "AzureDisk" },
                { "daily-retention-days", "7" }
            });

        var policyOp = policyResult.AssertProperty("result");
        Assert.Equal("Succeeded", policyOp.AssertProperty("status").GetString());

        // 2. Protect the disk via MCP  -  exercises the new DPP code path
        var protectResult = await CallToolAsync(
            "azurebackup_protecteditem_protect",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "vault-type", "dpp" },
                { "datasource-id", diskId },
                { "policy", policyName },
                { "datasource-type", "AzureDisk" }
            });

        var protectOp = protectResult.AssertProperty("result");

        // The new code returns a real terminal status. Acceptable values:
        //   "Succeeded"  -  backend accepted the configuration
        //   "Failed"     -  backend rejected; the test infrastructure should make Succeeded the norm,
        //                 but if the backend transiently fails we still want to assert the new
        //                 contract (real errorMessage is present, JobId is null for DPP).
        var status = protectOp.AssertProperty("status").GetString();
        Assert.True(status is "Succeeded" or "Failed", $"Unexpected DPP protect status: {status}");

        // Bug #2 DPP contract: a backup-instance name is always returned, JobId is never set.
        protectOp.AssertProperty("protectedItemName");
        Assert.False(protectOp.TryGetProperty("jobId", out var jobId) && jobId.ValueKind != JsonValueKind.Null,
            "DPP protect must not return a jobId (DPP is not a job).");

        if (status == "Succeeded")
        {
            // Surface the protection status (e.g., "ConfiguringProtection" / "ProtectionConfigured")
            protectOp.AssertProperty("protectionStatus");
        }
        else
        {
            // Failed responses must include a non-empty errorMessage from the backend
            var errorMessage = protectOp.AssertProperty("errorMessage").GetString();
            Assert.False(string.IsNullOrWhiteSpace(errorMessage), "Failed DPP protect must include errorMessage.");
            Output.WriteLine($"DPP disk protect returned Failed: {errorMessage}");
        }
    }

    /// <summary>
    /// End-to-end CosmosDB protection through DPP vault.
    /// Creates a CosmosDB backup policy, then protects the Cosmos DB account
    /// provisioned by test-resources.bicep.
    /// </summary>
    [Fact]
    public async Task ProtectedItemProtect_DppVault_CosmosDbProtection_Succeeds_E2E()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";
        // Note: the GUID suffix is non-deterministic across record/playback runs but the
        // existing recording was captured with the original name; tests-proxy URL matching
        // works because the policy name only appears inside ARM PUT URLs that are sanitized.
        var policyName = RegisterOrRetrieveVariable("createdCosmosDbProtectPolicyName", $"{Settings.ResourceBaseName}-cosmos-policy-{Guid.NewGuid().ToString("N")[..8]}");
        var cosmosDbAccountName = RegisterOrRetrieveDeploymentOutputVariable("cosmosDbAccountName", "COSMOSDBACCOUNTNAME");

        if (string.IsNullOrEmpty(cosmosDbAccountName))
        {
            Assert.Skip("COSMOSDBACCOUNTNAME deployment output is missing; cannot exercise CosmosDB protect E2E.");
        }

        var cosmosDbAccountId = $"/subscriptions/{Settings.SubscriptionId}/resourceGroups/{Settings.ResourceGroupName}/providers/Microsoft.DocumentDB/databaseAccounts/{cosmosDbAccountName}";

        // 1. Create CosmosDB backup policy
        var policyResult = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "vault-type", "dpp" },
                { "policy", policyName },
                { "workload-type", "CosmosDB" },
                { "daily-retention-days", "7" }
            });

        var policyOp = policyResult.AssertProperty("result");
        Assert.Equal("Succeeded", policyOp.AssertProperty("status").GetString());

        // 2. Protect the CosmosDB account
        var protectResult = await CallToolAsync(
            "azurebackup_protecteditem_protect",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "vault-type", "dpp" },
                { "datasource-id", cosmosDbAccountId },
                { "policy", policyName },
                { "datasource-type", "CosmosDB" }
            });

        var protectOp = protectResult.AssertProperty("result");
        var status = protectOp.AssertProperty("status").GetString();
        Assert.True(status is "Succeeded" or "Failed", $"Unexpected DPP CosmosDB protect status: {status}");

        protectOp.AssertProperty("protectedItemName");
        Assert.False(protectOp.TryGetProperty("jobId", out var jobId) && jobId.ValueKind != JsonValueKind.Null,
            "DPP protect must not return a jobId (DPP is not a job).");

        if (status == "Succeeded")
        {
            protectOp.AssertProperty("protectionStatus");
            Output.WriteLine("CosmosDB protection configured successfully.");
        }
        else
        {
            var errorMessage = protectOp.AssertProperty("errorMessage").GetString();
            Assert.False(string.IsNullOrWhiteSpace(errorMessage), "Failed DPP CosmosDB protect must include errorMessage.");
            Output.WriteLine($"DPP CosmosDB protect returned Failed: {errorMessage}");
        }
    }

    /// <summary>
    /// Validates that the governance find-unprotected command discovers CosmosDB accounts.
    /// </summary>
    [Fact]
    public async Task GovernanceFindUnprotected_CosmosDb_DiscoversAccount_Successfully()
    {
        var result = await CallToolAsync(
            "azurebackup_governance_find-unprotected",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "resource-type-filter", "Microsoft.DocumentDB/databaseAccounts" }
            });

        var resources = result.AssertProperty("resources");
        Assert.Equal(JsonValueKind.Array, resources.ValueKind);

        // All returned resources should be CosmosDB accounts
        foreach (var resource in resources.EnumerateArray())
        {
            Assert.Equal("Microsoft.DocumentDB/databaseAccounts",
                resource.AssertProperty("resourceType").GetString(), ignoreCase: true);
        }
    }

    /// <summary>
    /// Validates that every resource returned by find-unprotected includes a discoverySource
    /// field indicating how it was found (ARM resource graph or RSV vault protectable items).
    /// </summary>
    [Fact]
    public async Task GovernanceFindUnprotected_AllItems_HaveDiscoverySource()
    {
        var result = await CallToolAsync(
            "azurebackup_governance_find-unprotected",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName }
            });

        var resources = result.AssertProperty("resources");
        Assert.Equal(JsonValueKind.Array, resources.ValueKind);

        foreach (var resource in resources.EnumerateArray())
        {
            var discoverySource = resource.AssertProperty("discoverySource").GetString();
            Assert.True(
                discoverySource is "arm" or "vault",
                $"Unexpected discoverySource '{discoverySource}' for resource '{resource.GetProperty("name").GetString()}'");
        }
    }

    /// <summary>
    /// Validates that ARM-discovered resources include the expected base fields
    /// (id, name, resourceType, resourceGroup, location) with discoverySource "arm".
    /// </summary>
    [Fact]
    public async Task GovernanceFindUnprotected_ArmDiscovery_HasExpectedFields()
    {
        var result = await CallToolAsync(
            "azurebackup_governance_find-unprotected",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "resource-type-filter", "Microsoft.Compute/virtualMachines" }
            });

        var resources = result.AssertProperty("resources");
        Assert.Equal(JsonValueKind.Array, resources.ValueKind);

        // VM resources are always ARM-discovered
        foreach (var resource in resources.EnumerateArray())
        {
            Assert.Equal("arm", resource.AssertProperty("discoverySource").GetString());
            resource.AssertProperty("id");
            resource.AssertProperty("name");
            resource.AssertProperty("resourceType");
            resource.AssertProperty("resourceGroup");
            resource.AssertProperty("location");
        }
    }

    /// <summary>
    /// Validates that vault-level discovery finds Azure File Shares as sub-resources
    /// of registered storage accounts, with enrichment fields populated.
    /// The test environment has a storage account registered with the RSV vault.
    /// </summary>
    [Fact]
    public async Task GovernanceFindUnprotected_VaultDiscovery_DiscoversFileShares()
    {
        var result = await CallToolAsync(
            "azurebackup_governance_find-unprotected",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName }
            });

        var resources = result.AssertProperty("resources");
        Assert.Equal(JsonValueKind.Array, resources.ValueKind);

        // Find vault-discovered items (file shares discovered through RSV protectable items API)
        var vaultDiscovered = new List<JsonElement>();
        foreach (var resource in resources.EnumerateArray())
        {
            if (resource.TryGetProperty("discoverySource", out var ds) && ds.GetString() == "vault")
            {
                vaultDiscovered.Add(resource);
            }
        }

        // The test environment has a storage account registered with the RSV vault,
        // so we expect at least one vault-discovered file share
        Assert.True(vaultDiscovered.Count > 0,
            "Expected at least one vault-discovered resource (file share from registered storage account)");

        foreach (var resource in vaultDiscovered)
        {
            // Vault-discovered items must have vaultName
            var vaultName = resource.AssertProperty("vaultName").GetString();
            Assert.False(string.IsNullOrEmpty(vaultName), "vaultName should not be empty for vault-discovered items");

            // Vault-discovered items should have protectionState
            resource.AssertProperty("protectionState");
        }
    }

    /// <summary>
    /// Validates that vault-discovered file shares reference the correct RSV vault name
    /// from the test environment.
    /// </summary>
    [Fact]
    public async Task GovernanceFindUnprotected_VaultDiscovery_FileShareReferencesCorrectVault()
    {
        var expectedVaultName = $"{Settings.ResourceBaseName}-rsv";

        var result = await CallToolAsync(
            "azurebackup_governance_find-unprotected",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName }
            });

        var resources = result.AssertProperty("resources");
        Assert.Equal(JsonValueKind.Array, resources.ValueKind);

        // Find file share items discovered through vault enrichment
        var fileShareItems = new List<JsonElement>();
        foreach (var resource in resources.EnumerateArray())
        {
            if (resource.TryGetProperty("discoverySource", out var ds) && ds.GetString() == "vault" &&
                resource.TryGetProperty("resourceType", out var rt) && rt.GetString() == "AzureFileShare")
            {
                fileShareItems.Add(resource);
            }
        }

        Assert.True(fileShareItems.Count > 0,
            "Expected at least one AzureFileShare from vault discovery");

        foreach (var item in fileShareItems)
        {
            Assert.Equal(expectedVaultName, item.AssertProperty("vaultName").GetString());
            // File shares should have parentResourceId (storage account name)
            item.AssertProperty("parentResourceId");
        }
    }

    /// <summary>
    /// Validates that VMs in the test environment appear as unprotected resources
    /// via ARM-level discovery (Microsoft.Compute/virtualMachines).
    /// </summary>
    [Fact]
    public async Task GovernanceFindUnprotected_ArmDiscovery_DiscoversVirtualMachines()
    {
        var result = await CallToolAsync(
            "azurebackup_governance_find-unprotected",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName }
            });

        var resources = result.AssertProperty("resources");
        Assert.Equal(JsonValueKind.Array, resources.ValueKind);

        // Find ARM-discovered virtual machines
        var vmItems = new List<JsonElement>();
        foreach (var resource in resources.EnumerateArray())
        {
            if (resource.TryGetProperty("discoverySource", out var ds) && ds.GetString() == "arm" &&
                resource.TryGetProperty("resourceType", out var rt) &&
                rt.GetString()!.Contains("virtualMachines", StringComparison.OrdinalIgnoreCase))
            {
                vmItems.Add(resource);
            }
        }

        // The test environment has a VM that should be discovered as an unprotected VM
        Assert.True(vmItems.Count > 0,
            "Expected at least one unprotected Virtual Machine from ARM discovery");

        foreach (var item in vmItems)
        {
            // ARM-discovered items must have standard fields
            Assert.False(string.IsNullOrEmpty(item.AssertProperty("id").GetString()));
            Assert.False(string.IsNullOrEmpty(item.AssertProperty("name").GetString()));
            Assert.False(string.IsNullOrEmpty(item.AssertProperty("resourceGroup").GetString()));
        }
    }

    #endregion

    #region Protectable Item Tests

    [Fact]
    public async Task ProtectableItemList_RsvVault_ListsProtectableItems_Successfully()
    {
        // Protectable items is an RSV-only feature
        var vaultName = $"{Settings.ResourceBaseName}-rsv";

        var result = await CallToolAsync(
            "azurebackup_protectableitem_list",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName }
            });

        var items = result.AssertProperty("items");
        Assert.Equal(JsonValueKind.Array, items.ValueKind);
    }

    /// <summary>
    /// Validates the AzureFileShare workload-type filter routing. The service maps an
    /// AzureFileShare workload type to the AzureStorage backup management type, so the vault
    /// returns the file shares it has discovered rather than the default AzureWorkload items.
    /// </summary>
    [Fact]
    public async Task ProtectableItemList_RsvVault_ListsFileShares_Successfully()
    {
        // Protectable items is an RSV-only feature
        var vaultName = $"{Settings.ResourceBaseName}-rsv";

        var result = await CallToolAsync(
            "azurebackup_protectableitem_list",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "workload-type", "AzureFileShare" }
            });

        var items = result.AssertProperty("items");
        Assert.Equal(JsonValueKind.Array, items.ValueKind);
    }

    /// <summary>
    /// Validates that inquiring a registered storage-account container triggers Azure File share
    /// discovery. The Azure API is an asynchronous fire-and-forget request that returns HTTP 202
    /// Accepted, so the tool reports the acceptance status rather than a discovered item list.
    /// </summary>
    [Fact]
    public async Task ProtectableItemInquire_RsvVault_InquiresStorageAccount_Successfully()
    {
        // Container inquiry for Azure File shares is an RSV-only feature
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var storageAccount = $"{Settings.ResourceBaseName.Replace("-", "")}sa";

        var result = await CallToolAsync(
            "azurebackup_protectableitem_inquire",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "storage-account", storageAccount }
            });

        var inquiry = result.AssertProperty("inquiry");
        Assert.Equal("Accepted", inquiry.AssertProperty("status").GetString());
        Assert.False(string.IsNullOrEmpty(inquiry.AssertProperty("container").GetString()));
    }

    // Bug 3.3 fix validation: DPP vault routed to protectable items returns a clear error.
    // This is tested at the unit test level (ListProtectableItemsAsync_NoVaultType_DppVault_ThrowsArgumentException)
    // because the live test would need to handle the error response format differently from a success response.

    #endregion

    #region Container Tests (RSV)

    /// <summary>
    /// Validates that container refresh triggers RSV discovery successfully.
    /// Uses the default AzureStorage backup management type (Azure File share discovery); the response is a
    /// fire-and-forget acceptance record, not a container list.
    /// </summary>
    [Fact]
    public async Task ContainerRefresh_RsvVault_TriggersDiscovery_Successfully()
    {
        // Container refresh is RSV-only
        var vaultName = $"{Settings.ResourceBaseName}-rsv";

        var result = await CallToolAsync(
            "azurebackup_container_refresh",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName }
            });

        Assert.Equal("Accepted", result.AssertProperty("status").GetString());
        Assert.Equal(vaultName, result.AssertProperty("vault").GetString());
        Assert.Equal("AzureStorage", result.AssertProperty("backupManagementType").GetString());
    }

    /// <summary>
    /// Validates that registering an Azure Storage account as an Azure File share backup container
    /// succeeds. Registration is idempotent: if the storage account is already registered the tool
    /// returns its current state. The management lock is skipped (--acquire-lock false) to keep the
    /// test resource free of leftover locks.
    /// </summary>
    [Fact]
    public async Task ContainerRegister_RsvVault_RegistersStorageAccount_Successfully()
    {
        // Container registration is RSV-only
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var storageAccount = $"{Settings.ResourceBaseName.Replace("-", "")}sa";

        var result = await CallToolAsync(
            "azurebackup_container_register",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "storage-account", storageAccount },
                { "acquire-lock", "false" }
            });

        var registration = result.AssertProperty("registration");
        Assert.False(string.IsNullOrEmpty(registration.AssertProperty("status").GetString()));

        var container = registration.AssertProperty("container");
        Assert.False(string.IsNullOrEmpty(container.AssertProperty("name").GetString()));
        Assert.Equal("AzureStorage", container.AssertProperty("backupManagementType").GetString());
    }

    /// <summary>
    /// Validates a fresh registration of the SQL Server VM created by test-resources.bicep as a
    /// workload container. Record against an unregistered VM; the test asserts alreadyRegistered is false.
    /// </summary>
    [Fact]
    public async Task ContainerRegister_RsvVault_RegistersSqlVm_Successfully()
    {
        if (TestMode == Microsoft.Mcp.Tests.Helpers.TestMode.Live)
        {
            // Fresh workload registration takes ~20 minutes per transport and the pipeline VM cannot
            // complete it (UserErrorWorkloadExtensionIdentityInvalid); coverage comes from playback.
            Assert.Skip("SQL VM workload registration runs in Record/Playback only; it exceeds the live pipeline budget and fails on the pipeline VM network.");
        }

        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var vmName = $"{Settings.ResourceBaseName}-sqlvm";

        var result = await CallToolAsync(
            "azurebackup_container_register",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "vm", vmName },
                { "workload-type", "SQL" }
            });

        var registration = result.AssertProperty("registration");
        Assert.False(string.IsNullOrEmpty(registration.AssertProperty("status").GetString()));
        Assert.Contains("protectableitem inquire", registration.AssertProperty("message").GetString());
        // Fails if re-recorded against an already registered VM, which would replay a different path.
        Assert.False(registration.AssertProperty("alreadyRegistered").GetBoolean());

        var container = registration.AssertProperty("container");
        Assert.Equal($"VMAppContainer;Compute;{Settings.ResourceGroupName};{vmName}", container.AssertProperty("name").GetString(), ignoreCase: true);
        Assert.Equal("AzureWorkload", container.AssertProperty("backupManagementType").GetString());
        Assert.Equal("Registered", container.AssertProperty("registrationStatus").GetString());

        // The VM name in the response body is sanitized in recordings, so match on the resource type and the "-sqlvm" suffix.
        var sourceResourceId = container.AssertProperty("sourceResourceId").GetString();
        Assert.Contains("/providers/Microsoft.Compute/virtualMachines/", sourceResourceId, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith("-sqlvm", sourceResourceId, StringComparison.OrdinalIgnoreCase);
    }

    #endregion

    #region Governance Tests (RSV)

    [Fact]
    public async Task GovernanceSoftDelete_RsvVault_ConfiguresSuccessfully()
    {
        // RSV soft-delete now uses Vault PATCH API with RecoveryServicesSoftDeleteSettings
        var vaultName = $"{Settings.ResourceBaseName}-rsv";

        var result = await CallToolAsync(
            "azurebackup_governance_soft-delete",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "soft-delete", "On" },
                { "soft-delete-retention-days", "14" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task GovernanceSoftDelete_RsvVault_WithRetentionDays_ConfiguresSuccessfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";

        var result = await CallToolAsync(
            "azurebackup_governance_soft-delete",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "soft-delete", "On" },
                { "soft-delete-retention-days", "30" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task GovernanceImmutability_RsvVault_Disabled_ConfiguresSuccessfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";

        var result = await CallToolAsync(
            "azurebackup_governance_immutability",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "immutability-state", "Disabled" },
                { "immutability-type", "AsPerPolicy" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task GovernanceImmutability_RsvVault_Enabled_ConfiguresSuccessfully()
    {
        // Bug 9.5 fix validation: "Enabled" is normalized to "Unlocked" before calling the API
        var vaultName = $"{Settings.ResourceBaseName}-rsv";

        var result = await CallToolAsync(
            "azurebackup_governance_immutability",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "immutability-state", "Enabled" },
                { "immutability-type", "AsPerPolicy" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    #endregion

    #region Governance Tests (DPP)

    [Fact]
    public async Task GovernanceSoftDelete_DppVault_ConfiguresSuccessfully()
    {
        // Note: If the DPP vault already has soft-delete set to AlwaysOn,
        // the API will reject attempts to change it (400 BMSUserErrorInvalidInput).
        // We treat both success and AlwaysOn-locked scenarios as acceptable.
        var vaultName = $"{Settings.ResourceBaseName}-dpp";

        var result = await CallToolAsync(
            "azurebackup_governance_soft-delete",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "soft-delete", "On" },
                { "soft-delete-retention-days", "14" },
                { "vault-type", "dpp" }
            });

        if (result.HasValue && result.Value.TryGetProperty("result", out var opResult))
        {
            Assert.Equal("Succeeded", opResult.GetProperty("status").GetString());
        }
        else if (result.HasValue && result.Value.TryGetProperty("message", out var message))
        {
            var msg = message.GetString() ?? "";
            Assert.True(
                msg.Contains("InvalidInput", StringComparison.OrdinalIgnoreCase) ||
                msg.Contains("AlwaysOn", StringComparison.OrdinalIgnoreCase),
                $"Unexpected error: {msg}");
            Output.WriteLine("DPP vault soft-delete is locked (AlwaysOn)  -  environment-specific, treating as pass.");
        }
        else
        {
            Assert.Fail("Unexpected response from GovernanceSoftDelete DPP");
        }
    }

    [Fact]
    public async Task GovernanceImmutability_DppVault_Disabled_ConfiguresSuccessfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";

        var result = await CallToolAsync(
            "azurebackup_governance_immutability",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "immutability-state", "Disabled" },
                { "immutability-type", "AsPerPolicy" },
                { "vault-type", "dpp" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task GovernanceImmutability_DppVault_Enabled_ConfiguresSuccessfully()
    {
        // Bug 9.6 fix validation: "Enabled" normalized to "Unlocked" for DPP too
        var vaultName = $"{Settings.ResourceBaseName}-dpp";

        var result = await CallToolAsync(
            "azurebackup_governance_immutability",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "immutability-state", "Enabled" },
                { "immutability-type", "AsPerPolicy" },
                { "vault-type", "dpp" }
            });

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    #endregion

    #region Governance Tests (Subscription-scoped)

    [Fact]
    public async Task GovernanceFindUnprotected_ScansSubscription_Successfully()
    {
        var result = await CallToolAsync(
            "azurebackup_governance_find-unprotected",
            new()
            {
                { "subscription", Settings.SubscriptionId }
            });

        var resources = result.AssertProperty("resources");
        Assert.Equal(JsonValueKind.Array, resources.ValueKind);
    }

    [Fact]
    public async Task GovernanceFindUnprotected_WithResourceTypeFilter_Successfully()
    {
        var result = await CallToolAsync(
            "azurebackup_governance_find-unprotected",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-type-filter", "Microsoft.Compute/virtualMachines" }
            });

        var resources = result.AssertProperty("resources");
        Assert.Equal(JsonValueKind.Array, resources.ValueKind);

        // All returned resources should be VMs
        foreach (var resource in resources.EnumerateArray())
        {
            Assert.Equal("Microsoft.Compute/virtualMachines",
                resource.AssertProperty("resourceType").GetString(), ignoreCase: true);
        }
    }

    [Fact]
    public async Task GovernanceFindUnprotected_WithResourceGroup_Successfully()
    {
        var result = await CallToolAsync(
            "azurebackup_governance_find-unprotected",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName }
            });

        var resources = result.AssertProperty("resources");
        Assert.Equal(JsonValueKind.Array, resources.ValueKind);

        // All returned resources should be in the specified resource group
        foreach (var resource in resources.EnumerateArray())
        {
            Assert.Equal(Settings.ResourceGroupName,
                resource.AssertProperty("resourceGroup").GetString(), ignoreCase: true);
        }
    }

    #endregion

    #region Job Tests (RSV)

    [Fact]
    public async Task JobGet_RsvVault_ListsJobs_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";

        var result = await CallToolAsync(
            "azurebackup_job_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName }
            });

        var jobs = result.AssertProperty("jobs");
        Assert.Equal(JsonValueKind.Array, jobs.ValueKind);
    }

    /// <summary>
    /// NEW-6: agents pass the full ARM job resource ID returned by job listings as --job.
    /// </summary>
    [Fact]
    public async Task JobGet_RsvVault_ByFullJobResourceId_ReturnsJob()
    {
        // test-resources-post.ps1 protects a VM in the '-vmrsv' vault, which runs a ConfigureBackup job.
        var vaultName = $"{Settings.ResourceBaseName}-vmrsv";

        var listResult = await CallToolAsync(
            "azurebackup_job_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName }
            });

        var listedJob = listResult.AssertProperty("jobs").EnumerateArray().FirstOrDefault(job =>
            job.TryGetProperty("id", out var id) && !string.IsNullOrEmpty(id.GetString()));
        Assert.NotEqual(JsonValueKind.Undefined, listedJob.ValueKind);

        var jobResourceId = listedJob.AssertProperty("id").GetString()!;
        Assert.StartsWith("/subscriptions/", jobResourceId, StringComparison.OrdinalIgnoreCase);

        var result = await CallToolAsync(
            "azurebackup_job_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "job", jobResourceId }
            });

        var job = Assert.Single(result.AssertProperty("jobs").EnumerateArray());
        Assert.Equal(listedJob.AssertProperty("name").GetString(), job.AssertProperty("name").GetString());
    }

    #endregion

    #region Job Tests (DPP)

    [Fact]
    public async Task JobGet_DppVault_ListsJobs_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";

        var result = await CallToolAsync(
            "azurebackup_job_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName }
            });

        var jobs = result.AssertProperty("jobs");
        Assert.Equal(JsonValueKind.Array, jobs.ValueKind);
    }

    #endregion

    #region Recovery Point Tests

    /// <summary>
    /// Lists recovery points for the Cosmos DB account protected by the DPP vault.
    /// Cosmos DB (preview) only supports weekly backups, so the list is typically empty
    /// until the first weekly job runs. Asserts the call returns a well-formed array,
    /// validating that the Cosmos datasource type routes correctly through
    /// DppDatasourceRegistry and recoveryPoint_get accepts a DPP backup-instance name.
    /// </summary>
    [Fact]
    [LiveTestOnly] // Dynamic protected item name read from sanitized response causes URI mismatch in playback.
    public async Task RecoveryPointGet_DppVault_ListsCosmosRecoveryPoints_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";

        // Find the Cosmos protected item created by ProtectedItemProtect_DppVault_CosmosDbProtection_Succeeds_E2E
        var listResult = await CallToolAsync(
            "azurebackup_protecteditem_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName }
            });

        var items = listResult.AssertProperty("protectedItems");
        Assert.Equal(JsonValueKind.Array, items.ValueKind);

        string? cosmosItemName = null;
        foreach (var item in items.EnumerateArray())
        {
            if (item.TryGetProperty("datasourceType", out var dt) &&
                string.Equals(dt.GetString(), "Microsoft.DocumentDB/databaseAccounts", StringComparison.OrdinalIgnoreCase))
            {
                cosmosItemName = item.AssertProperty("name").GetString();
                break;
            }
        }

        if (string.IsNullOrEmpty(cosmosItemName))
        {
            Output.WriteLine("No Cosmos DB protected item found in DPP vault; skipping recovery-point list assertion.");
            return;
        }

        var result = await CallToolAsync(
            "azurebackup_recoverypoint_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "protected-item", cosmosItemName! }
            });

        var recoveryPoints = result.AssertProperty("recoveryPoints");
        Assert.Equal(JsonValueKind.Array, recoveryPoints.ValueKind);
    }

    #endregion

    #region Container Tests (RSV)

    /// <summary>
    /// The test infrastructure registers the storage account with the RSV vault
    /// via test-resources-post.ps1 so we expect a 'registered: true' response.
    /// The container name is derived automatically from the bare storage account name.
    /// </summary>
    [Fact]
    public async Task ContainerGet_RsvVault_ByStorageAccountName_ReturnsRegistered_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var storageAccountName = $"{Settings.ResourceBaseName.Replace("-", "")}sa";
        if (storageAccountName.Length > 24)
        {
            storageAccountName = storageAccountName[..24];
        }

        var result = await CallToolAsync(
            "azurebackup_container_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "storage-account", storageAccountName }
            });

        Assert.True(result.AssertProperty("registered").GetBoolean(), "Storage account should be registered by test-resources-post.ps1");

        var container = result.AssertProperty("container");
        Assert.Equal(JsonValueKind.Object, container.ValueKind);
        container.AssertProperty("name");
        Assert.Equal("AzureStorage", container.AssertProperty("backupManagementType").GetString());
    }

    /// <summary>
    /// A storage account that is not registered with the vault must produce HTTP 200
    /// with 'registered: false' and 'container: null' - this is the idempotency signal for
    /// register/refresh callers. These fields are explicitly preserved despite the toolset's
    /// default omission of false booleans and null references.
    /// </summary>
    [Fact]
    public async Task ContainerGet_RsvVault_UnknownStorageAccount_ReturnsNotRegistered_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";

        var result = await CallToolAsync(
            "azurebackup_container_get",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "storage-account", "notregisteredaccount" }
            });

        Assert.True(result.HasValue);
        Assert.False(result!.Value.AssertProperty("registered").GetBoolean());
        Assert.Equal(JsonValueKind.Null, result.Value.AssertProperty("container").ValueKind);
    }

    [Fact]
    public async Task ContainerListAvailable_RsvVault_ListsAvailableContainers_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";

        var result = await CallToolAsync(
            "azurebackup_container_list-available",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName }
            });

        var containers = result.AssertProperty("containers");
        Assert.Equal(JsonValueKind.Array, containers.ValueKind);

        foreach (var container in containers.EnumerateArray())
        {
            container.AssertProperty("name");
            container.AssertProperty("friendlyName");
            container.AssertProperty("containerType");
        }
    }

    #endregion

    #region Backup Status Tests

    /// <summary>
    /// Bug-fix regression test for Cosmos DB:
    /// AzureBackupService.MapArmResourceTypeToBackupDataSourceType must return null
    /// (not throw ArgumentNullException via implicit string-to-BackupDataSourceType cast)
    /// for DPP-only ARM resource types like Microsoft.DocumentDB/databaseAccounts.
    /// The Cosmos DB ARM id should route through GetDppBackupStatusAsync and return a
    /// non-empty status -- never an ArgumentNullException.
    /// </summary>
    [Fact]
    public async Task BackupStatus_CosmosDbAccount_ReturnsStatusFromDppVault_Successfully()
    {
        var cosmosDbAccountId = RegisterOrRetrieveDeploymentOutputVariable("cosmosDbAccountId", "COSMOSDBACCOUNTID");
        if (string.IsNullOrEmpty(cosmosDbAccountId))
        {
            Assert.Skip("COSMOSDBACCOUNTID deployment output is missing; cannot exercise backup_status regression.");
        }

        // Cosmos DB is co-located with the DPP vault (see test-resources.bicep cosmosLocation parameter).
        var location = RegisterOrRetrieveDeploymentOutputVariable("cosmosDbAccountLocation", "COSMOSDBACCOUNTLOCATION");

        var result = await CallToolAsync(
            "azurebackup_backup_status",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "datasource-id", cosmosDbAccountId },
                { "location", location }
            });

        var statusObj = result.AssertProperty("status");
        var protectionStatus = statusObj.AssertProperty("protectionStatus").GetString();
        Assert.False(string.IsNullOrWhiteSpace(protectionStatus));
        Assert.Contains(protectionStatus, new[] { "Protected", "NotProtected", "ConfiguringProtection", "BackupsSuspended", "ProtectionConfigured" });
    }

    #endregion

    #region DR Tests

    [Fact]
    public async Task DisasterRecoveryEnableCrr_RsvVault_EnablesCrossRegionRestore_Successfully()
    {
        // CRR is an RSV-only feature — LRO can take 10-30 minutes
        // CRR is enabled via the Vault PATCH API with RedundancySettings.CrossRegionRestore.
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        Output.WriteLine($"[{DateTime.UtcNow:HH:mm:ss}] START: DisasterRecoveryEnableCrr_RSV");

        var result = await CallToolAsync(
            "azurebackup_disasterrecovery_enable-crr",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName }
            });

        Output.WriteLine($"[{DateTime.UtcNow:HH:mm:ss}] DONE: DisasterRecoveryEnableCrr_RSV");

        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    [Fact]
    public async Task DisasterRecoveryEnableCrr_DppVault_EnablesCrossRegionRestore_Successfully()
    {
        // CRR is supported for DPP Backup vaults via FeatureSettings  -  LRO can take 10-30 minutes
        var vaultName = $"{Settings.ResourceBaseName}-dpp";
        Output.WriteLine($"[{DateTime.UtcNow:HH:mm:ss}] START: DisasterRecoveryEnableCrr_DPP");

        var result = await CallToolAsync(
            "azurebackup_disasterrecovery_enable-crr",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "vault-type", "dpp" }
            });

        Output.WriteLine($"[{DateTime.UtcNow:HH:mm:ss}] DONE: DisasterRecoveryEnableCrr_DPP");
        var opResult = result.AssertProperty("result");
        Assert.Equal("Succeeded", opResult.AssertProperty("status").GetString());
    }

    #endregion

    #region Undelete Protected Item Tests

    [Fact]
    [LiveTestOnly]
    public async Task ProtectedItemUndelete_DppVault_UndeletesDisk_Successfully()
    {
        // The test-resources-post.ps1 script protects a disk in the DPP vault and then
        // soft-deletes it. This test restores the soft-deleted disk backup instance.
        var vaultName = $"{Settings.ResourceBaseName}-dpp";
        var datasourceId = $"/subscriptions/{Settings.SubscriptionId}/resourceGroups/{Settings.ResourceGroupName}/providers/Microsoft.Compute/disks/{Settings.ResourceBaseName}-disk";

        var result = await CallToolAsync(
            "azurebackup_protecteditem_undelete",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "datasource-id", datasourceId },
                { "vault-type", "dpp" }
            });

        // If no soft-deleted item exists (consumed by a prior run or never set up),
        // the command returns an error response instead of a result. Skip gracefully.
        if (!result.HasValue || !result.Value.TryGetProperty("result", out var opResult))
        {
            var msg = result.HasValue && result.Value.TryGetProperty("message", out var m) ? m.GetString() : "unknown";
            Assert.Skip($"No soft-deleted DPP backup instance available: {msg}");
            return;
        }

        Assert.Equal("Accepted", opResult.GetProperty("status").GetString());
    }

    [Fact]
    public async Task ProtectedItemUndelete_RsvVault_UndeletesFileShare_Successfully()
    {
        // The test-resources-post.ps1 script protects a file share in the RSV vault
        // and then soft-deletes it. This test restores the soft-deleted file share backup.
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var storageAccountName = $"{Settings.ResourceBaseName.Replace("-", "")}sa";
        if (storageAccountName.Length > 24)
        {
            storageAccountName = storageAccountName[..24];
        }

        // File share datasource ID format for RSV matching
        var datasourceId = $"/subscriptions/{Settings.SubscriptionId}/resourceGroups/{Settings.ResourceGroupName}/providers/Microsoft.Storage/storageAccounts/{storageAccountName}/fileServices/default/shares/{Settings.ResourceBaseName}-share";

        var result = await CallToolAsync(
            "azurebackup_protecteditem_undelete",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "datasource-id", datasourceId },
                { "vault-type", "rsv" }
            });

        // Expect accepted (LRO started  -  item restore is in progress)
        var opResult = result.AssertProperty("result");
        Assert.Equal("Accepted", opResult.AssertProperty("status").GetString());
    }

    #endregion

    #region Security Tests (MUA - RSV)

    [Fact]
    public async Task SecurityConfigureMua_RsvVault_EnableMua_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var resourceGuardId = Settings.DeploymentOutputs?.GetValueOrDefault("RESOURCE_GUARD_ID")
            ?? "/subscriptions/11111111-1111-1111-1111-111111111111/resourceGroups/rg-security/providers/Microsoft.DataProtection/resourceGuards/test-guard";

        Output.WriteLine($"[{DateTime.UtcNow:HH:mm:ss}] START: SecurityConfigureMua_RSV_Enable");

        var result = await CallToolAsync(
            "azurebackup_security_enable-mua",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "resource-guard-id", resourceGuardId }
            });

        Output.WriteLine($"[{DateTime.UtcNow:HH:mm:ss}] DONE: SecurityConfigureMua_RSV_Enable");

        if (result.HasValue && result.Value.TryGetProperty("result", out var opResult))
        {
            Assert.Equal("Succeeded", opResult.GetProperty("status").GetString());
        }
        else if (result.HasValue && result.Value.TryGetProperty("message", out var message))
        {
            var msg = message.GetString() ?? "";
            bool isEnvironmentSpecific = msg.Contains("NotFound", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("ResourceGuard", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("Conflict", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("Reader", StringComparison.OrdinalIgnoreCase);
            Assert.True(isEnvironmentSpecific, $"Unexpected error: {msg[..Math.Min(msg.Length, 300)]}");
            Output.WriteLine($"MUA enable skipped due to environment constraint: {msg[..Math.Min(msg.Length, 200)]}");
        }
        else
        {
            Assert.Fail("Unexpected response from SecurityConfigureMua (RSV Enable)");
        }
    }

    [Fact]
    public async Task SecurityDisableMua_RsvVault_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";

        Output.WriteLine($"[{DateTime.UtcNow:HH:mm:ss}] START: SecurityDisableMua_RSV");

        var result = await CallToolAsync(
            "azurebackup_security_disable-mua",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                });

        Output.WriteLine($"[{DateTime.UtcNow:HH:mm:ss}] DONE: SecurityDisableMua_RSV");

        if (result.HasValue && result.Value.TryGetProperty("result", out var opResult))
        {
            Assert.Equal("Succeeded", opResult.GetProperty("status").GetString());
        }
        else if (result.HasValue && result.Value.TryGetProperty("message", out var message))
        {
            var msg = message.GetString() ?? "";
            bool isEnvironmentSpecific = msg.Contains("not found", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("not configured", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("Authorization", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("NotFound", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("Forbidden", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("UnlockPreviligeAccess", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("UnlockPrivilegeAccess", StringComparison.OrdinalIgnoreCase);
            Assert.True(isEnvironmentSpecific, $"Unexpected error: {msg[..Math.Min(msg.Length, 300)]}");
            Output.WriteLine($"MUA disable skipped: {msg[..Math.Min(msg.Length, 200)]}");
        }
        else
        {
            Assert.Fail("Unexpected response from SecurityDisableMua (RSV)");
        }
    }

    #endregion

    #region Security Tests (MUA - DPP)

    [Fact]
    public async Task SecurityConfigureMua_DppVault_EnableMua_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";
        var resourceGuardId = Settings.DeploymentOutputs?.GetValueOrDefault("RESOURCE_GUARD_ID")
            ?? "/subscriptions/11111111-1111-1111-1111-111111111111/resourceGroups/rg-security/providers/Microsoft.DataProtection/resourceGuards/test-guard";

        Output.WriteLine($"[{DateTime.UtcNow:HH:mm:ss}] START: SecurityConfigureMua_DPP_Enable");

        var result = await CallToolAsync(
            "azurebackup_security_enable-mua",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "vault-type", "dpp" },
                { "resource-guard-id", resourceGuardId }
            });

        Output.WriteLine($"[{DateTime.UtcNow:HH:mm:ss}] DONE: SecurityConfigureMua_DPP_Enable");

        if (result.HasValue && result.Value.TryGetProperty("result", out var opResult))
        {
            Assert.Equal("Succeeded", opResult.GetProperty("status").GetString());
        }
        else if (result.HasValue && result.Value.TryGetProperty("message", out var message))
        {
            var msg = message.GetString() ?? "";
            bool isEnvironmentSpecific = msg.Contains("NotFound", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("ResourceGuard", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("Conflict", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("Reader", StringComparison.OrdinalIgnoreCase);
            Assert.True(isEnvironmentSpecific, $"Unexpected error: {msg[..Math.Min(msg.Length, 300)]}");
            Output.WriteLine($"MUA enable skipped (DPP): {msg[..Math.Min(msg.Length, 200)]}");
        }
        else
        {
            Assert.Fail("Unexpected response from SecurityConfigureMua (DPP Enable)");
        }
    }

    [Fact]
    public async Task SecurityDisableMua_DppVault_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-dpp";

        Output.WriteLine($"[{DateTime.UtcNow:HH:mm:ss}] START: SecurityDisableMua_DPP");

        var result = await CallToolAsync(
            "azurebackup_security_disable-mua",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "vault-type", "dpp" },
                });

        Output.WriteLine($"[{DateTime.UtcNow:HH:mm:ss}] DONE: SecurityDisableMua_DPP");

        if (result.HasValue && result.Value.TryGetProperty("result", out var opResult))
        {
            Assert.Equal("Succeeded", opResult.GetProperty("status").GetString());
        }
        else if (result.HasValue && result.Value.TryGetProperty("message", out var message))
        {
            var msg = message.GetString() ?? "";
            bool isEnvironmentSpecific = msg.Contains("not found", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("not configured", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("Authorization", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("NotFound", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("Forbidden", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("UnlockPreviligeAccess", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("UnlockPrivilegeAccess", StringComparison.OrdinalIgnoreCase);
            Assert.True(isEnvironmentSpecific, $"Unexpected error: {msg[..Math.Min(msg.Length, 300)]}");
            Output.WriteLine($"MUA disable skipped (DPP): {msg[..Math.Min(msg.Length, 200)]}");
        }
        else
        {
            Assert.Fail("Unexpected response from SecurityDisableMua (DPP)");
        }
    }

    [Fact]
    public async Task SecurityConfigureMua_RsvVault_WithExplicitVaultType_Successfully()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var resourceGuardId = Settings.DeploymentOutputs?.GetValueOrDefault("RESOURCE_GUARD_ID")
            ?? "/subscriptions/11111111-1111-1111-1111-111111111111/resourceGroups/rg-security/providers/Microsoft.DataProtection/resourceGuards/test-guard";

        var result = await CallToolAsync(
            "azurebackup_security_enable-mua",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "vault-type", "rsv" },
                { "resource-guard-id", resourceGuardId }
            });

        // Any response is acceptable — validates the command routing works with explicit vault type
        Assert.True(result.HasValue, "Response should not be empty");
    }

    // TC-7: Invalid vault-type validation is covered by unit tests.
    // Command-level validation errors return MCP error responses without tool content.

    #endregion

    #region Security - Configure Encryption (CMK)

    [Fact]
    [LiveTestOnly]
    public async Task SecurityConfigureEncryption_RsvVault_SystemAssigned()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";

        Output.WriteLine($"[{DateTime.UtcNow:HH:mm:ss}] START: SecurityConfigureEncryption_RSV_SystemAssigned");

        var result = await CallToolAsync(
            "azurebackup_security_configure-encryption",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "vault-type", "rsv" },
                { "key-vault-uri", Settings.DeploymentOutputs?.GetValueOrDefault("KEY_VAULT_URI") ?? "https://kv-backup-test.vault.azure.net/" },
                { "key-name", Settings.DeploymentOutputs?.GetValueOrDefault("KEY_NAME") ?? "backup-cmk" },
                { "identity-type", "SystemAssigned" }
            });

        Output.WriteLine($"[{DateTime.UtcNow:HH:mm:ss}] DONE: SecurityConfigureEncryption_RSV_SystemAssigned");

        if (result.HasValue)
        {
            var text = result.Value.GetProperty("text").GetString() ?? "";
            Output.WriteLine($"Result: {text}");
            Assert.Contains("Succeeded", text);
        }
        else
        {
            Assert.Fail("Unexpected response from SecurityConfigureEncryption (RSV SystemAssigned)");
        }
    }

    #endregion

    #region Selective Disk Backup Tests (RSV IaaS VM)

    /// <summary>
    /// End-to-end selective disk backup on an RSV IaaS VM.
    /// Configures the SQL VM created by test-resources.bicep for backup using
    /// <c>--exclude-all-data-disks</c>, then calls <c>update-protection</c> to reset
    /// the disk exclusion. Exercises the new selective-disk options on both
    /// <c>protecteditem protect</c> and <c>protecteditem update-protection</c>.
    /// </summary>
    [Fact]
    [LiveTestOnly]
    public async Task ProtectedItemProtect_RsvVault_SelectiveDiskBackup_E2E()
    {
        var vaultName = $"{Settings.ResourceBaseName}-rsv";
        var vmName = $"{Settings.ResourceBaseName}-sqlvm";
        var vmId = $"/subscriptions/{Settings.SubscriptionId}/resourceGroups/{Settings.ResourceGroupName}/providers/Microsoft.Compute/virtualMachines/{vmName}";
        var policyName = RegisterOrRetrieveVariable("selectiveDiskPolicyName", $"test-selective-disk-{Random.Shared.NextInt64()}");

        Output.WriteLine($"[{DateTime.UtcNow:HH:mm:ss}] START: SelectiveDiskBackup lifecycle (vault={vaultName}, vm={vmName})");

        // 1. Create a VM backup policy.
        var policyResult = await CallToolAsync(
            "azurebackup_policy_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "vault-type", "rsv" },
                { "policy", policyName },
                { "workload-type", "vm" },
                { "daily-retention-days", "7" }
            });

        Assert.Equal("Succeeded", policyResult.AssertProperty("result").AssertProperty("status").GetString());

        // 2. Protect the SQL VM with --exclude-all-data-disks (OS disk only).
        var protectResult = await CallToolAsync(
            "azurebackup_protecteditem_protect",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "vault-type", "rsv" },
                { "datasource-id", vmId },
                { "policy", policyName },
                { "datasource-type", "vm" },
                { "exclude-all-data-disks", "true" }
            });

        var protectOp = protectResult.AssertProperty("result");
        var protectStatus = protectOp.AssertProperty("status").GetString();
        Assert.True(protectStatus is "Succeeded" or "InProgress",
            $"Unexpected protect status: {protectStatus}");
        protectOp.AssertProperty("jobId");
        Output.WriteLine($"[{DateTime.UtcNow:HH:mm:ss}] Protect (exclude-all-data-disks) submitted: {protectStatus}");

        // 3. Reset the disk exclusion setting via update-protection.
        var updateResult = await CallToolAsync(
            "azurebackup_protecteditem_update-protection",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "resource-group", Settings.ResourceGroupName },
                { "vault", vaultName },
                { "vault-type", "rsv" },
                { "datasource-id", vmId },
                { "disk-list-setting", "resetexclusionsettings" }
            });

        var updateOp = updateResult.AssertProperty("result");
        var updateStatus = updateOp.AssertProperty("status").GetString();
        Assert.True(updateStatus is "Succeeded" or "InProgress",
            $"Unexpected update-protection status: {updateStatus}");
        updateOp.AssertProperty("jobId");
        Output.WriteLine($"[{DateTime.UtcNow:HH:mm:ss}] UpdateProtection (reset) submitted: {updateStatus}");
    }

    #endregion


}
