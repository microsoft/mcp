// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.Mcp.Tools.Monitor.Services;
using Xunit;
using static Azure.Mcp.Tools.Monitor.Tests.HealthModels.HealthModelBuildFixture;

namespace Azure.Mcp.Tools.Monitor.Tests.HealthModels;

public class HealthModelBuildServiceTests
{
    private const string DeleteEntity = """{"delete":{"entities":["hm-test-resource-1"]}}""";

    // A health model held in memory, which does for a step what the service does.
    private sealed class FakeClient(Dictionary<HealthModelKind, Dictionary<string, JsonObject>> live, string? fails = null) : IHealthModelBuildClient
    {
        internal Dictionary<HealthModelKind, Dictionary<string, JsonObject>> Live => live;

        internal ConcurrentQueue<string> Written { get; } = new();

        public string ModelId => HealthModelBuildFixture.ModelId;

        public Task<Dictionary<HealthModelKind, Dictionary<string, JsonObject>>> ReadAsync(IReadOnlySet<HealthModelKind> kinds, CancellationToken cancellationToken)
        {
            lock (live)
            {
                return Task.FromResult(live
                    .Where(pair => pair.Key == HealthModelKind.HealthModel || kinds.Contains(pair.Key))
                    .ToDictionary(pair => pair.Key, pair => pair.Value.ToDictionary(item => item.Key, item => (JsonObject)item.Value.DeepClone(), StringComparer.OrdinalIgnoreCase)));
            }
        }

        public Task<JsonObject?> WriteAsync(HealthModelBuildStep step, CancellationToken cancellationToken)
        {
            if (step.Name == fails)
            {
                throw new RequestFailedException(500, "Boom", "InternalServerError", null);
            }

            lock (live)
            {
                Write(live, step);
            }

            Written.Enqueue(step.Label);
            return Task.FromResult<JsonObject?>(null);
        }
    }

    private static Task<HealthModelBuildResult> Run(FakeClient client, string manifest, HealthModelBuildMode mode, string? expectedPlan = null, string? policy = null) =>
        MonitorHealthModelBuildService.RunAsync(
            client, HealthModelBuildManifest.Parse(manifest, Model), Model, new(manifest, mode, expectedPlan), HealthModelBuildPolicy.Parse(policy), TestContext.Current.CancellationToken);

    private static int Count(HealthModelBuildResult result, string action) => result.Counts.GetValueOrDefault(action)?.Values.Sum() ?? 0;

    // Priority one: a whole model from nothing. The preview writes nothing and lists the plan; the apply of that plan writes all of
    // it and lists nothing, since nothing went wrong; and the same manifest again finds nothing left to do.
    [Fact]
    public async Task RunAsync_BuildsAModelFromScratch_AndIsDoneAfterOneApply()
    {
        var client = new FakeClient(new());
        var manifest = Manifest().ToJsonString();

        var preview = await Run(client, manifest, HealthModelBuildMode.Preview);
        Assert.Equal((HealthModelBuildOutcome.Previewed, 55, 0), (preview.Outcome, Count(preview, "Create"), client.Written.Count));
        Assert.Equal(55, preview.Items.Sum(item => item.Names.Count));

        var applied = await Run(client, manifest, HealthModelBuildMode.Apply, preview.PlanId);
        Assert.Equal((HealthModelBuildOutcome.Applied, 55, 55), (applied.Outcome, Count(applied, "Create"), client.Written.Count));
        Assert.Empty(applied.Items);

        var again = await Run(client, manifest, HealthModelBuildMode.Preview);
        Assert.Equal((55, 0), (Count(again, "Unchanged"), again.Items.Count));
    }

    // An apply that must not run writes nothing, and says which of the three reasons stopped it.
    [Theory]
    [InlineData(null, null, HealthModelBuildOutcome.PlanRequired)]
    [InlineData("0000000000000000", null, HealthModelBuildOutcome.PlanChanged)]
    [InlineData(null, "Create,Update", HealthModelBuildOutcome.Blocked)]
    public async Task RunAsync_WritesNothing_WhenAnApplyIsStopped(string? expectedPlan, string? policy, HealthModelBuildOutcome outcome)
    {
        var client = new FakeClient(LiveModel());

        var result = await Run(client, DeleteEntity, HealthModelBuildMode.Apply, expectedPlan, policy);

        Assert.Equal(outcome, result.Outcome);
        Assert.Empty(client.Written);
        Assert.NotEmpty(result.Items);
    }

