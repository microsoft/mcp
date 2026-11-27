// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.Mcp.Tools.Monitor.Services;
using NSubstitute;
using Xunit;
using static Azure.Mcp.Tools.Monitor.Tests.HealthModels.HealthModelBuildFixture;

namespace Azure.Mcp.Tools.Monitor.Tests.HealthModels;

public class HealthModelBuildExecutorTests
{
    private static IReadOnlyList<HealthModelBuildStep> CreatePlan() => Plan(Manifest().ToJsonString()).Steps;

    // component-1-2 is refused by the service. The three relationships that join it are skipped, each naming it. Every other
    // object is created, and none before what it depends on.
    [Fact]
    public async Task RunAsync_SkipsOnlyWhatDependsOnAFailure_AndWritesDependenciesFirst()
    {
        var plan = CreatePlan();
        var failing = EntityName("component-1-2");
        var written = new ConcurrentQueue<string>();

        var items = await HealthModelBuildExecutor.RunAsync(
            plan,
            (step, _) =>
            {
                if (step.Kind == HealthModelKind.Entities && step.Name == failing)
                {
                    throw new RequestFailedException(400, "Invalid property\nStatus: 400\nHeaders:", "InvalidProperty", null);
                }
                written.Enqueue($"{step.Kind}/{step.Name}");
                return Task.FromResult<JsonObject?>(null);
            },
            maxParallel: 8,
            TestContext.Current.CancellationToken);

        Assert.Equal(plan.Count, items.Sum(item => item.Names.Count));
        var failed = Assert.Single(items, item => item.Action == HealthModelBuildAction.Failed);
        Assert.Equal(("entities", "Create failed: HTTP 400 InvalidProperty: Invalid property"), (failed.Kind, failed.Error));
        Assert.Equal([failing], failed.Names);

        var skipped = items.Where(item => item.Action == HealthModelBuildAction.Skipped).ToList();
        Assert.Equal([RelationshipName("component-1-2"), RelationshipName("resource-2"), RelationshipName("resource-3")], skipped.SelectMany(item => item.Names).Order(StringComparer.Ordinal));
        Assert.All(skipped, item => Assert.Equal($"entities/{failing} failed, and this depends on it.", item.Error));
        Assert.Equal(plan.Count - 4, items.Count(item => item.Action == HealthModelBuildAction.Create));

        var order = written.ToList();
        Assert.All(
            plan.Where(step => order.Contains($"{step.Kind}/{step.Name}")),
            step => Assert.All(step.DependsOn!, dependency => Assert.True(order.IndexOf($"{plan[dependency].Kind}/{plan[dependency].Name}") < order.IndexOf($"{step.Kind}/{step.Name}"))));
    }

    // The service's own sentence is rarely enough ("Payload validation error"): its details name the field and the fix.
    [Fact]
    public async Task RunAsync_ReportsTheSentencesOfTheServicesErrorDetails()
    {
        var response = Substitute.For<Response>();
        response.Status.Returns(400);
        response.Content.Returns(BinaryData.FromString("""{"error":{"code":"InvalidPayload","message":"Payload validation error","details":[{"message":"'Unit' is required."},{"message":"'Impact' is not valid."}]}}"""));
        var plan = CreatePlan().Take(1).ToList();

        var items = await HealthModelBuildExecutor.RunAsync(
            plan,
            (_, _) => throw new RequestFailedException(response),
            maxParallel: 1,
            TestContext.Current.CancellationToken);

        Assert.Equal("Create failed: HTTP 400 InvalidPayload: Payload validation error: 'Unit' is required. 'Impact' is not valid.", Assert.Single(items).Error);
    }

    // The same call would fail for every other object, so after a refusal nothing more is tried. What was written before stays in the result.
    [Theory]
    [InlineData("401")]
    [InlineData("403")]
    [InlineData("credential")]
    public async Task RunAsync_StopsAfterAnAuthorizationFailure_AndKeepsWhatWasWritten(string failure)
    {
        Exception thrown = int.TryParse(failure, out var status)
            ? new RequestFailedException(status, "Forbidden", "AuthorizationFailed", null)
            : new Azure.Identity.AuthenticationFailedException("The token expired.");
        var items = await HealthModelBuildExecutor.RunAsync(
            CreatePlan(),
            (step, _) => step.Kind == HealthModelKind.AuthenticationSettings ? throw thrown : Task.FromResult<JsonObject?>(null),
            maxParallel: 1,
            TestContext.Current.CancellationToken);

        Assert.Equal(HealthModelBuildAction.Create, items.Single(item => item.Kind == "healthModel").Action);
        Assert.Equal(HealthModelBuildAction.Failed, items.Single(item => item.Kind == "authenticationSettings").Action);
        Assert.All(items.Where(item => item.Kind is "entities" or "relationships"), item => Assert.Equal(HealthModelBuildAction.Skipped, item.Action));
    }

    // A step that throws anything has failed, and the result still lists what was written: a timeout inside the SDK is a
    // cancellation the caller did not ask for.
    [Theory]
    [InlineData("timeout")]
    [InlineData("unexpected")]
    public async Task RunAsync_ReportsAStepThatThrowsAnything_AsFailed(string failure)
    {
        Exception thrown = failure == "timeout" ? new TaskCanceledException("The request timed out.") : new NotSupportedException("Not expected.");
        var failing = EntityName("component-1-2");
        var items = await HealthModelBuildExecutor.RunAsync(
            CreatePlan(),
            (step, _) => step.Name == failing ? throw thrown : Task.FromResult<JsonObject?>(null),
            maxParallel: 8,
            TestContext.Current.CancellationToken);

        Assert.Equal([failing], Assert.Single(items, item => item.Action == HealthModelBuildAction.Failed).Names);
        Assert.Equal(3, items.Count(item => item.Action == HealthModelBuildAction.Skipped));
        Assert.Equal(51, items.Count(item => item.Action == HealthModelBuildAction.Create));
    }

    [Fact]
    public async Task RunAsync_EndsWhenTheCallerCancels()
    {
        using var cancellation = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => HealthModelBuildExecutor.RunAsync(
            CreatePlan(),
            (_, token) =>
            {
                cancellation.Cancel();
                token.ThrowIfCancellationRequested();
                return Task.FromResult<JsonObject?>(null);
            },
            maxParallel: 1,
            cancellation.Token));
    }

    [Fact]
    public async Task RunAsync_RunsObjectsSideBySide_ButNoMoreThanTheBound()
    {
        var (running, peak) = (0, 0);

        await HealthModelBuildExecutor.RunAsync(
            CreatePlan(),
            async (_, token) =>
            {
                var now = Interlocked.Increment(ref running);
                int seen;
                while ((seen = Volatile.Read(ref peak)) < now && Interlocked.CompareExchange(ref peak, now, seen) != seen)
                {
                }
                await Task.Delay(5, token);
                Interlocked.Decrement(ref running);
                return null;
            },
            maxParallel: 4,
            TestContext.Current.CancellationToken);

        Assert.InRange(peak, 2, 4);
    }
}
