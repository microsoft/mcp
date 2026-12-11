// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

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
    private const string TestTenant = "tenant-123";
    private const string TestResourceGroup = "rg1";
    private const string TestHealthModel = "shop";
    private const string TestManifest = """{"entities":[{"name":"api","properties":{"displayName":"API"}}]}""";

    private static readonly HealthModelBuildSuccess s_created = new(HealthModelResourceType.Entities, "api", HealthModelBuildAction.Created);
    private static readonly HealthModelBuildSuccess s_unchanged = new(HealthModelResourceType.Entities, "web", HealthModelBuildAction.Unchanged);
    private static readonly HealthModelBuildError s_refused = new(HealthModelResourceType.Relationships, "shop-api", "The build does not try this resource, because the write of entities fails.");

    private Task<CommandResponse> BuildAsync(string manifest = TestManifest, params string[] more) =>
        ExecuteCommandAsync(["--subscription", TestSubscription, "--tenant", TestTenant, "--resource-group", TestResourceGroup, "--health-model", TestHealthModel, "--manifest", manifest, .. more]);

    private void Returns(HealthModelBuildResult result) =>
        Service.BuildHealthModel(TestSubscription, TestResourceGroup, TestHealthModel, Arg.Any<string>(), Arg.Any<string?>(), TestTenant, Arg.Any<CancellationToken>()).Returns(result);

    [Theory]
    [InlineData(null)]
    [InlineData("swedencentral")]
    public async Task ExecuteAsync_PassesTheManifestOn_AndReturnsWhatWasDone(string? location)
    {
        Returns(new([s_created, s_unchanged], []));

        var response = await BuildAsync(TestManifest, location is null ? [] : ["--location", location]);

        Assert.Equal(HttpStatusCode.OK, response.Status);
        var result = ValidateAndDeserializeResponse(response, MonitorJsonContext.Default.HealthModelBuildResult);
        Assert.Equal([s_created, s_unchanged], result.Succeeded);
        Assert.Empty(result.Errors);
        await Service.Received(1).BuildHealthModel(TestSubscription, TestResourceGroup, TestHealthModel, TestManifest, location, TestTenant, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true, true, HttpStatusCode.MultiStatus, "The command changes some resources, but not all")]
    [InlineData(false, true, HttpStatusCode.BadRequest, "The command changes no resource")]
    [InlineData(false, false, HttpStatusCode.BadRequest, "The command changes no resource")]
    public async Task ExecuteAsync_ReportsWhatWentWrong_InItsStatus(bool wrote, bool unchanged, HttpStatusCode status, string message)
    {
        Returns(new([.. wrote ? [s_created] : Array.Empty<HealthModelBuildSuccess>(), .. unchanged ? [s_unchanged] : Array.Empty<HealthModelBuildSuccess>()], [s_refused]));

        var response = await BuildAsync();

        Assert.Equal(status, response.Status);
        Assert.StartsWith(message, response.Message);
        Assert.Equal([s_refused], ValidateAndDeserializeResponse(response, MonitorJsonContext.Default.HealthModelBuildResult, status).Errors);
    }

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
        await Service.DidNotReceive().BuildHealthModel(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("""{"entities":[],"entities":[{"name":"x"}]}""")]
    [InlineData("""{"delete":{"authenticationSettings,signalDefinitions":["web"]}}""")]
    [InlineData("""{"delete":{"model":true}}""")]
    [InlineData("""{"patches":[{"kind":"entities","names":["api"],"set":{"/properties/impact":"Limited"}}]}""")]
    public async Task ExecuteAsync_RefusesAMistakenManifest_ByItsOwnMessage(string manifest)
    {
        var response = await BuildAsync(manifest);

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.StartsWith("The --manifest value is invalid.", response.Message);
        await Service.DidNotReceive().BuildHealthModel(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_RefusesAManifestOfTooManyResources_WithoutCallingTheService()
    {
        var manifest = $"{{\"entities\":[{string.Join(',', Enumerable.Range(0, 58_000).Select(index => $"{{\"name\":\"{index:x}\"}}"))}]}}";
        Assert.True(manifest.Length < HealthModelBuildManifest.MaxLength);

        var response = await BuildAsync(manifest);

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        await Service.DidNotReceive().BuildHealthModel(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(403, "AuthorizationFailed", HttpStatusCode.Forbidden, "The command cannot build the health model because the caller lacks authorization. If the subscription belongs to another tenant, specify --tenant. ARM reports: Forbidden")]
    public async Task ExecuteAsync_MapsServiceFailures(int status, string code, HttpStatusCode expected, string message)
    {
        Service.BuildHealthModel(TestSubscription, TestResourceGroup, TestHealthModel, Arg.Any<string>(), Arg.Any<string?>(), TestTenant, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<HealthModelBuildResult>(new RequestFailedException(status, "Forbidden\nStatus: 403\nHeaders:", code, null)));

        var response = await BuildAsync();

        Assert.Equal(expected, response.Status);
        Assert.StartsWith(message, response.Message);
    }
}
