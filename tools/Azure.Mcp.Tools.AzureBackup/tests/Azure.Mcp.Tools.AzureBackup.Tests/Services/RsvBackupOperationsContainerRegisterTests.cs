// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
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

public class RsvBackupOperationsContainerRegisterTests
{
    private const string Subscription = "22222222-2222-2222-2222-222222222222";
    private const string VmId = $"/subscriptions/{Subscription}/resourceGroups/vm-rg/providers/Microsoft.Compute/virtualMachines/sqlvm";
    private const string ContainerName = "VMAppContainer;Compute;vm-rg;sqlvm";
    private const string RefreshOperationUrl =
        $"https://management.azure.com/subscriptions/{Subscription}/resourceGroups/rg/providers/Microsoft.RecoveryServices/vaults/vault/backupFabrics/Azure/operationResults/op-1?api-version=2025-02-01";

    public static TheoryData<string> ContainerRegistrationTypes => [.. RsvDatasourceRegistry.ContainerRegistrationTypeNames];

    [Fact]
    public void ContainerRegistrationTypeNames_ComeFromRegistryFlag()
    {
        var expected = RsvDatasourceRegistry.AllProfiles
            .Where(p => p.SupportsVmContainerRegistration)
            .Select(p => p.FriendlyName);

        Assert.Equal(expected, RsvDatasourceRegistry.ContainerRegistrationTypeNames);
        Assert.Equal(["SQL"], RsvDatasourceRegistry.ContainerRegistrationTypeNames);
        Assert.DoesNotContain(RsvDatasourceRegistry.IaasVm.FriendlyName, RsvDatasourceRegistry.ContainerRegistrationTypeNames);
        Assert.DoesNotContain(RsvDatasourceRegistry.AzureFileShare.FriendlyName, RsvDatasourceRegistry.ContainerRegistrationTypeNames);
    }

    [Theory]
    [MemberData(nameof(ContainerRegistrationTypes))]
    public void DeriveContainerName_UsesRegistryPrefixForVmWorkloads(string workloadType)
    {
        var profile = RsvDatasourceRegistry.ResolveForContainerRegistration(workloadType)!;

        var containerName = RsvNamingHelper.DeriveContainerName(VmId, workloadType);

        Assert.Equal($"{profile.ContainerNamePrefix};vm-rg;sqlvm", containerName);
        Assert.Equal(ContainerName, containerName);
    }

    [Theory]
    [InlineData("VM")]
    [InlineData("AzureFileShare")]
    [InlineData("SAPHANA")]
    [InlineData("SAPASE")]
    [InlineData("unknown")]
    [InlineData(null)]
    public void ResolveForContainerRegistration_RejectsTypesWithoutContainerRegistration(string? workloadType)
    {
        Assert.Null(RsvDatasourceRegistry.ResolveForContainerRegistration(workloadType));
    }

    [Fact]
    public async Task RegisterContainerAsync_VmAlreadyRegistered_ReturnsWithoutRefreshOrPut()
    {
        var requests = new List<(HttpMethod Method, string Path)>();
        using var handler = CreateHandler(requests, containerStatus: 200, putBody: null);
        using var client = new HttpClient(handler);

        var result = await RegisterVmAsync(CreateAzureService(client), "SQL");

        Assert.True(result.AlreadyRegistered);
        Assert.Equal(ContainerName, result.Container.Name);
        Assert.Equal(VmId, result.Container.SourceResourceId);
        Assert.Contains($"protectableitem inquire --container \"{ContainerName}\"", result.Message);
        Assert.Contains("protectableitem list --workload-type SQL", result.Message);
        Assert.Equal([HttpMethod.Get, HttpMethod.Get], requests.Select(r => r.Method));
    }

    [Fact]
    public async Task RegisterContainerAsync_ContainerBoundToDifferentVm_ThrowsWithoutRefreshOrPut()
    {
        var requests = new List<(HttpMethod Method, string Path)>();
        const string otherVmId = "/subscriptions/44444444-4444-4444-4444-444444444444/resourceGroups/vm-rg/providers/Microsoft.Compute/virtualMachines/sqlvm";
        using var handler = CreateHandler(requests, containerStatus: 200, putBody: null, existingSourceId: otherVmId);
        using var client = new HttpClient(handler);

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => RegisterVmAsync(CreateAzureService(client), "SQL"));

