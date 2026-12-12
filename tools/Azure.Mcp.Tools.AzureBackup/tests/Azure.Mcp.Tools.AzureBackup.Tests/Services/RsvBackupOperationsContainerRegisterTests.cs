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
            .Where(p => p.RequiresContainerRegistration)
            .Select(p => p.FriendlyName);

        Assert.Equal(expected, RsvDatasourceRegistry.ContainerRegistrationTypeNames);
        Assert.Contains("SQL", RsvDatasourceRegistry.ContainerRegistrationTypeNames);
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
        Assert.Contains("protectableitem inquire", result.Message);
        Assert.Contains("protectableitem list --workload-type SQL", result.Message);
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

    [Theory]
    [InlineData("VM", VmId)]
    [InlineData("SQL", $"/subscriptions/{Subscription}/resourceGroups/rg/providers/Microsoft.Storage/storageAccounts/sa")]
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
        var service = Substitute.For<IAzureService>();
        service.GetClient().Returns(client);
        service.GetTokenCredentialAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(credential);
        service.CloudConfiguration.ArmEnvironment.Returns(ArmEnvironment.AzurePublicCloud);
        AzureServiceTestHelpers.ConfigureArmClientOptions(service, client, ArmEnvironment.AzurePublicCloud);
        return service;
    }

    private static HttpMessageHandler CreateHandler(List<(HttpMethod Method, string Path)> requests, int containerStatus, List<string>? putBody)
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
        const string containerBody = $$"""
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
                "sourceResourceId": "{{VmId}}",
                "workloadType": "SQLDataBase"
              }
            }
            """;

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
                var accepted = new HttpResponseMessage(HttpStatusCode.Accepted) { Content = new StringContent(string.Empty) };
                accepted.Headers.Location = new Uri(RefreshOperationUrl);
                return accepted;
            }

            if (path.EndsWith("/operationResults/op-1", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.NoContent) { Content = new StringContent(string.Empty) };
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
