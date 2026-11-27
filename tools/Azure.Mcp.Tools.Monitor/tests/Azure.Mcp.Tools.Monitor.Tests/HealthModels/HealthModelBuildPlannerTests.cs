// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.Mcp.Tools.Monitor.Services;
using Xunit;
using static Azure.Mcp.Tools.Monitor.Tests.HealthModels.HealthModelBuildFixture;

namespace Azure.Mcp.Tools.Monitor.Tests.HealthModels;

public class HealthModelBuildPlannerTests
{
    private const string Threshold = "/properties/signalGroups/azureResource/signals/workload-metric/evaluationRules/unhealthyRule/threshold";

    private static List<string> Labels(HealthModelBuildPlan plan, HealthModelBuildAction action) =>
        [.. plan.Steps.Where(step => step.Action == action).Select(step => step.Label).Order(StringComparer.Ordinal)];

    // The full model from nothing: every object is created, the referenced before the referencing, and the layout is the
    // one the Designer would draw, though the manifest holds no position.
    [Fact]
    public void Plan_CreatesAFreshModelInDependencyOrder_AndLaysItOut()
    {
        var plan = Plan(Manifest().ToJsonString()).Steps;

        Assert.All(plan, step => Assert.Equal(HealthModelBuildAction.Create, step.Action));
        Assert.Equal(
            [(HealthModelKind.HealthModel, 1), (HealthModelKind.AuthenticationSettings, 1), (HealthModelKind.Entities, 27), (HealthModelKind.Relationships, 26)],
            plan.GroupBy(step => step.Kind).Select(group => (group.Key, group.Count())));
        Assert.All(plan, step => Assert.All(step.DependsOn!, dependency => Assert.True(plan[dependency].Wave < step.Wave)));
        Assert.Equal([0, 1, 1, 2, 2, 3], new[] { Model, "auth-system", EntityName("flow-1"), EntityName("resource-1"), RelationshipName("flow-1"), RelationshipName("resource-1") }
            .Select(name => plan.First(step => step.Name == name).Wave));
        List<string> Waits(string name) => [.. plan.Single(step => step.Name == name).DependsOn!.Select(index => plan[index].Name).Order(StringComparer.Ordinal)];
        Assert.Equal(["auth-system", Model], Waits(EntityName("resource-1")));
        Assert.Equal([Model, EntityName("component-1-2"), EntityName("resource-2")], Waits(RelationshipName("resource-2")));
        Assert.All(
            plan.Where(step => step.Kind == HealthModelKind.Entities),
            step =>
            {
                var expected = Entities.Single(entity => EntityName(entity.Suffix) == step.Name);
                var spot = step.Body!["properties"]!["canvasPosition"]!;
                Assert.Equal((expected.X, expected.Y), (spot["x"]!.GetValue<int>(), spot["y"]!.GetValue<int>()));
            });
    }

    // Asking for what is already live changes nothing, though the live objects carry fields the manifest never mentions.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Plan_FindsNothingToDo_WhenTheLiveModelAlreadyMatches(bool positions)
    {
        var plan = Plan(Manifest(positions).ToJsonString(), LiveModel());

        Assert.Equal(1 + 1 + 27 + 26, plan.Steps.Count);
        Assert.All(plan.Steps, step => Assert.Equal(HealthModelBuildAction.Unchanged, step.Action));
    }