    // Someone else edits the entity between the preview and the apply. The plan is no longer the one that was reviewed, so it
    // does not run, and the result carries the plan as it is now.
    [Fact]
    public async Task RunAsync_StopsAnApply_WhenTheModelChangedSinceThePreview()
    {
        var client = new FakeClient(LiveModel());
        var preview = await Run(client, DeleteEntity, HealthModelBuildMode.Preview);

        client.Live[HealthModelKind.Entities][EntityName("resource-1")]["properties"]!["displayName"] = "Renamed by someone else";
        var stale = await Run(client, DeleteEntity, HealthModelBuildMode.Apply, preview.PlanId);

        Assert.Equal(HealthModelBuildOutcome.PlanChanged, stale.Outcome);
        Assert.NotEqual(preview.PlanId, stale.PlanId);
        Assert.Empty(client.Written);

        var applied = await Run(client, DeleteEntity, HealthModelBuildMode.Apply, stale.PlanId);
        Assert.Equal(HealthModelBuildOutcome.Applied, applied.Outcome);
        Assert.Equal([$"relationships/{RelationshipName("resource-1")}", $"entities/{EntityName("resource-1")}"], client.Written);
    }

    // A model delete takes everything in the model with it, so the plan ID stands for that too: an object added since the preview
    // is one nobody reviewed, and the apply does not run.
    [Fact]
    public async Task RunAsync_StopsAModelDelete_WhenAnObjectWasAddedSinceThePreview()
    {
        const string deleteModel = """{"delete":{"healthModel":true}}""";
        var client = new FakeClient(LiveModel());
        var preview = await Run(client, deleteModel, HealthModelBuildMode.Preview);

        client.Live[HealthModelKind.Entities]["added-later"] = JsonNode.Parse("""{"name":"added-later","properties":{"displayName":"Added"}}""")!.AsObject();
        var stale = await Run(client, deleteModel, HealthModelBuildMode.Apply, preview.PlanId);

        Assert.Equal(HealthModelBuildOutcome.PlanChanged, stale.Outcome);
        Assert.Empty(client.Written);

        var applied = await Run(client, deleteModel, HealthModelBuildMode.Apply, stale.PlanId);
        Assert.Equal(HealthModelBuildOutcome.Applied, applied.Outcome);
    }

    // An entity is to move to another parent, and the service refuses the new relationship. The old one is then not deleted,
    // so the entity still has a parent. Nothing was written, so the build did not partly apply: it failed.
    [Fact]
    public async Task RunAsync_DeletesNothing_AfterAWriteThatFailed()
    {
        var client = new FakeClient(LiveModel(), fails: "moved");
        var manifest = """{"relationships":[{"name":"moved","properties":{"parentEntityName":"hm-test-component-1-1","childEntityName":"hm-test-resource-2"}}],"delete":{"relationships":["link-hm-test-resource-2"]}}""";

        var result = await Run(client, manifest, HealthModelBuildMode.Apply);

        Assert.Equal((HealthModelBuildOutcome.Failed, 1, 1), (result.Outcome, Count(result, "Failed"), Count(result, "Skipped")));
        Assert.Empty(client.Written);
        Assert.Contains(RelationshipName("resource-2"), client.Live[HealthModelKind.Relationships].Keys);
    }

    // The service refuses one entity. Its relationships are skipped, everything else is written, and the result lists only those four.
    [Fact]
    public async Task RunAsync_ReportsAPartialApply_WithOnlyWhatWentWrong()
    {
        var client = new FakeClient(new(), fails: EntityName("component-1-2"));
        var manifest = Manifest().ToJsonString();
        var preview = await Run(client, manifest, HealthModelBuildMode.Preview);

        var result = await Run(client, manifest, HealthModelBuildMode.Apply, preview.PlanId);

        Assert.Equal((HealthModelBuildOutcome.PartiallyApplied, 51, 1, 3), (result.Outcome, Count(result, "Create"), Count(result, "Failed"), Count(result, "Skipped")));
        Assert.Equal(4, result.Items.Sum(item => item.Names.Count));
        Assert.All(result.Items, item => Assert.NotNull(item.Error));
    }
}
