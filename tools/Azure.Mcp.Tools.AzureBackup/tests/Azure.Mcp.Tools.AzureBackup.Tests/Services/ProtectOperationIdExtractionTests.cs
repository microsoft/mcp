// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ClientModel.Primitives;
using System.Net;
using Azure.Core;
using Azure.Identity;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tests.Helpers;
using Azure.Mcp.Tools.AzureBackup.Services;
using Azure.ResourceManager;
using Azure.ResourceManager.DataProtectionBackup.Models;
using NSubstitute;
using NSubstitute.Extensions;
using Xunit;

namespace Azure.Mcp.Tools.AzureBackup.Tests.Services;

// Regression coverage for the de-conflation of the async operation id (from the
// Azure-AsyncOperation response header) from a real backup job id. The command-level
// tests mock IAzureBackupService, so they never exercise the service-level extraction.
// These tests drive the real DppBackupOperations / RsvBackupOperations against a mock
// ARM transport and assert that JobId stays null while OperationId carries the parsed
// async operation id.
public class ProtectOperationIdExtractionTests
{
    private const string Subscription = "22222222-2222-2222-2222-222222222222";
    private const string ResourceGroup = "rg";
    private const string VaultName = "vault";
    private const string OperationId = "33333333-3333-3333-3333-333333333333";
    private const string JobId = "44444444-4444-4444-4444-444444444444";
    private const string StorageAccounts = $"/subscriptions/{Subscription}/resourceGroups/data/providers/Microsoft.Storage/storageAccounts";
    private const string ShareId = $"{StorageAccounts}/account1/fileServices/default/shares/share1";
    private const string Container = "StorageContainer;Storage;data;account1";

    private static string AsyncOperationUrl(string resourceType) =>
        $"https://management.azure.com/subscriptions/{Subscription}/resourceGroups/{ResourceGroup}" +
        $"/providers/{resourceType}/{VaultName}/backupOperationResults/{OperationId}?api-version=2024-04-01";

    [Fact]
    public async Task UndeleteProtectedItemAsync_DppAsyncOperationResponse_ReturnsOperationIdWithoutJobId()
    {
        const string datasourceId =
            "/subscriptions/22222222-2222-2222-2222-222222222222/resourceGroups/rg" +
            "/providers/Microsoft.Compute/disks/mydisk";

        using var handler = CreateDppHandler(datasourceId);
        using var client = new HttpClient(handler);

        var result = await new DppBackupOperations(CreateAzureService(client))
            .UndeleteProtectedItemAsync(
                VaultName, ResourceGroup, Subscription, datasourceId, tenant: null,
                TestContext.Current.CancellationToken);

        Assert.Equal("Accepted", result.Status);
        Assert.Null(result.JobId);
        Assert.Equal(OperationId, result.OperationId);
        Assert.Contains("it is not a backup job id", result.Message);
    }

    [Fact]
    public async Task ProtectItemAsync_RsvAsyncOperationResponseWithoutMatchingJob_ReturnsOperationIdWithoutJobId()
    {
        const string datasourceId =
            "/subscriptions/22222222-2222-2222-2222-222222222222/resourceGroups/rg" +
            "/providers/Microsoft.Compute/virtualMachines/myvm";

        var requests = new List<(HttpMethod Method, string Path)>();
        using var handler = CreateRsvHandler(requests);
        using var client = new HttpClient(handler);

        var result = await new RsvBackupOperations(CreateAzureService(client))
            .ProtectItemAsync(
                VaultName, ResourceGroup, Subscription, datasourceId, "DefaultPolicy",
                containerName: null, datasourceType: null, diskExclusion: null, tenant: null,
                TestContext.Current.CancellationToken);

        Assert.Equal("Accepted", result.Status);
        Assert.Null(result.JobId);
        Assert.Equal(OperationId, result.OperationId);
        Assert.Contains("it is not a backup job id", result.Message);

        // Job polling must be skipped: the only backupJobs call is the no-match lookup, and
        // the job resource GET used by WaitForJobAsync is never issued.
        Assert.Single(requests, r => r.Method == HttpMethod.Get && r.Path.EndsWith("/backupJobs"));
        Assert.DoesNotContain(requests, r => r.Path.Contains("/backupJobs/"));
    }