    // Granular updates through a partial object and through a patch: each reports the live and the new value at every path it changes.
    [Theory]
    [InlineData("""{"healthModel":{"tags":{"env":"test","owner":null}}}""", Model, "tags.owner:\"andre\">;tags.env:>\"test\"")]
    [InlineData("""{"entities":[{"name":"hm-test-resource-1","properties":{"displayName":"Angular UI"}}]}""", "hm-test-resource-1", "properties.displayName:\"ui-angular\">\"Angular UI\"")]
    [InlineData("""{"entities":[{"name":"hm-test-resource-1","properties":{"canvasPosition":{"x":100,"y":600}}}]}""", "hm-test-resource-1", "properties.canvasPosition.x:40>100;properties.canvasPosition.y:550>600")]
    [InlineData("""{"entities":[{"name":"hm-test-resource-1","properties":{"signalGroups":{"azureResource":{"signals":[{"name":"workload-metric","evaluationRules":{"unhealthyRule":{"threshold":90}}}]}}}}]}""", "hm-test-resource-1", "properties.signalGroups.azureResource.signals[workload-metric].evaluationRules.unhealthyRule.threshold:80>90")]
    [InlineData("""{"patches":[{"kind":"entities","names":["hm-test-resource-1"],"set":{"/properties/signalGroups/azureResource/signals/workload-metric/evaluationRules/unhealthyRule/threshold":90}}]}""", "hm-test-resource-1", "properties.signalGroups.azureResource.signals[workload-metric].evaluationRules.unhealthyRule.threshold:80>90")]
    [InlineData("""{"patches":[{"kind":"entities","names":["hm-test-flow-1"],"set":{"/properties/signalGroups/dependencies/ignoreUnknown":true}}]}""", "hm-test-flow-1", "properties.signalGroups.dependencies.ignoreUnknown:false>true")]
    [InlineData("""{"patches":[{"kind":"entities","names":["hm-test-resource-1"],"remove":["/properties/signalGroups/azureResource/signals/workload-metric"]}]}""", "hm-test-resource-1", "properties.signalGroups.azureResource.signals[workload-metric]:{>")]
    public void Plan_ReportsEachValueAnUpdateChanges(string manifest, string name, string expected)
    {
        var plan = Plan(manifest, LiveModel());

        var step = Assert.Single(plan.Steps, step => step.Action != HealthModelBuildAction.Unchanged);
        Assert.Equal((name, HealthModelBuildAction.Update), (step.Name, step.Action));
        var changes = Changes(step);
        Assert.True(expected.EndsWith("{>", StringComparison.Ordinal) ? changes.StartsWith(expected[..^1], StringComparison.Ordinal) && changes.EndsWith('>') : changes == expected, changes);
    }

    // One patch reaches every object it names, and each change is the same, so the result can show them as one item.
    [Fact]
    public void Plan_AppliesOnePatchToEveryNamedObject()
    {
        var names = CpuEntities.Select(EntityName).ToList();
        var manifest = new JsonObject { ["patches"] = new JsonArray(new JsonObject { ["kind"] = "entities", ["names"] = new JsonArray([.. names.Select(name => (JsonNode)name)]), ["set"] = new JsonObject { [Threshold] = 90 } }) };

        var plan = Plan(manifest.ToJsonString(), LiveModel());

        Assert.Equal(names.Order(StringComparer.Ordinal), Labels(plan, HealthModelBuildAction.Update).Select(label => label["entities/".Length..]));
        Assert.Single(plan.Steps.Where(step => step.Action == HealthModelBuildAction.Update).Select(Changes).Distinct());
    }

    // What cannot be planned is refused with the name of the object and of the field, so one retry can fix it.
    [Theory]
    [InlineData("""{"entities":[{"name":"hm-test-flow-1","properties":{"purpose":"Entry point"}}]}""", "entities/hm-test-flow-1: CloudHealth API 2026-11-01 has no properties.purpose.")]
    [InlineData("""{"healthModel":{"description":"Travel","displayName":"Travel"}}""", "healthModel/hm-test: CloudHealth API 2026-11-01 has no description, displayName.")]
    [InlineData("""{"relationships":[{"name":"link-hm-test-flow-1","properties":{"impact":"Limited"}}]}""", "has no properties.impact.")]
    [InlineData("""{"patches":[{"kind":"entities","names":["hm-test-flow-1"],"set":{"/properties/purpose":"Entry point"}}]}""", "has no properties.purpose.")]
    [InlineData("""{"patches":[{"kind":"entities","names":["nobody"],"set":{"/properties/displayName":"x"}}]}""", "patches[0]: entities/nobody does not exist.")]
    [InlineData("""{"patches":[{"kind":"entities","names":["hm-test-resource-1"],"set":{"/properties/signalGroups/azureResource/signals/nope/displayName":"x"}}]}""", "finds no element 'nope'.")]
    [InlineData("""{"patches":[{"kind":"entities","names":["hm-test-flow-1"],"set":{"/properties/displayName":"x"}}],"delete":{"entities":["hm-test-flow-1"]}}""", "entities/hm-test-flow-1 is both patched and deleted.")]
    public void Plan_RefusesWhatItCannotPlan_AndNamesIt(string manifest, string expected)
    {
        var failure = Assert.Throws<ArgumentException>(() => Plan(manifest, LiveModel()));

        Assert.Contains(expected, failure.Message, StringComparison.Ordinal);
    }

