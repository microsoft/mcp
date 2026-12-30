// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Azure.Core;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tests.Helpers;
using Azure.Mcp.Tools.AzureBackup.Models;
using Azure.Mcp.Tools.AzureBackup.Services;
using Azure.ResourceManager;
using NSubstitute;
using NSubstitute.Extensions;
using Xunit;

namespace Azure.Mcp.Tools.AzureBackup.Tests.Services;

public class RsvBackupOperationsInquireTests
{
    private const string Subscription = "22222222-2222-2222-2222-222222222222";
    private const string VmContainer = "VMAppContainer;Compute;vm-rg;sqlvm";
    private const string StorageContainer = "StorageContainer;Storage;rg;storage";

    [Fact]
    public void WorkloadInquiryTypeNames_ComeFromRegistryFlag()
    {
        var expected = RsvDatasourceRegistry.AllProfiles
            .Where(p => p.SupportsWorkloadInquiry)
            .Select(p => p.FriendlyName);

        Assert.Equal(expected, RsvDatasourceRegistry.WorkloadInquiryTypeNames);
        Assert.Equal(["SQL"], RsvDatasourceRegistry.WorkloadInquiryTypeNames);
    }

    [Theory]
    [InlineData("VM")]
    [InlineData("AzureFileShare")]
    [InlineData("SAPHANA")]
    [InlineData("SAPASE")]
    [InlineData("unknown")]
    [InlineData(null)]
    public void ResolveForWorkloadInquiry_RejectsTypesNotEnabled(string? workloadType)
    {
        Assert.Null(RsvDatasourceRegistry.ResolveForWorkloadInquiry(workloadType));
    }

    [Theory]
    [InlineData("SQL")]
    [InlineData("mssql")]
    public async Task InquireContainerAsync_WorkloadType_SendsRegistryFilterAndWorkloadMessage(string workloadType)
    {
        var requests = new List<HttpRequestMessage>();
        using var handler = CreateHandler(requests, HttpStatusCode.Accepted);
        using var client = new HttpClient(handler);

        var result = await InquireAsync(client, VmContainer, workloadType);

        var request = Assert.Single(requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.EndsWith($"/protectionContainers/{VmContainer}/inquire", Uri.UnescapeDataString(request.RequestUri!.AbsolutePath));
        Assert.Contains(
            $"$filter=workloadType eq '{RsvDatasourceRegistry.SqlDatabase.ApiWorkloadType}'",
            Uri.UnescapeDataString(request.RequestUri.Query));
        Assert.Equal("Accepted", result.Status);
        Assert.Contains("SQL databases", result.Message);
        Assert.Contains("protectableitem list --workload-type SQL", result.Message);
        Assert.DoesNotContain("file share", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task InquireContainerAsync_StorageContainerWithoutWorkloadType_SendsNoFilterAndKeepsFileShareMessage()
    {
        var requests = new List<HttpRequestMessage>();
        using var handler = CreateHandler(requests, HttpStatusCode.Accepted);
        using var client = new HttpClient(handler);

        var result = await InquireAsync(client, StorageContainer, workloadType: null);

        var request = Assert.Single(requests);
        Assert.DoesNotContain("$filter", Uri.UnescapeDataString(request.RequestUri!.Query));
        Assert.Equal(
            "Container inquiry accepted. The vault will asynchronously enumerate backup-able file shares. Poll 'azurebackup protectableitem list' to see discovered items.",
            result.Message);
    }

    [Fact]
    public async Task InquireContainerAsync_VmContainerWithoutWorkloadType_SendsNoFilterAndNeutralMessage()
    {
        var requests = new List<HttpRequestMessage>();
        using var handler = CreateHandler(requests, HttpStatusCode.Accepted);
        using var client = new HttpClient(handler);

        var result = await InquireAsync(client, VmContainer, workloadType: null);

        Assert.DoesNotContain("$filter", Uri.UnescapeDataString(Assert.Single(requests).RequestUri!.Query));
        Assert.Contains("backup-able items", result.Message);
        Assert.DoesNotContain("file share", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(StorageContainer, null)]
    [InlineData(VmContainer, "SQL")]
    public async Task InquireContainerAsync_NotFound_ThrowsWorkloadNeutralMessage(string container, string? workloadType)
    {
        var requests = new List<HttpRequestMessage>();
        using var handler = CreateHandler(requests, HttpStatusCode.NotFound);
        using var client = new HttpClient(handler);

        var ex = await Assert.ThrowsAsync<KeyNotFoundException>(() => InquireAsync(client, container, workloadType));

        Assert.Contains($"'{container}' was not found", ex.Message);
        Assert.Contains("Register it first with 'azurebackup container register'", ex.Message);
        Assert.DoesNotContain("storage account", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(StorageContainer, null)]
    [InlineData(VmContainer, "SQL")]
    public async Task InquireContainerAsync_Conflict_ReturnsAlreadyRunning(string container, string? workloadType)
    {
        var requests = new List<HttpRequestMessage>();
        using var handler = CreateHandler(requests, HttpStatusCode.Conflict);
        using var client = new HttpClient(handler);

        var result = await InquireAsync(client, container, workloadType);

        Assert.Equal("Accepted", result.Status);
        Assert.Contains("An inquiry is already running for this container", result.Message);
        Assert.DoesNotContain("file share", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("SAPHANA")]
    [InlineData("VM")]
    [InlineData("unknown")]
    public async Task InquireContainerAsync_UnsupportedWorkloadType_ThrowsBeforeAnyRequest(string workloadType)
    {
        var requests = new List<HttpRequestMessage>();
        using var handler = CreateHandler(requests, HttpStatusCode.Accepted);
        using var client = new HttpClient(handler);

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => InquireAsync(client, VmContainer, workloadType));

        Assert.Contains("Supported values: SQL", ex.Message);
        Assert.Empty(requests);
    }

    private static Task<InquireResult> InquireAsync(HttpClient client, string container, string? workloadType) =>
        new RsvBackupOperations(CreateAzureService(client)).InquireContainerAsync(
            "vault", "rg", Subscription, container, workloadType, null, TestContext.Current.CancellationToken);

    private static IAzureService CreateAzureService(HttpClient client)
    {
        var credential = Substitute.For<TokenCredential>();
        credential.GetTokenAsync(Arg.Any<TokenRequestContext>(), Arg.Any<CancellationToken>())
            .Returns(new AccessToken("test-token", DateTimeOffset.UtcNow.AddHours(1)));
        var service = AzureServiceTestHelpers.CreateAzureService();
        service.GetClient().Returns(client);
        service.GetTokenCredentialAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(credential);
        AzureServiceTestHelpers.ConfigureArmClientOptions(service, client, ArmEnvironment.AzurePublicCloud);
        return service;
    }

    private static HttpMessageHandler CreateHandler(List<HttpRequestMessage> requests, HttpStatusCode status)
    {
        var handler = Substitute.For<HttpMessageHandler>();
        handler.ReturnsForAll(callInfo =>
        {
            requests.Add(callInfo.Arg<HttpRequestMessage>());
            var body = status == HttpStatusCode.Accepted
                ? string.Empty
                : "{\"error\":{\"code\":\"" + status + "\",\"message\":\"" + status + "\"}}";
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, null, "application/json") });
        });
        return handler;
    }
}
