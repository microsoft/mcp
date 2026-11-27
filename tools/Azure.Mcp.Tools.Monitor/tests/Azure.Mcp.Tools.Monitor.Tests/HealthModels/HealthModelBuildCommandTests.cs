// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics;
using System.Net;
using System.Text.Json.Nodes;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tools.Monitor.Commands;
using Azure.Mcp.Tools.Monitor.Commands.HealthModels;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.Mcp.Tools.Monitor.Services;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Monitor.Tests.HealthModels;

public class HealthModelBuildCommandTests : SubscriptionCommandUnitTestsBase<HealthModelBuildCommand, IMonitorHealthModelBuildService>
{
    private const string TestSubscription = "sub123";
    private const string TestResourceGroup = "rg1";
    private const string TestHealthModel = "shop";
    private const string TestManifest = """{"entities":[{"name":"api","properties":{"displayName":"API"}}]}""";

    private static HealthModelBuildResult Result(HealthModelBuildMode mode, HealthModelBuildOutcome outcome) =>
        new("/subscriptions/sub123/resourceGroups/rg1/providers/Microsoft.CloudHealth/healthmodels/shop", mode, outcome, "0123456789abcdef", new() { ["Update"] = new() { ["entities"] = 1 } },
            [new("entities", HealthModelBuildAction.Update, ["api"], [new("properties.displayName", null, null)], HealthModelBuildRisk.High)]);

    [Fact]
    public async Task ExecuteAsync_PreviewsByDefault_AndPassesTheRequest()
    {
        HealthModelBuildRequest? request = null;
        Service.BuildHealthModel(TestSubscription, TestResourceGroup, TestHealthModel, Arg.Do<HealthModelBuildRequest>(value => request = value), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Result(HealthModelBuildMode.Preview, HealthModelBuildOutcome.Previewed));

        var response = await ExecuteCommandAsync("--subscription", TestSubscription, "--resource-group", TestResourceGroup, "--health-model", TestHealthModel, "--manifest", TestManifest);

        var result = ValidateAndDeserializeResponse(response, MonitorJsonContext.Default.HealthModelBuildResult);
        Assert.Equal((HealthModelBuildMode.Preview, HealthModelBuildOutcome.Previewed, "0123456789abcdef", 1), (result.Mode, result.Outcome, result.PlanId, result.Counts["Update"]["entities"]));
        var item = Assert.Single(result.Items);
        Assert.Equal(("api", HealthModelBuildRisk.High), (Assert.Single(item.Names), item.Risk));
        Assert.Equal(new HealthModelBuildRequest(TestManifest, HealthModelBuildMode.Preview), request);
    }

    [Fact]
    public async Task ExecuteAsync_AppliesOnlyWhenAsked_WithThePlanItNames()
    {
        HealthModelBuildRequest? request = null;
        Service.BuildHealthModel(TestSubscription, TestResourceGroup, TestHealthModel, Arg.Do<HealthModelBuildRequest>(value => request = value), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Result(HealthModelBuildMode.Apply, HealthModelBuildOutcome.Applied));

        var response = await ExecuteCommandAsync(
            "--subscription", TestSubscription, "--resource-group", TestResourceGroup, "--health-model", TestHealthModel, "--manifest", TestManifest,
            "--mode", "Apply", "--expected-plan", "0123456789abcdef", "--output", "Full");

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.Equal(new HealthModelBuildRequest(TestManifest, HealthModelBuildMode.Apply, "0123456789abcdef", HealthModelBuildOutput.Full), request);
    }

