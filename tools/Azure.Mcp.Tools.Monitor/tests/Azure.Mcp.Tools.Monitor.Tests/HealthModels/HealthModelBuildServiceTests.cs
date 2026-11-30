// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.Mcp.Tools.Monitor.Services;
using Xunit;
using static Azure.Mcp.Tools.Monitor.Tests.HealthModels.HealthModelBuildFixture;

namespace Azure.Mcp.Tools.Monitor.Tests.HealthModels;

public class HealthModelBuildServiceTests
{
    private static Task<HealthModelBuildResult> Run(FakeHealthModelBuildClient client, string manifest) =>
        MonitorHealthModelBuildService.RunAsync(client, HealthModelBuildManifest.Parse(manifest, Model), Model, TestContext.Current.CancellationToken);

    private static int Count(HealthModelBuildResult result, HealthModelBuildAction action) => result.Succeeded.Count(item => item.Action == action);

    // A whole model from nothing, and then nothing left to do: the second run reads every resource it names, once, and writes none.
    [Fact]
    public async Task RunAsync_BuildsAModelFromScratch_AndIsDoneAfterOneRun()
    {
        var client = new FakeHealthModelBuildClient();
        var manifest = Manifest().ToJsonString();

        var built = await Run(client, manifest);
        Assert.Equal((55, 0, 55, 1), (Count(built, HealthModelBuildAction.Created), built.Errors.Count, client.Made("put").Count, client.Made("get").Count));

        client.Calls.Clear();
        var again = await Run(client, manifest);
        Assert.Equal((55, 0, 0, 55), (Count(again, HealthModelBuildAction.Unchanged), again.Errors.Count, client.Made("put").Count, client.Made("get").Count));
    }

    // One read for each named resource and the model, and no more: a model of thousands of resources is not listed to change one.
    [Fact]
    public async Task RunAsync_ReadsTheModelAndEachResourceItNames_AndNothingElse()
    {
        var client = new FakeHealthModelBuildClient(LiveModel());

        await Run(client, """{"entities":[{"name":"hm-test-flow-1","properties":{"displayName":"Flow"}}],"delete":{"relationships":["link-hm-test-resource-1"]}}""");

        Assert.Equal(
            ["entities/hm-test-flow-1", "healthModel/hm-test", "relationships/link-hm-test-resource-1"],
            client.Made("get").Order(StringComparer.Ordinal));
    }

    // A model that is not there is told at the first read; no resource is read or written.
    [Fact]
    public async Task RunAsync_StopsAtOnce_WhenTheModelDoesNotExist()
    {
        var client = new FakeHealthModelBuildClient();

        var failure = await Assert.ThrowsAsync<ArgumentException>(() => Run(client, """{"entities":[{"name":"api"}],"delete":{"relationships":["old"]}}"""));

        Assert.Contains("Health model 'hm-test' does not exist", failure.Message, StringComparison.Ordinal);
        Assert.Equal(["get healthModel/hm-test"], client.Calls);
    }

    // The API removes the relationships of a deleted entity itself, so the build asks for the entity only.
    [Fact]
    public async Task RunAsync_DeletesAnEntity_AndLeavesItsRelationshipsToTheApi()
    {
        var client = new FakeHealthModelBuildClient(LiveModel());

        var result = await Run(client, """{"delete":{"entities":["hm-test-resource-1"]}}""");

        Assert.Equal([new HealthModelBuildSuccess("entities", "hm-test-resource-1", HealthModelBuildAction.Deleted)], result.Succeeded);
        Assert.Equal(["entities/hm-test-resource-1"], client.Made("delete"));
        Assert.DoesNotContain(Key(HealthModelKind.Relationships, "link-hm-test-resource-1"), client.Live.Keys);
    }

    // A resource that is already gone counts as done, so the same manifest can be run again.
    [Fact]
    public async Task RunAsync_CountsAResourceThatIsAlreadyGone_AsDone()
    {
        var client = new FakeHealthModelBuildClient(LiveModel());

        var result = await Run(client, """{"delete":{"entities":["ghost"]}}""");

        Assert.Equal([new HealthModelBuildSuccess("entities", "ghost", HealthModelBuildAction.Unchanged)], result.Succeeded);
        Assert.Empty(client.Made("delete"));
    }

    // A signal is removed by sending the entity's signals without it: the array replaces the live one, the rest of the entity stays.
    [Fact]
    public async Task RunAsync_ReplacesAnArray_AndKeepsTheRestOfTheResource()
    {
        var client = new FakeHealthModelBuildClient(LiveModel());
        var entity = Key(HealthModelKind.Entities, EntityName("resource-1"));

        var result = await Run(client, """{"entities":[{"name":"hm-test-resource-1","properties":{"signalGroups":{"azureResource":{"signals":[]}}}}]}""");

        Assert.Equal([new HealthModelBuildSuccess("entities", EntityName("resource-1"), HealthModelBuildAction.Updated)], result.Succeeded);
        var properties = client.Live[entity]["properties"]!;
        Assert.True(properties["signalGroups"]!["azureResource"]!["signals"] is null or JsonArray { Count: 0 });
        Assert.Equal(("ui-angular", 40), (properties["displayName"]!.GetValue<string>(), properties["canvasPosition"]!["x"]!.GetValue<int>()));
    }

    // An entity moves to another parent in one run: the new relationship first, then the old one goes.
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
