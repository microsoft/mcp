// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using Azure.Core;
using Azure.Core.Pipeline;
using Azure.Developer.LoadTesting;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tools.LoadTesting.Models.LoadTest;
using Azure.Mcp.Tools.LoadTesting.Models.LoadTestResource;
using Azure.Mcp.Tools.LoadTesting.Models.LoadTestRun;
using Azure.ResourceManager;
using Azure.ResourceManager.LoadTesting;
using Azure.ResourceManager.Resources;
using Microsoft.Mcp.Core.Helpers;

namespace Azure.Mcp.Tools.LoadTesting.Services;

public class LoadTestingService(IAzureService azureService)
    : BaseAzureService(azureService), ILoadTestingService
{
    public async Task<List<TestResource>> GetLoadTestResourcesAsync(
        string subscription,
        string? resourceGroup = null,
        string? testResourceName = null,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters((nameof(subscription), subscription));
        var subscriptionId = (await AzureService.GetSubscription(subscription, tenant, cancellationToken: cancellationToken)).Data.SubscriptionId;

        var client = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        if (!string.IsNullOrEmpty(testResourceName))
        {
            var resourceId = LoadTestingResource.CreateResourceIdentifier(subscriptionId, resourceGroup, testResourceName);
            var response = await client.GetLoadTestingResource(resourceId).GetAsync(cancellationToken)
                ?? throw new KeyNotFoundException($"Failed to retrieve Azure Load Testing resources.");
            return
            [
                new()
                {
                    Id = response.Value.Data.Id!,
                    Name = response.Value.Data.Name,
                    Location = response.Value.Data.Location,
                    DataPlaneUri = response.Value.Data.DataPlaneUri,
                    ProvisioningState = response.Value.Data.ProvisioningState?.ToString(),
                }
            ];
        }
        else
        {
            var rgResource = ResourceGroupResource.CreateResourceIdentifier(subscriptionId, resourceGroup);
            var response = client.GetResourceGroupResource(rgResource).GetLoadTestingResources().ToList();

            if (response == null || response.Count == 0)
            {
                throw new KeyNotFoundException($"Failed to retrieve Azure Load Testing resources: {response}");
            }
            var loadTestResources = new List<TestResource>();
            foreach (var resource in response)
            {
                loadTestResources.Add(new()
                {
                    Id = resource.Data.Id!,
                    Name = resource.Data.Name,
                    Location = resource.Data.Location,
                    DataPlaneUri = resource.Data.DataPlaneUri,
                    ProvisioningState = resource.Data.ProvisioningState?.ToString(),
                });
            }
            return loadTestResources;
        }
    }

    public async Task<TestResource> CreateOrUpdateLoadTestingResourceAsync(
        string subscription,
        string resourceGroup,
        string? testResourceName = null,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters((nameof(subscription), subscription), (nameof(resourceGroup), resourceGroup));
        var subscriptionId = (await AzureService.GetSubscription(subscription, tenant, cancellationToken: cancellationToken)).Data.SubscriptionId;

        var client = await CreateArmClientAsync(tenant, cancellationToken: cancellationToken);
        var rgResource = client.GetResourceGroupResource(ResourceGroupResource.CreateResourceIdentifier(subscriptionId, resourceGroup));
        if (testResourceName == null)
        {
            testResourceName = $"TestRun_{DateTime.UtcNow:dd-MM-yyyy_HH:mm:ss tt}";
        }
        var location = (await rgResource.GetAsync(cancellationToken)).Value.Data.Location;
        var response = await rgResource.GetLoadTestingResources().CreateOrUpdateAsync(
            WaitUntil.Started,
            testResourceName,
            new(location),
            cancellationToken);
        await WaitForLroCompletionAsync(response, cancellationToken);
        if (response == null || response.Value == null)
        {
            throw new InvalidOperationException($"Failed to create or update Azure Load Testing resource: {response}");
        }

        return new()
        {
            Id = response.Value.Data.Id!,
            Name = response.Value.Data.Name,
            Location = response.Value.Data.Location,
            DataPlaneUri = response.Value.Data.DataPlaneUri,
            ProvisioningState = response.Value.Data.ProvisioningState?.ToString(),
        };
    }

    public async Task<TestRun> GetLoadTestRunAsync(
        string subscription,
        string testResourceName,
        string testRunId,
        string? resourceGroup = null,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters((nameof(subscription), subscription), (nameof(testResourceName), testResourceName), (nameof(testRunId), testRunId));
        var subscriptionId = (await AzureService.GetSubscription(subscription, tenant, cancellationToken: cancellationToken)).Data.SubscriptionId;

        var loadTestResource = await GetLoadTestResourcesAsync(subscriptionId, resourceGroup, testResourceName, tenant, cancellationToken)
            ?? throw new KeyNotFoundException($"Load Test '{testResourceName}' not found in subscription '{subscriptionId}' and resource group '{resourceGroup}'.");
        var dataPlaneUri = loadTestResource[0]?.DataPlaneUri;
        if (string.IsNullOrEmpty(dataPlaneUri))
        {
            throw new InvalidOperationException($"Data Plane URI for Load Test '{testResourceName}' is not available.");
        }

        var loadTestClient = await CreateLoadTestRunClient(dataPlaneUri, cancellationToken, tenant);

        var loadTestRunResponse = EnsureSuccessfulResponse(
            await loadTestClient.GetTestRunAsync(testRunId, new() { CancellationToken = cancellationToken }),
            "Failed to retrieve Azure Load Test Run.");

        var loadTestRun = loadTestRunResponse.Content;
        return JsonSerializer.Deserialize(loadTestRun, LoadTestingServiceJsonContext.Default.TestRun) ?? new();
    }

    public async Task<List<TestRun>> GetLoadTestRunsFromTestIdAsync(
        string subscription,
        string testResourceName,
        string testId,
        string? resourceGroup = null,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters((nameof(subscription), subscription), (nameof(testResourceName), testResourceName), (nameof(testId), testId));
        var subscriptionId = (await AzureService.GetSubscription(subscription, tenant, cancellationToken: cancellationToken)).Data.SubscriptionId;
        var loadTestResource = await GetLoadTestResourcesAsync(subscriptionId, resourceGroup, testResourceName, tenant, cancellationToken)
            ?? throw new KeyNotFoundException($"Load Test '{testResourceName}' not found in subscription '{subscriptionId}' and resource group '{resourceGroup}'.");
        var dataPlaneUri = loadTestResource[0]?.DataPlaneUri;
        if (string.IsNullOrEmpty(dataPlaneUri))
        {
            throw new InvalidOperationException($"Data Plane URI for Load Test '{testResourceName}' is not available.");
        }

        var loadTestClient = await CreateLoadTestRunClient(dataPlaneUri, cancellationToken, tenant);

        var loadTestRunResponse = loadTestClient.GetTestRunsAsync(testId: testId)
            ?? throw new KeyNotFoundException($"Failed to retrieve Azure Load Test Run.");

        var testRuns = new List<TestRun>();
        await foreach (var binaryData in loadTestRunResponse.WithCancellation(cancellationToken))
        {
            var testRun = JsonSerializer.Deserialize(binaryData.ToString(), LoadTestingServiceJsonContext.Default.TestRun);
            if (testRun != null)
            {
                testRuns.Add(testRun);
            }
        }

        if (testRuns.Count == 0)
        {
            throw new KeyNotFoundException($"No test runs found for test ID '{testId}' in Load Test '{testResourceName}'.");
        }
        return testRuns;
    }

    public async Task<TestRun> CreateOrUpdateLoadTestRunAsync(
        string subscription,
        string testResourceName,
        string testId,
        string testRunId,
        string? oldTestRunId = null,
        string? resourceGroup = null,
        string? tenant = null,
        string? displayName = null,
        string? description = null,
        bool? debugMode = false,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters((nameof(subscription), subscription), (nameof(testResourceName), testResourceName), (nameof(testRunId), testRunId));
        var subscriptionId = (await AzureService.GetSubscription(subscription, tenant, cancellationToken: cancellationToken)).Data.SubscriptionId;

        var loadTestResource = await GetLoadTestResourcesAsync(subscriptionId, resourceGroup, testResourceName, tenant, cancellationToken)
            ?? throw new KeyNotFoundException($"Load Test '{testResourceName}' not found in subscription '{subscriptionId}' and resource group '{resourceGroup}'.");
        var dataPlaneUri = loadTestResource[0]?.DataPlaneUri;
        if (string.IsNullOrEmpty(dataPlaneUri))
        {
            throw new InvalidOperationException($"Data Plane URI for Load Test '{testResourceName}' is not available.");
        }

        var loadTestClient = await CreateLoadTestRunClient(dataPlaneUri, cancellationToken, tenant);

        TestRunRequest requestBody = new()
        {
            TestId = testId,
            DisplayName = displayName ?? $"TestRun_{DateTime.UtcNow:dd-MM-yyyy_HH:mm:ss tt}",
            Description = description,
            DebugLogsEnabled = debugMode ?? false,
            RequestDataLevel = debugMode == true ? RequestDataLevel.ERRORS : RequestDataLevel.NONE,
        };

        using var requestContent = RequestContent.Create(JsonSerializer.Serialize(requestBody, LoadTestingServiceJsonContext.Default.TestRunRequest));

        var loadTestRunResponse = await loadTestClient.BeginTestRunAsync(
            0,
            testRunId,
            requestContent,
            oldTestRunId: oldTestRunId,
            context: new() { CancellationToken = cancellationToken })
            ?? throw new KeyNotFoundException($"Failed to retrieve Azure Load Test Run.");

        await WaitForLroCompletionAsync(loadTestRunResponse, cancellationToken);
        var loadTestRun = loadTestRunResponse.Value.ToString();
        return JsonSerializer.Deserialize(loadTestRun, LoadTestingServiceJsonContext.Default.TestRun) ?? new();
    }

    public async Task<Test> GetTestAsync(
        string subscription,
        string testResourceName,
        string testId,
        string? resourceGroup = null,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters((nameof(subscription), subscription), (nameof(testResourceName), testResourceName), (nameof(testId), testId));
        var subscriptionId = (await AzureService.GetSubscription(subscription, tenant, cancellationToken: cancellationToken)).Data.SubscriptionId;
        var loadTestResource = await GetLoadTestResourcesAsync(subscriptionId, resourceGroup, testResourceName, tenant, cancellationToken)
            ?? throw new KeyNotFoundException($"Load Test '{testResourceName}' not found in subscription '{subscriptionId}' and resource group '{resourceGroup}'.");
        var dataPlaneUri = loadTestResource[0]?.DataPlaneUri;
        if (string.IsNullOrEmpty(dataPlaneUri))
        {
            throw new InvalidOperationException($"Data Plane URI for Load Test '{testResourceName}' is not available.");
        }

        var loadTestClient = await CreateLoadTestAdministrationClient(dataPlaneUri, cancellationToken, tenant);

        var loadTestResponse = EnsureSuccessfulResponse(
            await loadTestClient.GetTestAsync(testId, new RequestContext { CancellationToken = cancellationToken }),
            "Failed to retrieve Azure Load Test.");

        var loadTest = loadTestResponse.Content.ToString();
        return JsonSerializer.Deserialize(loadTest, LoadTestingServiceJsonContext.Default.Test) ?? new();
    }
    public async Task<Test> CreateTestAsync(
        string subscription,
        string testResourceName,
        string testId,
        string? resourceGroup = null,
        string? displayName = null,
        string? description = null,
        int? duration = 20,
        int? virtualUsers = 50,
        int? rampUpTime = 1,
        string? endpointUrl = null,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters((nameof(subscription), subscription), (nameof(testResourceName), testResourceName), (nameof(testId), testId));

        if (!string.IsNullOrEmpty(endpointUrl))
        {
            AzureService.ValidatePublicTargetUrl(
                url: endpointUrl);
        }

        var subscriptionId = (await AzureService.GetSubscription(subscription, tenant, cancellationToken: cancellationToken)).Data.SubscriptionId;

        var loadTestResource = await GetLoadTestResourcesAsync(subscriptionId, resourceGroup, testResourceName, tenant, cancellationToken)
            ?? throw new KeyNotFoundException($"Load Test '{testResourceName}' not found in subscription '{subscriptionId}' and resource group '{resourceGroup}'.");
        var dataPlaneUri = loadTestResource[0]?.DataPlaneUri;
        if (string.IsNullOrEmpty(dataPlaneUri))
        {
            throw new InvalidOperationException($"Data Plane URI for Load Test '{testResourceName}' is not available.");
        }

        var loadTestClient = await CreateLoadTestAdministrationClient(dataPlaneUri, cancellationToken, tenant);

        OptionalLoadTestConfig optionalLoadTestConfig = new()
        {
            Duration = (duration ?? 20) * 60, // Convert minutes to seconds
            EndpointUrl = endpointUrl ?? "https://example.com",
            RampUpTime = (rampUpTime ?? 1) * 60, // Convert minutes to seconds
            VirtualUsers = virtualUsers ?? 50,
        };
        TestRequestPayload testRequestPayload = new()
        {
            TestId = testId,
            DisplayName = displayName ?? "Test_" + DateTime.UtcNow.ToString("dd/MM/yyyy") + "_" + DateTime.UtcNow.ToString("HH:mm:ss"),
            Description = description,
            LoadTestConfiguration = new()
            {
                OptionalLoadTestConfig = optionalLoadTestConfig,
                QuickStartTest = true, // Set to true for quick start tests (URL BASIC Test)
            }
        };

        var loadTestResponse = EnsureSuccessfulResponse(
            await loadTestClient.CreateOrUpdateTestAsync(testId, RequestContent.Create(JsonSerializer.Serialize(testRequestPayload, LoadTestingServiceJsonContext.Default.TestRequestPayload)), new RequestContext { CancellationToken = cancellationToken }),
            "Failed to create Azure Load Test.");

        var loadTest = loadTestResponse.Content.ToString();
        return JsonSerializer.Deserialize(loadTest, LoadTestingServiceJsonContext.Default.Test) ?? new();
    }

    internal static Response EnsureSuccessfulResponse(Response? response, string failureMessage)
    {
        if (response is null)
        {
            throw new InvalidOperationException(failureMessage);
        }

        if (response.IsError)
        {
            throw new RequestFailedException(response);
        }

        return response;
    }

    private async Task<LoadTestRunClient> CreateLoadTestRunClient(
        string endpoint,
        CancellationToken cancellationToken,
        string? tenant = null)
    {
        Uri uri = CreateValidatedDataPlaneUri(AzureService, endpoint);
        var credential = await GetCredential(tenant, cancellationToken);
        return new LoadTestRunClient(uri, credential, CreateLoadTestingClientOptions());
    }

    private async Task<LoadTestAdministrationClient> CreateLoadTestAdministrationClient(
        string endpoint,
        CancellationToken cancellationToken,
        string? tenant = null)
    {
        Uri uri = CreateValidatedDataPlaneUri(AzureService, endpoint);
        var credential = await GetCredential(tenant, cancellationToken);
        return new LoadTestAdministrationClient(uri, credential, CreateLoadTestingClientOptions());
    }

    /// <summary>
    /// Validates that the given Load Test endpoint satisfies the expected Azure service endpoint pattern.
    /// </summary>
    /// <param name="azureService">The Azure service using this host's immutable endpoint policy.</param>
    /// <param name="endpoint">The endpoint of the Load Test to validate.</param>
    /// <returns>The validated URI of the Load Test endpoint.</returns>
    internal static Uri CreateValidatedDataPlaneUri(IAzureService azureService, string endpoint)
    {
        var uri = new Uri($"https://{endpoint}", UriKind.Absolute);
        azureService.ValidateAzureServiceEndpoint(
            endpoint: uri.AbsoluteUri,
            serviceType: "loadtesting");
        return uri;
    }

    private LoadTestingClientOptions CreateLoadTestingClientOptions()
    {
        var clientOptions = AddDefaultPolicies(new LoadTestingClientOptions());
        clientOptions.Transport = new HttpClientTransport(AzureService.GetClient());
        return clientOptions;
    }
}
