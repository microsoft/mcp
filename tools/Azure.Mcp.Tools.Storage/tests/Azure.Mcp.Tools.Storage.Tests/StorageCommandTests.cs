// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Microsoft.Mcp.Tests;
using Microsoft.Mcp.Tests.Client;
using Microsoft.Mcp.Tests.Client.Helpers;
using Microsoft.Mcp.Tests.Generated.Models;
using Microsoft.Mcp.Tests.Helpers;
using Xunit;

namespace Azure.Mcp.Tools.Storage.Tests;

public class StorageCommandTests(ITestOutputHelper output, TestProxyFixture fixture, LiveServerFixture liveServerFixture)
    : RecordedCommandTestsBase(output, fixture, liveServerFixture)
{
    public override List<BodyKeySanitizer> BodyKeySanitizers =>
    [
        .. base.BodyKeySanitizers,
        new BodyKeySanitizer(new BodyKeySanitizerBody("$..displayName")
        {
            Value = "Sanitized"
        }),
        new BodyKeySanitizer(new BodyKeySanitizerBody("$..id")
        {
            Regex = @"(?<=/tenants/)[0-9a-fA-F-]{36}",
            Value = "00000000-0000-0000-0000-000000000000"
        })
    ];

    public override List<HeaderRegexSanitizer> HeaderRegexSanitizers =>
    [
        ..base.HeaderRegexSanitizers,
        new HeaderRegexSanitizer(new HeaderRegexSanitizerBody("x-ms-operation-identifier")
        {
            Value = "Sanitized"
        }),
        new HeaderRegexSanitizer(new HeaderRegexSanitizerBody("x-ms-owner")
        {
            Value = "00000000-0000-0000-0000-000000000000"
        })
    ];

    public override List<string> DisabledDefaultSanitizers =>
    [
        ..base.DisabledDefaultSanitizers,
        "AZSDK2003"
    ];

    [Fact]
    public async Task Should_query_table_entities_with_filter_and_selection()
    {
        var result = await CallToolAsync("storage_table_entity_query", new()
        {
            { "account", Settings.ResourceBaseName.ToLowerInvariant() },
            { "table", "foo" },
            { "tenant", Settings.TenantId },
            { "filter", "PartitionKey eq 'querytest' and Age gt 30" },
            { "select", new[] { "PartitionKey", "RowKey", "Age" } },
            { "top", 10 }
        });
        var entities = result.AssertProperty("entities");
        Assert.NotEmpty(entities.EnumerateArray());
        foreach (var entity in entities.EnumerateArray())
        {
            Assert.Equal("querytest", entity.GetProperty("PartitionKey").GetString());
            Assert.True(entity.GetProperty("Age").GetInt32() > 30);
            Assert.False(entity.TryGetProperty("CustomerName", out _));
        }
    }

    [Fact]
    public async Task Should_query_table_entities_across_pages()
    {
        var rows = new HashSet<string>();
        string? token = null;
        var completed = false;
        for (var page = 0; page < 10; page++)
        {
            var arguments = new Dictionary<string, object?>
            {
                { "account", Settings.ResourceBaseName.ToLowerInvariant() }, { "table", "foo" },
                { "tenant", Settings.TenantId }, { "filter", "PartitionKey eq 'querytest'" }, { "top", 1 }
            };
            if (token is not null)
            {
                arguments.Add("cursor", token);
            }
            var result = await CallToolAsync("storage_table_entity_query", arguments);
            var entities = result.AssertProperty("entities");
            Assert.InRange(entities.GetArrayLength(), 0, 1);
            foreach (var entity in entities.EnumerateArray())
            {
                Assert.True(rows.Add(entity.GetProperty("RowKey").GetString()!));
            }
            Assert.NotNull(result);
            token = result.Value.TryGetProperty("nextCursor", out var next) ? next.GetString() : null;
            if (token is null)
            {
                completed = true;
                break;
            }
        }
        Assert.True(completed);
        Assert.Equal(3, rows.Count);
    }

    [Fact]
    public async Task Should_list_storage_accounts_by_subscription_id()
    {
        var result = await CallToolAsync(
            "storage_account_get",
            new()
            {
            { "subscription", Settings.SubscriptionId }
            });

        var accounts = result.AssertProperty("accounts");
        Assert.Equal(JsonValueKind.Array, accounts.ValueKind);
        Assert.NotEmpty(accounts.EnumerateArray());
    }

    [Fact]
    public async Task Should_get_storage_account_details_by_subscription_id()
    {
        var result = await CallToolAsync(
            "storage_account_get",
            new()
            {
            { "subscription", Settings.SubscriptionId },
            { "account", Settings.ResourceBaseName }
            });

        var accounts = result.AssertProperty("accounts");
        Assert.Equal(JsonValueKind.Array, accounts.ValueKind);
        Assert.Equal(1, accounts.GetArrayLength());

        var account = accounts.EnumerateArray().First();
        var name = account.GetProperty("name");
        Assert.Equal(Settings.ResourceBaseName, name.GetString());

        var location = account.GetProperty("location");
        Assert.NotNull(location.GetString());

        var kind = account.GetProperty("kind");
        Assert.Equal("StorageV2", kind.GetString());

        var skuName = account.GetProperty("skuName");
        Assert.Equal(TestMode == TestMode.Playback ? "Sanitized" : "Standard_LRS", skuName.GetString());

        var hnsEnabled = account.GetProperty("hnsEnabled");
        Assert.True(hnsEnabled.GetBoolean());
    }

    [Fact]
    public async Task Should_get_storage_account_details_by_subscription_name()
    {
        var result = await CallToolAsync(
            "storage_account_get",
            new()
            {
            { "subscription", Settings.SubscriptionName },
            { "account", Settings.ResourceBaseName }
            });

        var accounts = result.AssertProperty("accounts");
        Assert.Equal(JsonValueKind.Array, accounts.ValueKind);
        Assert.Equal(1, accounts.GetArrayLength());

        var account = accounts.EnumerateArray().First();
        var name = account.GetProperty("name");
        Assert.Equal(Settings.ResourceBaseName, name.GetString());

        var kind = account.GetProperty("kind");
        Assert.Equal("StorageV2", kind.GetString());
    }

    [Fact]
    public async Task Should_get_storage_account_details_with_tenant_id()
    {
        var result = await CallToolAsync(
            "storage_account_get",
            new()
            {
            { "subscription", Settings.SubscriptionName },
            { "tenant", Settings.TenantId },
            { "account", Settings.ResourceBaseName }
            });

        var accounts = result.AssertProperty("accounts");
        Assert.Equal(JsonValueKind.Array, accounts.ValueKind);
        Assert.Equal(1, accounts.GetArrayLength());

        var account = accounts.EnumerateArray().First();
        var name = account.GetProperty("name");
        Assert.Equal(Settings.ResourceBaseName, name.GetString());
    }

    [Fact()]
    public async Task Should_get_storage_account_details_with_tenant_name()
    {
        Assert.SkipWhen(Settings.IsServicePrincipal, TenantNameReason);

        var result = await CallToolAsync(
            "storage_account_get",
            new()
            {
            { "subscription", Settings.SubscriptionName },
            { "tenant", Settings.TenantName },
            { "account", Settings.ResourceBaseName }
            });

        var accounts = result.AssertProperty("accounts");
        Assert.Equal(JsonValueKind.Array, accounts.ValueKind);
        Assert.Equal(1, accounts.GetArrayLength());

        var account = accounts.EnumerateArray().First();
        var name = account.GetProperty("name");
        Assert.Equal(Settings.ResourceBaseName, name.GetString());
    }

    [Fact]
    public async Task Should_list_storage_accounts_by_subscription_name()
    {
        var result = await CallToolAsync(
            "storage_account_get",
            new()
            {
            { "subscription", Settings.SubscriptionName }
            });

        var accounts = result.AssertProperty("accounts");
        Assert.Equal(JsonValueKind.Array, accounts.ValueKind);
        Assert.NotEmpty(accounts.EnumerateArray());
    }

    [Fact]
    public async Task Should_list_storage_accounts_by_subscription_name_with_tenant_id()
    {
        var result = await CallToolAsync(
            "storage_account_get",
            new()
            {
            { "subscription", Settings.SubscriptionName },
            { "tenant", Settings.TenantId }
            });

        var accounts = result.AssertProperty("accounts");
        Assert.Equal(JsonValueKind.Array, accounts.ValueKind);
        Assert.NotEmpty(accounts.EnumerateArray());
    }

    [Fact()]
    public async Task Should_list_storage_accounts_by_subscription_name_with_tenant_name()
    {
        Assert.SkipWhen(Settings.IsServicePrincipal, TenantNameReason);

        var result = await CallToolAsync(
            "storage_account_get",
            new()
            {
            { "subscription", Settings.SubscriptionName },
            { "tenant", Settings.TenantName }
            });

        var accounts = result.AssertProperty("accounts");
        Assert.Equal(JsonValueKind.Array, accounts.ValueKind);
        Assert.NotEmpty(accounts.EnumerateArray());
    }

    [Fact]
    public async Task Should_list_blobs_in_container()
    {
        await AssertListingPagesAsync(
            "storage_blob_get",
            "blobs",
            new()
            {
            { "tenant", Settings.TenantId },
            { "account", Settings.ResourceBaseName },
            { "container", "bar" },
            });
    }

    [Fact]
    public async Task Should_list_blobs_in_container_with_prefix()
    {
        await AssertListingPagesAsync(
            "storage_blob_get",
            "blobs",
            new()
            {
            { "tenant", Settings.TenantId },
            { "account", Settings.ResourceBaseName },
            { "container", "bar" },
            { "prefix", "pagination-" }
            });
    }

    [Fact]
    public async Task Should_list_blob_hierarchy()
    {
        var result = await CallToolAsync(
            "storage_blob_get",
            new()
            {
                { "tenant", Settings.TenantId },
                { "account", Settings.ResourceBaseName },
                { "container", "bar" },
                { "prefix", "hierarchy/" },
                { "delimiter", "/" }
            });

        Assert.NotNull(result);
        var blobs = result.AssertProperty("blobs");
        Assert.Equal(["hierarchy/root.txt", "hierarchy/second.txt"],
            blobs.EnumerateArray().Select(blob => blob.GetProperty("name").GetString()));
        var prefixes = result.AssertProperty("prefixes");
        Assert.Equal(["hierarchy/subfolder/"], prefixes.EnumerateArray().Select(prefix => prefix.GetString()));
        Assert.False(result.Value.TryGetProperty("nextCursor", out _));
    }

    [Fact]
    public async Task Should_browse_blob_subfolder()
    {
        var result = await CallToolAsync(
            "storage_blob_get",
            new()
            {
                { "tenant", Settings.TenantId },
                { "account", Settings.ResourceBaseName },
                { "container", "bar" },
                { "prefix", "hierarchy/subfolder/" },
                { "delimiter", "/" }
            });

        Assert.NotNull(result);
        var blobs = result.AssertProperty("blobs");
        Assert.Equal("hierarchy/subfolder/child.txt", Assert.Single(blobs.EnumerateArray()).GetProperty("name").GetString());
        var prefixes = result.AssertProperty("prefixes");
        Assert.Equal("hierarchy/subfolder/nested/", Assert.Single(prefixes.EnumerateArray()).GetString());
        Assert.False(result.Value.TryGetProperty("nextCursor", out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("/")]
    public async Task Should_page_blob_listing(string? delimiter)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var prefixes = new HashSet<string>(StringComparer.Ordinal);
        var tokens = new HashSet<string>(StringComparer.Ordinal);
        Dictionary<string, object?> arguments = new()
        {
            { "tenant", Settings.TenantId },
            { "account", Settings.ResourceBaseName },
            { "container", "bar" },
            { "prefix", "pagination-" }
        };
        if (delimiter is not null)
        {
            arguments["delimiter"] = delimiter;
        }

        string? cursor;
        var pageCount = 0;
        do
        {
            Assert.InRange(++pageCount, 1, 10);
            var result = await CallToolAsync("storage_blob_get", arguments);
            Assert.NotNull(result);
            var blobs = result.AssertProperty("blobs");
            var pagePrefixes = delimiter is null ? default : result.AssertProperty("prefixes");
            Assert.InRange(blobs.GetArrayLength() + (delimiter is null ? 0 : pagePrefixes.GetArrayLength()), 0, 100);
            foreach (var blob in blobs.EnumerateArray())
            {
                var name = blob.GetProperty("name").GetString();
                Assert.NotNull(name);
                Assert.StartsWith("pagination-", name);
                Assert.True(names.Add(name), $"Duplicate blob: {name}");
            }

            if (delimiter is not null)
            {
                foreach (var prefix in pagePrefixes.EnumerateArray())
                {
                    var name = prefix.GetString();
                    Assert.NotNull(name);
                    Assert.StartsWith("pagination-", name);
                    Assert.True(prefixes.Add(name), $"Duplicate prefix: {name}");
                }
            }

            cursor = result.Value.TryGetProperty("nextCursor", out var token) ? token.GetString() : null;
            if (cursor is not null)
            {
                Assert.True(tokens.Add(cursor), "The cursor must advance on each page.");
                arguments["cursor"] = cursor;
            }
        } while (cursor is not null);

        Assert.True(pageCount > 1);
        Assert.Equal(101, names.Count);
        Assert.Empty(prefixes);
    }

    [Fact]
    public async Task Should_get_blob_details()
    {
        var result = await CallToolAsync(
            "storage_blob_get",
            new()
            {
            { "tenant", Settings.TenantId },
            { "account", Settings.ResourceBaseName },
            { "container", "bar" },
            { "blob", "README.md" },
            });

        var blobs = result.AssertProperty("blobs");
        Assert.Equal(JsonValueKind.Array, blobs.ValueKind);
        Assert.Equal(1, blobs.GetArrayLength());

        var blobInfo = blobs.EnumerateArray().First();
        Assert.Equal(JsonValueKind.Object, blobInfo.ValueKind);

        // Verify the blob has basic properties
        var contentLength = blobInfo.GetProperty("contentLength");
        Assert.True(contentLength.GetInt64() > 0);

        var contentType = blobInfo.GetProperty("contentType");
        Assert.NotNull(contentType.GetString());

        var lastModified = blobInfo.GetProperty("lastModified");
        Assert.NotEqual(default, lastModified.GetDateTimeOffset());
    }

    [Fact]
    public async Task Should_upload_blob()
    {
        if (await AssertLocalToolIsUnavailableInHttpMode("storage_blob_upload"))
        {
            return;
        }

        // Create a temporary file to upload
        var tempFileName = RegisterOrRetrieveVariable("blobName", $"test-upload-{DateTime.UtcNow.Ticks}.txt");
        var tempFilePath = Path.Combine(Path.GetTempPath(), tempFileName);
        var testContent = "This is a test file for blob upload";

        try
        {
            await File.WriteAllTextAsync(tempFilePath, testContent, TestContext.Current.CancellationToken);

            var result = await CallToolAsync(
                "storage_blob_upload",
                new()
                {
                    { "tenant", Settings.TenantId },
                    { "account", Settings.ResourceBaseName },
                    { "container", "bar" },
                    { "blob", tempFileName },
                    { "local-file-path", tempFilePath }
                });

            // Verify upload details
            var blobName = result.AssertProperty("blob");
            Assert.Equal(tempFileName, blobName.GetString());

            var containerName = result.AssertProperty("container");
            Assert.Equal("bar", containerName.GetString());

            var uploadedFile = result.AssertProperty("uploadedFile");
            Assert.Equal(tempFilePath, uploadedFile.GetString());

            var eTag = result.AssertProperty("eTag");
            Assert.NotNull(eTag.GetString());
            Assert.NotEmpty(eTag.GetString()!);
        }
        finally
        {
            // Clean up the temporary file
            if (File.Exists(tempFilePath))
            {
                File.Delete(tempFilePath);
            }
        }
    }

    [Fact]
    public async Task Should_list_containers()
    {
        await AssertListingPagesAsync(
            "storage_blob_container_get",
            "containers",
            new()
            {
            { "tenant", Settings.TenantId },
            { "account", Settings.ResourceBaseName }
            });
    }

    [Fact]
    public async Task Should_list_containers_with_prefix()
    {
        await AssertListingPagesAsync(
            "storage_blob_container_get",
            "containers",
            new()
            {
            { "tenant", Settings.TenantId },
            { "account", Settings.ResourceBaseName },
            { "prefix", "pagination-" }
            });
    }

    [Fact]
    public async Task Should_get_container_details()
    {
        var result = await CallToolAsync(
            "storage_blob_container_get",
            new()
            {
            { "account", Settings.ResourceBaseName },
            { "container", "bar" }
            });

        var actual = result.AssertProperty("containers");
        Assert.Equal(JsonValueKind.Array, actual.ValueKind);
        Assert.Equal(1, actual.GetArrayLength());

        var container = actual.EnumerateArray().First();
        Assert.Equal(JsonValueKind.Object, container.ValueKind);
    }

    [Fact]
    public async Task Should_create_container()
    {
        var containerName = RegisterOrRetrieveVariable("containerName", $"test-container-{DateTime.UtcNow.Ticks}");

        var result = await CallToolAsync(
            "storage_blob_container_create",
            new()
            {
            { "account", Settings.ResourceBaseName },
            { "container", containerName }
            });

        var actual = result.AssertProperty("container");
        Assert.Equal(JsonValueKind.Object, actual.ValueKind);
        actual.AssertProperty("lastModified");
        actual.AssertProperty("eTag");
        actual.AssertProperty("publicAccess");
    }

    [Fact]
    public async Task Should_CreateStorageAccount_Successfully()
    {
        // Arrange - Use a unique account name for testing
        var uniqueAccountName = RegisterOrRetrieveVariable("createdAccount", $"testacct{DateTime.UtcNow:MMddHHmmss}");
        var resourceGroupName = RegisterOrRetrieveVariable("resourceGroupName", Settings.ResourceGroupName);

        var result = await CallToolAsync(
            "storage_account_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "account", uniqueAccountName },
                { "resource-group", resourceGroupName },
                { "location", "eastus" },
                { "sku", "Standard_LRS" }
            });

        // Assert
        var account = result.AssertProperty("account");
        Assert.Equal(JsonValueKind.Object, account.ValueKind);

        // Check account properties
        var name = account.GetProperty("name").GetString();
        Assert.Equal(TestMode == TestMode.Playback ? "Sanitized" : uniqueAccountName, name);

        var location = account.GetProperty("location").GetString();
        Assert.Equal("eastus", location);

        var kind = account.GetProperty("kind").GetString();
        Assert.Equal("StorageV2", kind);

        var skuName = account.GetProperty("skuName").GetString();
        Assert.Equal(TestMode == TestMode.Playback ? "Sanitized" : "Standard_LRS", skuName);
    }

    [Fact]
    public async Task Should_CreateStorageAccount_WithSharedKeyAccess()
    {
        var accountName = RegisterOrRetrieveVariable(
            "createdAccountWithSharedKeyAccess",
            $"testacct{Guid.NewGuid():N}"[..24]);

        var result = await CallToolAsync(
            "storage_account_create",
            new()
            {
                { "subscription", Settings.SubscriptionId },
                { "account", accountName },
                { "resource-group", Settings.ResourceGroupName },
                { "location", "eastus" },
                { "allow-shared-key-access", true }
            });

        var account = result.AssertProperty("account");
        Assert.Equal(TestMode == TestMode.Playback ? "Sanitized" : accountName, account.GetProperty("name").GetString());
        var properties = account.GetProperty("properties");
        Assert.True(properties.GetProperty("allowSharedKeyAccess").GetBoolean());
    }

    [Fact]
    public async Task Should_list_storage_tables_with_tenant_id()
    {
        await AssertListingPagesAsync(
            "storage_table_list",
            "tables",
            new()
            {
            { "tenant", Settings.TenantId },
            { "account", Settings.ResourceBaseName },
            });
    }

    [Fact]
    public async Task Should_list_storage_tables_with_tenant_name()
    {
        Assert.SkipWhen(Settings.IsServicePrincipal, TenantNameReason);

        await AssertListingPagesAsync(
            "storage_table_list",
            "tables",
            new()
            {
            { "tenant", Settings.TenantName },
            { "account", Settings.ResourceBaseName },
            });
    }

    private async Task AssertListingPagesAsync(string tool, string collection, Dictionary<string, object?> parameters)
    {
        var cursors = new HashSet<string>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            var result = await CallToolAsync(tool, parameters);
            var items = result.AssertProperty(collection);
            Assert.Equal(JsonValueKind.Array, items.ValueKind);
            Assert.InRange(items.GetArrayLength(), 0, 100);
            foreach (var item in items.EnumerateArray())
            {
                var name = collection == "tables" ? item.GetString() : item.GetProperty("name").GetString();
                Assert.NotNull(name);
                Assert.True(names.Add(name), "The service returned a duplicate resource across pages.");
                if (parameters.TryGetValue("prefix", out var prefix) && prefix is string namePrefix)
                {
                    Assert.StartsWith(namePrefix, name, StringComparison.Ordinal);
                }
            }
            if (!result!.Value.TryGetProperty("nextCursor", out var nextCursor) || nextCursor.ValueKind == JsonValueKind.Null)
            {
                break;
            }

            var cursor = nextCursor.GetString();
            Assert.False(string.IsNullOrEmpty(cursor));
            Assert.True(cursors.Add(cursor), "The service repeated a continuation cursor.");
            parameters["cursor"] = cursor;
        }

        Assert.NotEmpty(cursors);
        var fixturePrefix = collection == "tables" ? "Pagination" : "pagination-";
        Assert.Equal(101, names.Count(name => name.StartsWith(fixturePrefix, StringComparison.Ordinal)));
    }
}
