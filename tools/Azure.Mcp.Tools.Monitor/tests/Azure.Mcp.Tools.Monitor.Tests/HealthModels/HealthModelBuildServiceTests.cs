// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.Mcp.Tools.Monitor.Services;
using Azure.ResourceManager.CloudHealth;
using Xunit;
using static Azure.Mcp.Tools.Monitor.Tests.HealthModels.HealthModelBuildFixture;

namespace Azure.Mcp.Tools.Monitor.Tests.HealthModels;

public class HealthModelBuildServiceTests
{
    private static async Task<HealthModelBuildResult> Run(FakeHealthModelBuildClient client, string manifest, string? location = Location)
    {
        using var parsed = HealthModelBuildManifest.Parse(manifest);
        return await MonitorHealthModelBuildService.RunAsync(client, parsed, Model, location, TestContext.Current.CancellationToken);
    }

    private static int Count(HealthModelBuildResult result, HealthModelBuildAction action) => result.Succeeded.Count(item => item.Action == action);

    [Fact]
    public async Task RunAsync_BuildsAModelFromScratch_AndIsDoneAfterOneRun()
    {
        var client = new FakeHealthModelBuildClient();
        var manifest = Manifest().ToJsonString();

        var built = await Run(client, manifest);
        Assert.Equal((55, 0, 55, 1), (Count(built, HealthModelBuildAction.Created), built.Errors.Count, client.Made("put").Count, client.Made("get").Count));

        client.Calls.Clear();
        var again = await Run(client, manifest);
        Assert.Equal((54, 0, 0, 55), (Count(again, HealthModelBuildAction.Unchanged), again.Errors.Count, client.Made("put").Count, client.Made("get").Count));
    }

    [Fact]
    public async Task RunAsync_ReadsTheModelAndEachResourceItNames_AndNothingElse()
    {
        var client = new FakeHealthModelBuildClient(LiveModel());

        await Run(client, """{"entities":[{"name":"hm-test-flow-1","properties":{"displayName":"Flow"}}],"delete":{"relationships":["link-hm-test-resource-1"]}}""");

        Assert.Equal(
            ["entities/hm-test-flow-1", "model/hm-test", "relationships/link-hm-test-resource-1"],
            client.Made("get").Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task RunAsync_StopsAtOnce_WhenTheModelDoesNotExist()
    {
        var client = new FakeHealthModelBuildClient();

        var failure = await Assert.ThrowsAsync<ArgumentException>(() => Run(client, """{"entities":[{"name":"api"}],"delete":{"relationships":["old"]}}""", location: null));

        Assert.Contains("Health model 'hm-test' does not exist", failure.Message, StringComparison.Ordinal);
        Assert.Equal(["get model/hm-test"], client.Calls);
    }

    [Fact]
    public async Task RunAsync_DeletesAnEntity_AndLeavesItsRelationshipsToTheApi()
    {
        var client = new FakeHealthModelBuildClient(LiveModel());

        var result = await Run(client, """{"delete":{"entities":["hm-test-resource-1"]}}""");

        Assert.Equal([new HealthModelBuildSuccess(HealthModelResourceType.Entities, "hm-test-resource-1", HealthModelBuildAction.Deleted)], result.Succeeded);
        Assert.Equal(["entities/hm-test-resource-1"], client.Made("delete"));
        Assert.DoesNotContain(Key(HealthModelResourceType.Relationships, "link-hm-test-resource-1"), client.Live.Keys);
    }

    [Fact]
    public async Task RunAsync_CountsAResourceThatIsAlreadyGone_AsDone()
    {
        var client = new FakeHealthModelBuildClient(LiveModel());

        var result = await Run(client, """{"delete":{"entities":["ghost"]}}""");

        Assert.Equal([new HealthModelBuildSuccess(HealthModelResourceType.Entities, "ghost", HealthModelBuildAction.Unchanged)], result.Succeeded);
        Assert.Empty(client.Made("delete"));
    }

    [Fact]
    public async Task RunAsync_ReplacesAnArray_AndKeepsTheRestOfTheResource()
    {
        var client = new FakeHealthModelBuildClient(LiveModel());
        var entityKey = Key(HealthModelResourceType.Entities, EntityName("resource-1"));

        var result = await Run(client, """{"entities":[{"name":"hm-test-resource-1","properties":{"signalGroups":{"azureResource":{"signals":[]}}}}]}""");

        Assert.Equal([new HealthModelBuildSuccess(HealthModelResourceType.Entities, EntityName("resource-1"), HealthModelBuildAction.Updated)], result.Succeeded);
        var properties = ((HealthModelEntityData)client.Live[entityKey]).Properties!;
        Assert.Empty(properties.SignalGroups!.AzureResource!.Signals);
        Assert.Equal(("ui-angular", 40d), (properties.DisplayName, properties.CanvasPosition!.X));
    }

    [Fact]
    public async Task RunAsync_WritesBeforeItDeletes()
    {
        var client = new FakeHealthModelBuildClient(LiveModel());
        const string move = """{"relationships":[{"name":"moved","properties":{"parentEntityName":"hm-test-component-1-1","childEntityName":"hm-test-resource-2"}}],"delete":{"relationships":["link-hm-test-resource-2"]}}""";

        var result = await Run(client, move);

        Assert.Equal(["put relationships/moved", "delete relationships/link-hm-test-resource-2"], client.Calls.Where(call => !call.StartsWith("get", StringComparison.Ordinal)));
        Assert.Equal([HealthModelBuildAction.Created, HealthModelBuildAction.Deleted], result.Succeeded.Select(item => item.Action));
    }
}
