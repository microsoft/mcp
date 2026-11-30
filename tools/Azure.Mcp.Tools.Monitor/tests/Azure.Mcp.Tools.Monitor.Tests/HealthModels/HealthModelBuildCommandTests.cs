// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics;
using System.Net;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tools.Monitor.Commands;
using Azure.Mcp.Tools.Monitor.Commands.HealthModels;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.Mcp.Tools.Monitor.Services;
using Microsoft.Mcp.Core.Models.Command;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Monitor.Tests.HealthModels;

public class HealthModelBuildCommandTests : SubscriptionCommandUnitTestsBase<HealthModelBuildCommand, IMonitorHealthModelBuildService>
{
    private const string TestSubscription = "sub123";
    private const string TestResourceGroup = "rg1";
    private const string TestHealthModel = "shop";
    private const string TestManifest = """{"entities":[{"name":"api","properties":{"displayName":"API"}}]}""";

    private static readonly HealthModelBuildSuccess s_created = new("entities", "api", HealthModelBuildAction.Created);
    private static readonly HealthModelBuildSuccess s_unchanged = new("entities", "web", HealthModelBuildAction.Unchanged);
    private static readonly HealthModelBuildError s_refused = new("relationships", "shop-api", "Skipped: it waits for the write of entities, which failed.");

    private Task<CommandResponse> BuildAsync(string manifest = TestManifest) =>
        ExecuteCommandAsync("--subscription", TestSubscription, "--resource-group", TestResourceGroup, "--health-model", TestHealthModel, "--manifest", manifest);

    private void Returns(HealthModelBuildResult result) =>
        Service.BuildHealthModel(TestSubscription, TestResourceGroup, TestHealthModel, Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(result);

    [Fact]
    public async Task ExecuteAsync_PassesTheManifestOn_AndReturnsWhatWasDone()
    {
        Returns(new([s_created, s_unchanged], []));

        var response = await BuildAsync();

        Assert.Equal(HttpStatusCode.OK, response.Status);
        var result = ValidateAndDeserializeResponse(response, MonitorJsonContext.Default.HealthModelBuildResult);
        Assert.Equal([s_created, s_unchanged], result.Succeeded);
        Assert.Empty(result.Errors);
        await Service.Received(1).BuildHealthModel(TestSubscription, TestResourceGroup, TestHealthModel, TestManifest, Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    // 200 when everything was done, 207 when some of it was, 400 when nothing was written. Either way the result carries both lists.
    [Theory]
    [InlineData(true, true, HttpStatusCode.MultiStatus, "Some resources were not written")]
    [InlineData(false, true, HttpStatusCode.BadRequest, "Nothing was written")]
    [InlineData(false, false, HttpStatusCode.BadRequest, "Nothing was written")]
    public async Task ExecuteAsync_ReportsWhatWentWrong_InItsStatus(bool wrote, bool unchanged, HttpStatusCode status, string message)
    {
        Returns(new([.. wrote ? [s_created] : Array.Empty<HealthModelBuildSuccess>(), .. unchanged ? [s_unchanged] : Array.Empty<HealthModelBuildSuccess>()], [s_refused]));

        var response = await BuildAsync();

        Assert.Equal(status, response.Status);
        Assert.StartsWith(message, response.Message);
        Assert.Equal([s_refused], ValidateAndDeserializeResponse(response, MonitorJsonContext.Default.HealthModelBuildResult, status).Errors);
    }

    // The options of the build are the model, the manifest and where it lives. Nothing else is taken.
    [Theory]
    [InlineData("--manifest {")]
    [InlineData("""--manifest {"nope":1}""")]
    [InlineData("--manifest {} --mode Apply")]
    [InlineData("--manifest {} --output Full")]
    [InlineData("--manifest {} --expected-plan abc")]
    public async Task ExecuteAsync_RejectsInvalidOptions(string options)
    {
        var response = await ExecuteCommandAsync($"--subscription {TestSubscription} --resource-group {TestResourceGroup} --health-model {TestHealthModel} {options}");

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        await Service.DidNotReceive().BuildHealthModel(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("""{"entities":[],"entities":[{"name":"x"}]}""")]
    [InlineData("""{"delete":{"authenticationSettings,signalDefinitions":["web"]}}""")]
    [InlineData("""{"delete":{"healthModel":true}}""")]
    [InlineData("""{"patches":[{"kind":"entities","names":["api"],"set":{"/properties/impact":"Limited"}}]}""")]
    public async Task ExecuteAsync_RefusesAMistakenManifest_ByItsOwnMessage(string manifest)
    {
        var response = await BuildAsync(manifest);

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.StartsWith("Invalid --manifest:", response.Message);
        await Service.DidNotReceive().BuildHealthModel(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    // A manifest under the size limit that names far more resources than allowed is refused at once, not after the time it takes to read it.
    [Fact]
    public async Task ExecuteAsync_RefusesAManifestOfTooManyResources_Quickly()
    {
        var manifest = $"{{\"entities\":[{string.Join(',', Enumerable.Range(0, 58_000).Select(index => $"{{\"name\":\"{index:x}\"}}"))}]}}";
        Assert.True(manifest.Length < HealthModelBuildManifest.MaxLength);

        var watch = Stopwatch.StartNew();
        var response = await BuildAsync(manifest);
        watch.Stop();

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(3), $"the refusal took {watch.Elapsed.TotalSeconds:F1} s");
    }

    [Theory]
    [InlineData(404, "ParentResourceNotFound", HttpStatusCode.NotFound, "Health model or resource group not found.")]
    [InlineData(403, "AuthorizationFailed", HttpStatusCode.Forbidden, "Authorization failed building the health model. If the subscription is in another tenant, pass --tenant. Details: Forbidden")]
    public async Task ExecuteAsync_MapsServiceFailures(int status, string code, HttpStatusCode expected, string message)
    {
        Service.BuildHealthModel(TestSubscription, TestResourceGroup, TestHealthModel, Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<HealthModelBuildResult>(new RequestFailedException(status, "Forbidden\nStatus: 403\nHeaders:", code, null)));

        var response = await BuildAsync();

        Assert.Equal(expected, response.Status);
        Assert.StartsWith(message, response.Message);
    }
}