    // A build has read that the model is not there, so it does not send objects into it one by one to be refused. A delete or a
    // patch of its objects is no different: a mistyped model must not look like an apply that finished.
    [Theory]
    [InlineData("""{"entities":[{"name":"api","properties":{"displayName":"API"}}]}""")]
    [InlineData("""{"delete":{"entities":["checkout"]}}""")]
    [InlineData("""{"patches":[{"kind":"entities","names":["api"],"set":{"/properties/impact":"Limited"}}]}""")]
    public void Plan_NeedsTheModelToExistOrToBeInTheManifest(string manifest)
    {
        Assert.Contains("does not exist", Assert.Throws<ArgumentException>(() => Plan(manifest)).Message, StringComparison.Ordinal);
    }

    // The model itself is the exception: a model that is gone is already deleted.
    [Fact]
    public void Plan_FindsNothingToDelete_WhenTheModelIsAlreadyGone()
    {
        Assert.Equal(HealthModelBuildAction.Unchanged, Assert.Single(Plan("""{"delete":{"healthModel":true}}""").Steps).Action);
    }

    // The identities a model runs as are a set of resource IDs, each with an empty value: one that is added, removed or swapped is a change.
    [Theory]
    [InlineData("""{"healthModel":{"identity":{"userAssignedIdentities":{"U1":null,"U2":{}}}}}""")]
    [InlineData("""{"healthModel":{"identity":{"userAssignedIdentities":{"U2":{}}}}}""")]
    [InlineData("""{"healthModel":{"identity":{"userAssignedIdentities":{"U1":null}}}}""")]
    public void Plan_FindsAChangeOfTheUserAssignedIdentities(string manifest)
    {
        const string identities = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg/providers/Microsoft.ManagedIdentity/userAssignedIdentities/";
        var live = Live(Plan("""{"healthModel":{"location":"swedencentral","identity":{"type":"UserAssigned","userAssignedIdentities":{"U1":{},"U3":{}}}}}""".Replace("U1", identities + "u1", StringComparison.Ordinal).Replace("U3", identities + "u3", StringComparison.Ordinal)).Steps);

        var plan = Plan(manifest.Replace("U1", identities + "u1", StringComparison.Ordinal).Replace("U2", identities + "u2", StringComparison.Ordinal), live);

        Assert.Equal(HealthModelBuildAction.Update, Assert.Single(plan.Steps).Action);
    }

    // The layout is worked out from the live entities too, however deep they are chained: the stack does not hold a level of it per entity.
    [Fact]
    public async Task Layout_LaysOutAChainOfFiveThousandEntities()
    {
        var names = Enumerable.Range(0, 5000).Select(index => $"e{index:D5}").ToArray();

        var assigned = await Task.Run(() => HealthModelLayout.Assign(names, names.Zip(names.Skip(1), (parent, child) => (parent, child)), new Dictionary<string, (double X, double Y)>()));

        Assert.Equal(names.Length, assigned.Count);
    }

    // What the API accepts in an object is the API's to decide, and to refuse with its own error: a name it would not take, a
    // relationship to an entity that is not there, a model without a location, a setting that something still uses. None of
    // these stops a plan.
    [Theory]
    [InlineData("""{"entities":[{"name":"c1","properties":{"displayName":"Short name"}}]}""", "Create:entities/c1")]
    [InlineData("""{"relationships":[{"name":"new-link","properties":{"parentEntityName":"hm-test-flow-1","childEntityName":"ghost"}}]}""", "Create:relationships/new-link")]
    [InlineData("""{"delete":{"authenticationSettings":["auth-system"]}}""", "Delete:authenticationSettings/auth-system")]
    public void Plan_LeavesTheApisRulesToTheApi(string manifest, string expected)
    {
        var plan = Plan(manifest, LiveModel());

        Assert.Equal(expected, string.Join(',', plan.Steps.Where(step => step.Action != HealthModelBuildAction.Unchanged).Select(step => $"{step.Action}:{step.Label}")));
    }