    [Fact]
    public async Task ProtectFileShare_ReturnsNameUsableByGetForTheRequestedAccount()
    {
        var requests = new List<(HttpMethod Method, string Path)>();
        var target = FileShare("account1", "OpaqueKey");
        var items = string.Join(",", FileShare("account2", "other"), FileShare("account1", "other-share", "share2"), target);
        using var handler = CreateRsvHandler(requests, items, target, jobStatus: "Completed");
        using var client = new HttpClient(handler);
        var operations = new RsvBackupOperations(CreateAzureService(client));
        var token = TestContext.Current.CancellationToken;

        var result = await operations.ProtectItemAsync(
            VaultName, ResourceGroup, Subscription, ShareId, "policy", null, "AzureFileShare", null, null, token);

        Assert.Equal("Completed", result.Status);
        Assert.Equal(OperationId, result.OperationId);
        Assert.Equal(JobId, result.JobId);
        var put = Assert.Single(requests, r => r.Method == HttpMethod.Put);
        Assert.EndsWith("/protectedItems/AzureFileShare;share1", Uri.UnescapeDataString(put.Path));
        Assert.Equal("AzureFileShare;OpaqueKey", result.ProtectedItemName);

        var item = await operations.GetProtectedItemAsync(
            VaultName, ResourceGroup, Subscription, result.ProtectedItemName!, Container, null, token);
        Assert.Equal(result.ProtectedItemName, item.Name);
        Assert.Equal("share1", item.Details?.FriendlyName);
    }

    [Fact]
    public async Task ProtectFileShare_FailedJobDoesNotLookUpAnExistingShare()
    {
        var requests = new List<(HttpMethod Method, string Path)>();
        using var handler = CreateRsvHandler(requests, jobStatus: "Failed");
        using var client = new HttpClient(handler);

        var result = await new RsvBackupOperations(CreateAzureService(client)).ProtectItemAsync(
            VaultName, ResourceGroup, Subscription, ShareId, "policy", null, "AzureFileShare", null, null,
            TestContext.Current.CancellationToken);

        Assert.Equal("Failed", result.Status);
        Assert.Equal(JobId, result.JobId);
        Assert.Equal(OperationId, result.OperationId);
        Assert.NotNull(result.ErrorMessage);
        Assert.Null(result.ProtectedItemName);
        Assert.DoesNotContain(requests, r => r.Path.EndsWith("/backupProtectedItems"));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("other-account")]
    [InlineData("ambiguous")]
    [InlineData("denied")]
    [InlineData("authentication-failed")]
    public async Task ProtectFileShare_UnresolvedNamePreservesAcceptedOperation(string scenario)
    {
        var items = scenario switch
        {
            "other-account" => FileShare("account2", "other"),
            "ambiguous" => FileShare("account1", "first") + "," + FileShare("account1", "second"),
            "denied" => null,
            _ => string.Empty
        };
        var requests = new List<(HttpMethod Method, string Path)>();
        using var handler = CreateRsvHandler(requests, items);
        using var client = new HttpClient(handler);
        var service = CreateAzureService(client);
        if (scenario == "authentication-failed")
        {
            var credential = await service.GetTokenCredentialAsync(null, TestContext.Current.CancellationToken);
            credential.GetTokenAsync(Arg.Any<TokenRequestContext>(), Arg.Any<CancellationToken>())
                .Returns(_ => requests.Any(r => r.Path.EndsWith("/backupJobs"))
                    ? throw new AuthenticationFailedException("Could not acquire a token for the item lookup.")
                    : new AccessToken("test-token", DateTimeOffset.UtcNow.AddHours(1)));
        }

        var result = await new RsvBackupOperations(service).ProtectItemAsync(
            VaultName, ResourceGroup, Subscription, ShareId, "policy", Container, "afs", null, null,
            TestContext.Current.CancellationToken);

        Assert.Single(requests, r => r.Method == HttpMethod.Put);
        Assert.Equal("Accepted", result.Status);
        Assert.Equal(OperationId, result.OperationId);
        Assert.Null(result.JobId);
        Assert.Null(result.ErrorMessage);
        Assert.Null(result.ProtectedItemName);
        Assert.Contains("without --protected-item", result.Message);
    }