    // An apply that wrote nothing, or not everything, says so in its status, and still carries the plan and its ID.
    [Theory]
    [InlineData(HealthModelBuildOutcome.Blocked, HttpStatusCode.Forbidden, "Nothing was written: the server's policy")]
    [InlineData(HealthModelBuildOutcome.PlanRequired, HttpStatusCode.Conflict, "Nothing was written: the plan holds changes that need a review.")]
    [InlineData(HealthModelBuildOutcome.PlanChanged, HttpStatusCode.Conflict, "Nothing was written: the health model or the manifest changed")]
    [InlineData(HealthModelBuildOutcome.PartiallyApplied, HttpStatusCode.MultiStatus, "Some changes were not made")]
    [InlineData(HealthModelBuildOutcome.Failed, HttpStatusCode.BadRequest, "Nothing was written: the API refused")]
    public async Task ExecuteAsync_ReportsAnApplyThatDidNotFinish_InItsStatus(HealthModelBuildOutcome outcome, HttpStatusCode status, string message)
    {
        Service.BuildHealthModel(TestSubscription, TestResourceGroup, TestHealthModel, Arg.Any<HealthModelBuildRequest>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Result(HealthModelBuildMode.Apply, outcome));

        var response = await ExecuteCommandAsync("--subscription", TestSubscription, "--resource-group", TestResourceGroup, "--health-model", TestHealthModel, "--manifest", TestManifest, "--mode", "Apply");

        Assert.Equal(status, response.Status);
        Assert.StartsWith(message, response.Message);
        Assert.Equal(outcome, ValidateAndDeserializeResponse(response, MonitorJsonContext.Default.HealthModelBuildResult, status).Outcome);
    }

    [Theory]
    [InlineData("--manifest {")]
    [InlineData("""--manifest {"nope":1}""")]
    [InlineData("--manifest {} --mode Sideways")]
    [InlineData("--manifest {} --output Everything")]
    public async Task ExecuteAsync_RejectsInvalidOptions(string options)
    {
        var response = await ExecuteCommandAsync($"--subscription {TestSubscription} --resource-group {TestResourceGroup} --health-model {TestHealthModel} {options}");

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        await Service.DidNotReceive().BuildHealthModel(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<HealthModelBuildRequest>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    public static TheoryData<string> MistakenManifests => new()
    {
        """{"entities":[],"entities":[{"name":"x"}]}""",
        """{"delete":{"authenticationSettings,signalDefinitions":["web"]}}""",
        new JsonObject { ["patches"] = new JsonArray(new JsonObject { ["kind"] = "entities", ["names"] = new JsonArray("api"), ["set"] = new JsonObject { ["/properties" + string.Concat(Enumerable.Repeat("/a", 10_000))] = 1 } }) }.ToJsonString(),
    };

    // A mistake in the manifest is answered by the build's own message, which names it, and the service is never called.
    [Theory]
    [MemberData(nameof(MistakenManifests))]
    public async Task ExecuteAsync_RefusesAMistakenManifest_ByItsOwnMessage(string manifest)
    {
        var response = await ExecuteCommandAsync("--subscription", TestSubscription, "--resource-group", TestResourceGroup, "--health-model", TestHealthModel, "--manifest", manifest);

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.StartsWith("Invalid --manifest:", response.Message);
        await Service.DidNotReceive().BuildHealthModel(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<HealthModelBuildRequest>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    // A manifest under the size limit that names far more objects than allowed is refused at once, not after the time it takes to read it.
    [Fact]
    public async Task ExecuteAsync_RefusesAManifestOfTooManyObjects_Quickly()
    {
        var manifest = $"{{\"entities\":[{string.Join(',', Enumerable.Range(0, 58_000).Select(index => $"{{\"name\":\"{index:x}\"}}"))}]}}";
        Assert.True(manifest.Length < HealthModelBuildManifest.MaxLength);

        var watch = Stopwatch.StartNew();
        var response = await ExecuteCommandAsync("--subscription", TestSubscription, "--resource-group", TestResourceGroup, "--health-model", TestHealthModel, "--manifest", manifest);
        watch.Stop();

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(3), $"the refusal took {watch.Elapsed.TotalSeconds:F1} s");
    }

    [Theory]
    [InlineData(404, "ParentResourceNotFound", HttpStatusCode.NotFound, "Health model or resource group not found.")]
    [InlineData(403, "AuthorizationFailed", HttpStatusCode.Forbidden, "Authorization failed building the health model. Details: Forbidden")]
    public async Task ExecuteAsync_MapsServiceFailures(int status, string code, HttpStatusCode expected, string message)
    {
        Service.BuildHealthModel(TestSubscription, TestResourceGroup, TestHealthModel, Arg.Any<HealthModelBuildRequest>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<HealthModelBuildResult>(new RequestFailedException(status, "Forbidden\nStatus: 403\nHeaders:", code, null)));

        var response = await ExecuteCommandAsync("--subscription", TestSubscription, "--resource-group", TestResourceGroup, "--health-model", TestHealthModel, "--manifest", TestManifest);

        Assert.Equal(expected, response.Status);
        Assert.StartsWith(message, response.Message);
    }
}