    [Fact]
    public void Plan_SendsAModelWithoutALocation_ForTheApiToRefuse()
    {
        var step = Assert.Single(Plan("""{"healthModel":{"tags":{"a":"b"}}}""").Steps);

        Assert.Equal((HealthModelKind.HealthModel, HealthModelBuildAction.Create), (step.Kind, step.Action));
    }

    // An object read with 'inspect' carries what the service set. Sent back as it is, it changes nothing and is not refused.
    [Fact]
    public void Plan_AcceptsAnObjectAsTheServiceReturnsIt()
    {
        var live = LiveModel();
        var entity = (JsonObject)live[HealthModelKind.Entities][EntityName("resource-1")].DeepClone();
        entity["type"] = "Microsoft.CloudHealth/healthmodels/entities";
        entity["systemData"] = new JsonObject { ["createdBy"] = "someone" };
        entity["properties"]!["signalGroups"]!["azureResource"]!["signals"]![0]!["status"] = new JsonObject { ["healthState"] = "Healthy", ["value"] = 1 };

        // A field of a later API version, which this SDK does not know: the service returned it, so it is the service's.
        live[HealthModelKind.Entities][EntityName("resource-1")]["properties"]!["addedLater"] = "by the service";
        entity["properties"]!["addedLater"] = "by the service";

        var plan = Plan(new JsonObject { ["entities"] = new JsonArray(entity) }.ToJsonString(), live);

        Assert.Equal(HealthModelBuildAction.Unchanged, Assert.Single(plan.Steps).Action);
    }

    // Deletes are named. One of something that is already gone changes nothing, so a manifest can be applied twice. An entity takes
    // its relationships with it, each as a step that runs before the entity's.
    [Theory]
    [InlineData("""{"delete":{"relationships":["link-hm-test-resource-1","never-there"]}}""", "relationships/link-hm-test-resource-1", "relationships/never-there")]
    [InlineData("""{"delete":{"entities":["hm-test-resource-1"]}}""", "entities/hm-test-resource-1,relationships/link-hm-test-resource-1", "")]
    [InlineData("""{"delete":{"entities":["hm-test-component-1-2"]}}""", "entities/hm-test-component-1-2,relationships/link-hm-test-component-1-2,relationships/link-hm-test-resource-2,relationships/link-hm-test-resource-3", "")]
    [InlineData("""{"delete":{"healthModel":true}}""", "healthModel/hm-test", "")]
    public void Plan_DeletesWhatIsNamed_AndTheRelationshipsOfADeletedEntity(string manifest, string deleted, string unchanged)
    {
        var plan = Plan(manifest, LiveModel());

        Assert.Equal(deleted, string.Join(',', Labels(plan, HealthModelBuildAction.Delete)));
        Assert.Equal(unchanged, string.Join(',', Labels(plan, HealthModelBuildAction.Unchanged)));
        Assert.All(
            plan.Steps.Where(step => step is { Kind: HealthModelKind.Entities, Action: HealthModelBuildAction.Delete }),
            entity => Assert.Equal(
                plan.Steps.Count(step => step.Kind == HealthModelKind.Relationships),
                entity.DependsOn!.Count(index => plan.Steps[index].Wave < entity.Wave)));
    }

    // Moving an entity to another parent: the new relationship is written before the old one is deleted, so the entity is never without a parent.
    [Fact]
    public void Plan_WritesBeforeItDeletes()
    {
        var manifest = """{"relationships":[{"name":"moved","properties":{"parentEntityName":"hm-test-component-1-1","childEntityName":"hm-test-resource-2"}}],"delete":{"relationships":["link-hm-test-resource-2"]}}""";

        var plan = Plan(manifest, LiveModel()).Steps;

        Assert.Equal(["moved", "link-hm-test-resource-2"], plan.Select(step => step.Name));
        Assert.True(plan[0].Wave < plan[1].Wave);
        Assert.Equal([0], plan[1].DependsOn);
    }