    private static string FileShare(string account, string key, string friendlyName = "share1") => $$"""
        {
          "id": "/subscriptions/{{Subscription}}/resourceGroups/rg/providers/Microsoft.RecoveryServices/vaults/vault/backupFabrics/Azure/protectionContainers/StorageContainer;Storage;data;{{account}}/protectedItems/AzureFileShare;{{key}}",
          "name": "AzureFileShare;{{key}}",
          "type": "Microsoft.RecoveryServices/vaults/backupFabrics/protectionContainers/protectedItems",
          "properties": {
            "protectedItemType": "AzureFileShareProtectedItem",
            "workloadType": "AzureFileShare",
            "backupManagementType": "AzureStorage",
            "friendlyName": "{{friendlyName}}",
            "sourceResourceId": "{{StorageAccounts}}/{{account}}",
            "containerName": "Storage;data;{{account}}"
          }
        }
        """;

    private static IAzureService CreateAzureService(HttpClient client)
    {
        var credential = Substitute.For<TokenCredential>();
        credential.GetTokenAsync(Arg.Any<TokenRequestContext>(), Arg.Any<CancellationToken>())
            .Returns(new AccessToken("test-token", DateTimeOffset.UtcNow.AddHours(1)));
        var service = AzureServiceTestHelpers.CreateAzureService();
        service.ResolveTenantIdAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult<string?>(null));
        AzureServiceTestHelpers.ConfigureArmClientOptions(service, client, ArmEnvironment.AzurePublicCloud);
        service.GetClient().Returns(client);
        service.GetTokenCredentialAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(credential);
        return service;
    }

    private static HttpMessageHandler CreateDppHandler(string datasourceId)
    {
        var instanceId = new ResourceIdentifier(
            $"/subscriptions/{Subscription}/resourceGroups/{ResourceGroup}" +
            $"/providers/Microsoft.DataProtection/backupVaults/{VaultName}/deletedBackupInstances/mydisk-instance");
        var properties = new DeletedDataProtectionBackupInstanceProperties(
            new DataSourceInfo(new ResourceIdentifier(datasourceId)),
            new BackupInstancePolicyInfo(new ResourceIdentifier(
                $"/subscriptions/{Subscription}/resourceGroups/{ResourceGroup}" +
                $"/providers/Microsoft.DataProtection/backupVaults/{VaultName}/backupPolicies/DefaultPolicy")),
            "DeletedBackupInstance");
        var instanceData = ArmDataProtectionBackupModelFactory.DeletedDataProtectionBackupInstanceData(
            instanceId, "mydisk-instance",
            new ResourceType("Microsoft.DataProtection/backupVaults/deletedBackupInstances"),
            systemData: null, properties);

        var instanceJson = ModelReaderWriter.Write(instanceData, new ModelReaderWriterOptions("J")).ToString();
        var listJson = $$"""{"value":[{{instanceJson}}]}""";

        var handler = Substitute.For<HttpMessageHandler>();
        handler.ReturnsForAll(callInfo =>
        {
            var request = callInfo.Arg<HttpRequestMessage>();
            var path = request.RequestUri!.AbsolutePath;

            if (request.Method == HttpMethod.Get && path.EndsWith("/deletedBackupInstances"))
            {
                return JsonResponse(HttpStatusCode.OK, listJson);
            }

            if (request.Method == HttpMethod.Post && path.EndsWith("/undelete"))
            {
                return AsyncOperationResponse("Microsoft.DataProtection/backupVaults");
            }

            return JsonResponse(HttpStatusCode.NotFound, """{"error":{"code":"Unexpected","message":"unexpected request"}}""");
        });
        return handler;
    }

    private static string ConfigureJob(string status) => $$"""
        {
          "id": "/subscriptions/{{Subscription}}/resourceGroups/{{ResourceGroup}}/providers/Microsoft.RecoveryServices/vaults/{{VaultName}}/backupJobs/{{JobId}}",
          "name": "{{JobId}}",
          "type": "Microsoft.RecoveryServices/vaults/backupJobs",
          "properties": {
            "jobType": "AzureStorageJob",
            "operation": "ConfigureBackup",
            "status": "{{status}}",
            "startTime": "{{DateTimeOffset.UtcNow:O}}"
          }
        }
        """;

    private static HttpMessageHandler CreateRsvHandler(
        List<(HttpMethod Method, string Path)> requests, string? items = null, string? target = null, string? jobStatus = null)
    {
        var vaultJson = $$"""
            {
              "id": "/subscriptions/{{Subscription}}/resourceGroups/{{ResourceGroup}}/providers/Microsoft.RecoveryServices/vaults/{{VaultName}}",
              "name": "{{VaultName}}",
              "type": "Microsoft.RecoveryServices/vaults",
              "location": "eastus",
              "sku": { "name": "Standard" },
              "properties": { "provisioningState": "Succeeded" }
            }
            """;

        var handler = Substitute.For<HttpMessageHandler>();
        handler.ReturnsForAll(callInfo =>
        {
            var request = callInfo.Arg<HttpRequestMessage>();
            var path = request.RequestUri!.AbsolutePath;
            requests.Add((request.Method, path));

            if (request.Method == HttpMethod.Get && path.EndsWith($"/vaults/{VaultName}"))
            {
                return JsonResponse(HttpStatusCode.OK, vaultJson);
            }

            if (request.Method == HttpMethod.Post && path.EndsWith("/inquire", StringComparison.OrdinalIgnoreCase))
            {
                return JsonResponse(HttpStatusCode.Conflict, "{}");
            }

            if (request.Method == HttpMethod.Get && path.EndsWith("/backupProtectedItems"))
            {
                return items is null
                    ? JsonResponse(HttpStatusCode.Forbidden, """{"error":{"code":"AuthorizationFailed","message":"denied"}}""")
                    : JsonResponse(HttpStatusCode.OK, $$"""{ "value": [ {{items}} ] }""");
            }

            if (request.Method == HttpMethod.Get && target is not null &&
                Uri.UnescapeDataString(path).EndsWith($"/{Container}/protectedItems/AzureFileShare;OpaqueKey", StringComparison.Ordinal))
            {
                return JsonResponse(HttpStatusCode.OK, target);
            }

            if (request.Method == HttpMethod.Put && path.Contains("/protectedItems/"))
            {
                return AsyncOperationResponse("Microsoft.RecoveryServices/vaults");
            }

            if (request.Method == HttpMethod.Get && path.EndsWith("/backupJobs"))
            {
                var jobs = jobStatus is null ? string.Empty : ConfigureJob("InProgress");
                return JsonResponse(HttpStatusCode.OK, $$"""{ "value": [ {{jobs}} ] }""");
            }

            if (request.Method == HttpMethod.Get && jobStatus is not null && path.EndsWith($"/backupJobs/{JobId}"))
            {
                return JsonResponse(HttpStatusCode.OK, ConfigureJob(jobStatus));
            }

            return JsonResponse(HttpStatusCode.NotFound, """{"error":{"code":"Unexpected","message":"unexpected request"}}""");
        });
        return handler;
    }

    private static Task<HttpResponseMessage> JsonResponse(HttpStatusCode status, string body) =>
        Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent(body, null, "application/json")
        });

    private static Task<HttpResponseMessage> AsyncOperationResponse(string resourceType)
    {
        var response = new HttpResponseMessage(HttpStatusCode.Accepted)
        {
            Content = new StringContent(string.Empty, null, "application/json")
        };
        response.Headers.TryAddWithoutValidation("Azure-AsyncOperation", AsyncOperationUrl(resourceType));
        return Task.FromResult(response);
    }
}