        Assert.Contains("different VM", ex.Message);
        Assert.Equal([HttpMethod.Get, HttpMethod.Get], requests.Select(r => r.Method));
    }

    [Fact]
    public async Task RegisterContainerAsync_VmNotRegistered_RefreshesThenRegistersWithRegistryWorkloadType()
    {
        var requests = new List<(HttpMethod Method, string Path)>();
        var putBody = new List<string>();
        using var handler = CreateHandler(requests, containerStatus: 404, putBody);
        using var client = new HttpClient(handler);
        var azureService = CreateAzureService(client);

        var result = await RegisterVmAsync(azureService, "mssql");

        Assert.False(result.AlreadyRegistered);
        Assert.Equal("Registered", result.Status);
        Assert.Contains("protectableitem list --workload-type SQL", result.Message);

        Assert.Equal(
            [HttpMethod.Get, HttpMethod.Get, HttpMethod.Post, HttpMethod.Get, HttpMethod.Put],
            requests.Select(r => r.Method));
        Assert.EndsWith("/backupFabrics/Azure/refreshContainers", requests[2].Path);
        Assert.EndsWith("/operationResults/op-1", requests[3].Path);
        Assert.EndsWith($"/protectionContainers/{ContainerName}", requests[4].Path);
        azureService.Received().ValidateAzureServiceEndpoint(Arg.Is<string>(u => u.Contains("/operationResults/op-1")), "arm");

        using var body = JsonDocument.Parse(Assert.Single(putBody));
        var properties = body.RootElement.GetProperty("properties");
        Assert.Equal("VMAppContainer", properties.GetProperty("containerType").GetString());
        Assert.Equal("AzureWorkload", properties.GetProperty("backupManagementType").GetString());
        Assert.Equal(RsvDatasourceRegistry.SqlDatabase.ApiWorkloadType, properties.GetProperty("workloadType").GetString());
        Assert.Equal(VmId, properties.GetProperty("sourceResourceId").GetString(), ignoreCase: true);
        Assert.Equal("sqlvm", properties.GetProperty("friendlyName").GetString());
    }

    [Fact]
    public async Task RegisterContainerAsync_DiscoveryPending_PollsUntilCompleteThenRegisters()
    {
        var requests = new List<(HttpMethod Method, string Path)>();
        var putBody = new List<string>();
        using var handler = CreateHandler(requests, containerStatus: 404, putBody,
            pollResponse: attempt => attempt < 2 ? Accepted() : new HttpResponseMessage(HttpStatusCode.NoContent));
        using var client = new HttpClient(handler);

        var result = await RegisterVmAsync(CreateAzureService(client), "SQL");

        Assert.False(result.AlreadyRegistered);
        Assert.Equal(3, requests.Count(r => r.Path.EndsWith("/operationResults/op-1", StringComparison.Ordinal)));
        Assert.Single(putBody);
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task RegisterContainerAsync_DiscoveryPollFails_ThrowsWithoutPut(HttpStatusCode pollStatus)
    {
        var requests = new List<(HttpMethod Method, string Path)>();
        var putBody = new List<string>();
        using var handler = CreateHandler(requests, containerStatus: 404, putBody,
            pollResponse: _ => Json(pollStatus, """{"error":{"code":"Failed","message":"Discovery failed."}}"""));
        using var client = new HttpClient(handler);

        var ex = await Assert.ThrowsAsync<RequestFailedException>(() => RegisterVmAsync(CreateAzureService(client), "SQL"));

        Assert.Equal((int)pollStatus, ex.Status);
        Assert.Empty(putBody);
    }

    [Fact]
    public async Task RegisterContainerAsync_DiscoveryNeverCompletes_TimesOutWithoutPut()
    {
        var requests = new List<(HttpMethod Method, string Path)>();
        var putBody = new List<string>();
        using var handler = CreateHandler(requests, containerStatus: 404, putBody, pollResponse: _ => Accepted());
        using var client = new HttpClient(handler);

        var ex = await Assert.ThrowsAsync<TimeoutException>(() => RegisterVmAsync(CreateAzureService(client), "SQL"));

        Assert.Contains("container refresh --backup-management-type AzureWorkload", ex.Message);
        Assert.Equal(RsvBackupOperations.RefreshPollMaxAttempts, requests.Count(r => r.Path.EndsWith("/operationResults/op-1", StringComparison.Ordinal)));
        Assert.Empty(putBody);
    }

    [Theory]
    [InlineData("https://example.com/operationResults/op-1", typeof(System.Security.SecurityException))]
    [InlineData("https://management.azure.com.evil.example/operationResults/op-1", typeof(System.Security.SecurityException))]
    [InlineData("https://management.usgovcloudapi.net/operationResults/op-1", typeof(System.Security.SecurityException))]
    [InlineData("http://management.azure.com/operationResults/op-1", typeof(InvalidDataException))]
    public async Task RegisterContainerAsync_UntrustedDiscoveryLocation_RejectedWithoutPollOrPut(string location, Type expectedException)
    {
        var requests = new List<(HttpMethod Method, string Path)>();
        var putBody = new List<string>();
        using var handler = CreateHandler(requests, containerStatus: 404, putBody, location: location);
        using var client = new HttpClient(handler);

        var ex = await Assert.ThrowsAnyAsync<Exception>(() => RegisterVmAsync(CreateAzureService(client), "SQL"));

        Assert.IsType(expectedException, ex);
        Assert.DoesNotContain(requests, r => r.Path.EndsWith("/operationResults/op-1", StringComparison.Ordinal));
        Assert.Empty(putBody);
    }

    [Theory]
    [InlineData("VM", VmId)]
    [InlineData("SQL", $"/subscriptions/{Subscription}/resourceGroups/rg/providers/Microsoft.Storage/storageAccounts/sa")]
    [InlineData("SQL", "/subscriptions/33333333-3333-3333-3333-333333333333/resourceGroups/vm-rg/providers/Microsoft.Compute/virtualMachines/sqlvm")]
    public async Task RegisterContainerAsync_InvalidVmRequest_ThrowsBeforeAnyRequest(string workloadType, string vmId)
    {
        var requests = new List<(HttpMethod Method, string Path)>();
        using var handler = CreateHandler(requests, containerStatus: 404, putBody: null);
        using var client = new HttpClient(handler);

        await Assert.ThrowsAsync<ArgumentException>(() => new RsvBackupOperations(CreateAzureService(client)).RegisterContainerAsync(
            "vault", "rg", Subscription, null, vmId, workloadType, true, null, TestContext.Current.CancellationToken));

        Assert.Empty(requests);
    }

    private static Task<ContainerRegisterResult> RegisterVmAsync(IAzureService service, string workloadType) =>
        new RsvBackupOperations(service).RegisterContainerAsync(
            "vault", "rg", Subscription, null, VmId, workloadType, true, null, TestContext.Current.CancellationToken);

    private static IAzureService CreateAzureService(HttpClient client)
    {
        var credential = Substitute.For<TokenCredential>();
        credential.GetTokenAsync(Arg.Any<TokenRequestContext>(), Arg.Any<CancellationToken>())
            .Returns(new AccessToken("test-token", DateTimeOffset.UtcNow.AddHours(1)));
        // Real endpoint validation, so untrusted Location URLs are actually rejected.
        var service = AzureServiceTestHelpers.CreateAzureService();
        service.GetClient().Returns(client);
        service.GetTokenCredentialAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(credential);
        AzureServiceTestHelpers.ConfigureArmClientOptions(service, client, ArmEnvironment.AzurePublicCloud);
        return service;
    }

    // Retry-After: 0 keeps polling tests from waiting on the default delay.
    private static HttpResponseMessage Accepted()
    {
        var accepted = new HttpResponseMessage(HttpStatusCode.Accepted) { Content = new StringContent(string.Empty) };
        accepted.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.Zero);
        return accepted;
    }

    private static HttpMessageHandler CreateHandler(
        List<(HttpMethod Method, string Path)> requests,
        int containerStatus,
        List<string>? putBody,
        string existingSourceId = VmId,
        string location = RefreshOperationUrl,
        Func<int, HttpResponseMessage>? pollResponse = null)
    {
        const string vaultBody = $$"""
            {
              "id": "/subscriptions/{{Subscription}}/resourceGroups/rg/providers/Microsoft.RecoveryServices/vaults/vault",
              "name": "vault",
              "type": "Microsoft.RecoveryServices/vaults",
              "location": "westus2",
              "sku": { "name": "Standard" },
              "properties": { "provisioningState": "Succeeded" }
            }
            """;
        var containerBody = $$"""
            {
              "id": "/subscriptions/{{Subscription}}/resourceGroups/rg/providers/Microsoft.RecoveryServices/vaults/vault/backupFabrics/Azure/protectionContainers/{{ContainerName}}",
              "name": "{{ContainerName}}",
              "type": "Microsoft.RecoveryServices/vaults/backupFabrics/protectionContainers",
              "properties": {
                "containerType": "VMAppContainer",
                "friendlyName": "sqlvm",
                "backupManagementType": "AzureWorkload",
                "registrationStatus": "Registered",
                "healthStatus": "Healthy",
                "sourceResourceId": "{{existingSourceId}}",
                "workloadType": "SQLDataBase"
              }
            }
            """;

        var pollCount = 0;
        var handler = Substitute.For<HttpMessageHandler>();
        handler.ReturnsForAll(async callInfo =>
        {
            var request = callInfo.Arg<HttpRequestMessage>();
            var path = Uri.UnescapeDataString(request.RequestUri!.AbsolutePath);
            requests.Add((request.Method, path));

            if (request.Method == HttpMethod.Put)
            {
                putBody?.Add(await request.Content!.ReadAsStringAsync());
                return Json(HttpStatusCode.OK, containerBody);
            }

            if (request.Method == HttpMethod.Post && path.EndsWith("/refreshContainers", StringComparison.Ordinal))
            {
                var accepted = Accepted();
                accepted.Headers.Location = new Uri(location);
                return accepted;
            }

            if (path.EndsWith("/operationResults/op-1", StringComparison.Ordinal))
            {
                return pollResponse?.Invoke(pollCount++) ?? new HttpResponseMessage(HttpStatusCode.NoContent) { Content = new StringContent(string.Empty) };
            }

            if (path.EndsWith($"/protectionContainers/{ContainerName}", StringComparison.Ordinal))
            {
                return containerStatus == 200
                    ? Json(HttpStatusCode.OK, containerBody)
                    : Json(HttpStatusCode.NotFound, """{"error":{"code":"NotFound","message":"Container not found."}}""");
            }

            if (path.EndsWith("/vaults/vault", StringComparison.Ordinal))
            {
                return Json(HttpStatusCode.OK, vaultBody);
            }

            return Json(HttpStatusCode.BadRequest, """{"error":{"code":"Unexpected","message":"Unexpected request."}}""");
        });
        return handler;
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, null, "application/json") };
}