    // The server's owner says which operation is allowed on which kind. What a change reaches beyond its own object counts too.
    [Theory]
    [InlineData("Create,Update", """{"delete":{"relationships":["link-hm-test-resource-1"]}}""", "relationships/link-hm-test-resource-1")]
    [InlineData("Create,Update,Delete:relationships", """{"delete":{"relationships":["link-hm-test-resource-1"]}}""", "")]
    [InlineData("Create,Update,Delete:relationships", """{"delete":{"entities":["hm-test-resource-1"]}}""", "entities/hm-test-resource-1")]
    [InlineData("Create,Update,Delete:relationships,Delete:entities", """{"delete":{"healthModel":true}}""", "healthModel/hm-test")]
    [InlineData("Update", """{"entities":[{"name":"new-one","properties":{"displayName":"New"}}]}""", "entities/new-one")]
    [InlineData("Create,Modify", """{"healthModel":{"tags":{"a":"b"}}}""", "healthModel/hm-test")]
    [InlineData("1", """{"healthModel":{"tags":{"a":"b"}}}""", "healthModel/hm-test")]
    [InlineData(null, """{"delete":{"healthModel":true}}""", "")]
    public void Plan_BlocksWhatThePolicyDoesNotAllow(string? policy, string manifest, string blocked)
    {
        var plan = Plan(manifest, LiveModel(), policy);

        Assert.Equal(blocked, string.Join(',', Labels(plan, HealthModelBuildAction.Blocked)));
        Assert.All(plan.Steps.Where(step => step.Action == HealthModelBuildAction.Blocked), step => Assert.Contains(HealthModelBuildPolicy.Variable, step.Error, StringComparison.Ordinal));
    }

    // A discovery rule decides which entities and relationships exist, so deleting one reaches their deletes, and the owner who withholds those withholds this.
    [Theory]
    [InlineData("Create,Update,Delete:discoveryRules,Delete:relationships", true)]
    [InlineData("Create,Update,Delete:discoveryRules,Delete:entities", true)]
    [InlineData("Create,Update,Delete:discoveryRules,Delete:entities,Delete:relationships", false)]
    [InlineData("Delete", false)]
    public void Policy_CountsWhatDeletingADiscoveryRuleDeletes(string policy, bool refused)
    {
        Assert.Equal(refused, HealthModelBuildPolicy.Parse(policy).Refusal(HealthModelBuildOperation.Delete, HealthModelKind.DiscoveryRules) is not null);
    }

    // A build reads only the kinds it has to. Entities and relationships go together.
    [Theory]
    [InlineData("""{"healthModel":{"tags":{"a":"b"}}}""", "")]
    [InlineData("""{"relationships":[{"name":"link"}]}""", "Entities,Relationships")]
    [InlineData("""{"patches":[{"kind":"entities","names":["api"],"set":{"/properties/impact":"Limited"}}]}""", "Entities,Relationships")]
    [InlineData("""{"delete":{"signalDefinitions":["cpu"]}}""", "SignalDefinitions")]
    [InlineData("""{"delete":{"authenticationSettings":["auth"]},"discoveryRules":[{"name":"rule"}]}""", "AuthenticationSettings,DiscoveryRules")]
    [InlineData("""{"delete":{"healthModel":true}}""", "AuthenticationSettings,SignalDefinitions,Entities,DiscoveryRules,Relationships")]
    public void Needs_NamesTheKindsToRead(string manifest, string kinds)
    {
        var needed = HealthModelBuildPlanner.Needs(HealthModelBuildManifest.Parse(manifest, Model));

        Assert.Equal(kinds, string.Join(',', needed.Order()));
    }

    // The plan ID stands for the changes and the live values under them: it moves when either does, and only then.
    [Theory]
    [InlineData("resource-1", false)]
    [InlineData("resource-6", true)]
    public void Plan_GivesTheSameIdOnlyToTheSamePlan(string edited, bool same)
    {
        var manifest = """{"patches":[{"kind":"entities","names":["hm-test-resource-1"],"set":{"THRESHOLD":90}}]}""".Replace("THRESHOLD", Threshold);
        var live = LiveModel();
        var before = Plan(manifest, live).PlanId;

        live[HealthModelKind.Entities][EntityName(edited)]["properties"]!["signalGroups"]!["azureResource"]!["signals"]![0]!["evaluationRules"]!["unhealthyRule"]!["threshold"] = 60;
        var after = Plan(manifest, live).PlanId;

        Assert.Matches("^[0-9a-f]{16}$", before);
        Assert.Equal(same, before == after);
    }
}
