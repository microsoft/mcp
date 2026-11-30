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
    private const string Signal = """{"signalKind":"AzureResourceMetric","name":"workload-metric","metricNamespace":"Microsoft.App/containerApps","metricName":"CpuPercentage","timeGrain":"PT5M","aggregationType":"Average","displayName":"CpuPercentage","refreshInterval":"PT5M","evaluationRules":{"unhealthyRule":{"operator":"GreaterThan","threshold":90}}}""";

    private static List<string> Labels(List<HealthModelBuildStep> plan, HealthModelBuildAction action) =>
        [.. plan.Where(step => step.Action == action).Select(step => Key(step.Kind, step.Name)).Order(StringComparer.Ordinal)];

    // The value at a dotted path, where a number picks an array element.
    private static string? At(JsonNode? node, string path)
    {
        foreach (var segment in path.Split('.'))
        {
            node = int.TryParse(segment, out var index) ? (node as JsonArray)?[index] : (node as JsonObject)?[segment];
        }

        return node?.ToJsonString();
    }

    // The full model from nothing: every resource is created, in the manifest's order. Nothing is added to what the caller wrote.
    [Fact]
    public void Plan_CreatesAFreshModel_AndAddsNothingToIt()
    {
        var plan = Plan(Manifest().ToJsonString());

        Assert.All(plan, step => Assert.Equal(HealthModelBuildAction.Created, step.Action));
        Assert.Equal(
            [(HealthModelKind.HealthModel, 1), (HealthModelKind.AuthenticationSettings, 1), (HealthModelKind.Entities, 27), (HealthModelKind.Relationships, 26)],
            plan.GroupBy(step => step.Kind).Select(group => (group.Key, group.Count())));
        Assert.All(plan.Where(step => step.Kind == HealthModelKind.Entities), step => Assert.Null(step.Body!["properties"]!["canvasPosition"]));
    }

    // Asking for what is already live changes nothing, though the live resources carry fields the manifest never mentions.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Plan_FindsNothingToDo_WhenTheLiveModelAlreadyMatches(bool positions)
    {
        var plan = Plan(Manifest(positions).ToJsonString(), LiveModel());

        Assert.Equal(1 + 1 + 27 + 26, plan.Count);
        Assert.All(plan, step => Assert.Equal(HealthModelBuildAction.Unchanged, step.Action));
    }

    // A partial resource merges into the live one: objects by property, null removes a property, and an array is replaced as a whole.
    [Theory]
    [InlineData("""{"healthModel":{"tags":{"env":"test","owner":null}}}""", Model, "tags", """{"env":"test"}""")]
    [InlineData("""{"entities":[{"name":"hm-test-resource-1","properties":{"displayName":"Angular UI"}}]}""", "hm-test-resource-1", "properties.displayName", "\"Angular UI\"")]
    [InlineData("""{"entities":[{"name":"hm-test-resource-1","properties":{"canvasPosition":{"x":100}}}]}""", "hm-test-resource-1", "properties.canvasPosition", """{"x":100,"y":550}""")]
    [InlineData("""{"entities":[{"name":"hm-test-resource-1","properties":{"signalGroups":{"azureResource":{"signals":[SIGNAL]}}}}]}""", "hm-test-resource-1", "properties.signalGroups.azureResource.signals.0.evaluationRules.unhealthyRule.threshold", "90")]
    [InlineData("""{"entities":[{"name":"hm-test-resource-1","properties":{"signalGroups":{"azureResource":{"signals":[]}}}}]}""", "hm-test-resource-1", "properties.signalGroups.azureResource.signals", "[]")]
    [InlineData("""{"entities":[{"name":"hm-test-resource-1","properties":{"signalGroups":{"azureResource":{"signals":null}}}}]}""", "hm-test-resource-1", "properties.signalGroups.azureResource.signals", null)]
    [InlineData("""{"entities":[{"name":"hm-test-flow-1","properties":{"signalGroups":{"dependencies":{"ignoreUnknown":true}}}}]}""", "hm-test-flow-1", "properties.signalGroups.dependencies.ignoreUnknown", "true")]
    public void Plan_MergesAPartialResourceIntoTheLiveOne(string manifest, string name, string path, string? expected)
    {
        var plan = Plan(manifest.Replace("SIGNAL", Signal, StringComparison.Ordinal), LiveModel());

        var step = Assert.Single(plan, step => step.Action != HealthModelBuildAction.Unchanged);
        Assert.Equal((name, HealthModelBuildAction.Updated, expected), (step.Name, step.Action, At(step.Body, path)));
    }

    // What cannot be sent is refused with the name of the resource and of the field, so one retry can fix it.
    [Theory]
    [InlineData("""{"entities":[{"name":"hm-test-flow-1","properties":{"purpose":"Entry point"}}]}""", "entities/hm-test-flow-1: CloudHealth API 2026-11-01 has no properties.purpose.")]
    [InlineData("""{"healthModel":{"description":"Travel","displayName":"Travel"}}""", "healthModel/hm-test: CloudHealth API 2026-11-01 has no description, displayName.")]
    [InlineData("""{"relationships":[{"name":"link-hm-test-flow-1","properties":{"impact":"Limited"}}]}""", "has no properties.impact.")]
    [InlineData("""{"entities":[{"name":"hm-test-flow-1","properties":{"displayName":5}}]}""", "entities/hm-test-flow-1 is not a valid object")]
    public void Plan_RefusesWhatItCannotSend_AndNamesIt(string manifest, string expected)
    {
        var failure = Assert.Throws<ArgumentException>(() => Plan(manifest, LiveModel()));

        Assert.StartsWith("Invalid --manifest:", failure.Message, StringComparison.Ordinal);
        Assert.Contains(expected, failure.Message, StringComparison.Ordinal);
    }

    // Every mistake of the manifest is named in one error, up to eight.
    [Theory]
    [InlineData(2, "entities/a: CloudHealth API 2026-11-01 has no properties.x. Remove or correct it. entities/b: CloudHealth API 2026-11-01 has no properties.x.")]
    [InlineData(10, "(2 more)")]
    public void Plan_NamesTheMistakesOfAWholeManifest_InOneError(int mistakes, string expected)
    {
        var entities = Enumerable.Range(0, mistakes).Select(index => """{"name":"NAME","properties":{"x":1}}""".Replace("NAME", ((char)('a' + index)).ToString(), StringComparison.Ordinal));

        var failure = Assert.Throws<ArgumentException>(() => Plan("""{"entities":[ENTITIES]}""".Replace("ENTITIES", string.Join(',', entities), StringComparison.Ordinal), LiveModel()));

        Assert.Contains(expected, failure.Message, StringComparison.Ordinal);
    }

    // A named resource of a model that is not there is an error, whatever is asked of it: a mistyped model must not look like
    // a build that finished. The manifest may create the model itself.
    [Theory]
    [InlineData("""{"entities":[{"name":"api","properties":{"displayName":"API"}}]}""")]
    [InlineData("""{"delete":{"entities":["checkout"]}}""")]
    public void Plan_NeedsTheModelToExistOrToBeInTheManifest(string manifest)
    {
        var failure = Assert.Throws<ArgumentException>(() => Plan(manifest));

        Assert.Contains("Health model 'hm-test' does not exist", failure.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"healthModel":{"location":"swedencentral"},"entities":[{"name":"api"}]}""", 2)]
    [InlineData("""{"healthModel":{"tags":{"a":"b"}}}""", 1)]
    [InlineData("""{}""", 0)]
    public void Plan_NeedsNoModel_WhenTheManifestCreatesItOrNamesNothing(string manifest, int steps)
    {
        Assert.Equal(steps, Plan(manifest).Count);
    }

    // The identities a model runs as are a set of resource IDs, each with an empty value: one that is added, removed or swapped is a change.
    [Theory]
    [InlineData("""{"healthModel":{"identity":{"userAssignedIdentities":{"U1":null,"U2":{}}}}}""")]
    [InlineData("""{"healthModel":{"identity":{"userAssignedIdentities":{"U2":{}}}}}""")]
    [InlineData("""{"healthModel":{"identity":{"userAssignedIdentities":{"U1":null}}}}""")]
    public void Plan_FindsAChangeOfTheUserAssignedIdentities(string manifest)
    {
        const string identities = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg/providers/Microsoft.ManagedIdentity/userAssignedIdentities/";
        var live = Live(Plan("""{"healthModel":{"location":"swedencentral","identity":{"type":"UserAssigned","userAssignedIdentities":{"U1":{},"U3":{}}}}}""".Replace("U1", identities + "u1", StringComparison.Ordinal).Replace("U3", identities + "u3", StringComparison.Ordinal)));

        var plan = Plan(manifest.Replace("U1", identities + "u1", StringComparison.Ordinal).Replace("U2", identities + "u2", StringComparison.Ordinal), live);

        Assert.Equal(HealthModelBuildAction.Updated, Assert.Single(plan).Action);
    }

    // A manifest of the same identity in another casing finds the live one: Azure returns IDs in its own casing.
    [Fact]
    public void Plan_FindsNothingToDo_WhenAnIdentityDiffersOnlyInCase()
    {
        const string identity = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg/providers/Microsoft.ManagedIdentity/userAssignedIdentities/u1";
        var live = Live(Plan("""{"healthModel":{"location":"swedencentral","identity":{"type":"UserAssigned","userAssignedIdentities":{"ID":{}}}}}""".Replace("ID", identity, StringComparison.Ordinal)));

        var plan = Plan("""{"healthModel":{"identity":{"userAssignedIdentities":{"ID":{}}}}}""".Replace("ID", identity.ToUpperInvariant(), StringComparison.Ordinal), live);

        Assert.Equal(HealthModelBuildAction.Unchanged, Assert.Single(plan).Action);
    }

    // What the API accepts in a resource is the API's to decide, and to refuse with its own error: a name it would not take, a
    // relationship to an entity that is not there, a model without a location, a setting that something still uses. None of
    // these stops a plan.
    [Theory]
    [InlineData("""{"entities":[{"name":"c1","properties":{"displayName":"Short name"}}]}""", "Created:entities/c1")]
    [InlineData("""{"relationships":[{"name":"new-link","properties":{"parentEntityName":"hm-test-flow-1","childEntityName":"ghost"}}]}""", "Created:relationships/new-link")]
    [InlineData("""{"delete":{"authenticationSettings":["auth-system"]}}""", "Deleted:authenticationSettings/auth-system")]
    [InlineData("""{"healthModel":{"tags":{"a":"b"}}}""", "Updated:healthModel/hm-test")]
    public void Plan_LeavesTheApisRulesToTheApi(string manifest, string expected)
    {
        var plan = Plan(manifest, LiveModel());

        Assert.Equal(expected, string.Join(',', plan.Where(step => step.Action != HealthModelBuildAction.Unchanged).Select(step => $"{step.Action}:{Key(step.Kind, step.Name)}")));
    }

    [Fact]
    public void Plan_SendsAModelWithoutALocation_ForTheApiToRefuse()
    {
        var step = Assert.Single(Plan("""{"healthModel":{"tags":{"a":"b"}}}"""));

        Assert.Equal((HealthModelKind.HealthModel, HealthModelBuildAction.Created), (step.Kind, step.Action));
    }

    // A resource read with 'inspect' carries what the service set. Sent back as it is, it changes nothing and is not refused.
    [Fact]
    public void Plan_AcceptsAResourceAsTheServiceReturnsIt()
    {
        var live = LiveModel();
        var entity = (JsonObject)live[Key(HealthModelKind.Entities, EntityName("resource-1"))].DeepClone();
        entity["type"] = "Microsoft.CloudHealth/healthmodels/entities";
        entity["systemData"] = new JsonObject { ["createdBy"] = "someone" };
        entity["properties"]!["signalGroups"]!["azureResource"]!["signals"]![0]!["status"] = new JsonObject { ["healthState"] = "Healthy", ["value"] = 1 };

        // A field of a later API version, which this SDK does not know: the service returned it, so it is the service's.
        live[Key(HealthModelKind.Entities, EntityName("resource-1"))]["properties"]!["addedLater"] = "by the service";
        entity["properties"]!["addedLater"] = "by the service";

        var plan = Plan(new JsonObject { ["entities"] = new JsonArray(entity) }.ToJsonString(), live);

        Assert.Equal(HealthModelBuildAction.Unchanged, Assert.Single(plan).Action);
    }

    // Deletes are named, any kind but the model. One of something that is already gone changes nothing, so a manifest can be applied twice.
    [Theory]
    [InlineData("""{"delete":{"relationships":["link-hm-test-resource-1","never-there"]}}""", "relationships/link-hm-test-resource-1", "relationships/never-there")]
    [InlineData("""{"delete":{"entities":["hm-test-resource-1"]}}""", "entities/hm-test-resource-1", "")]
    [InlineData("""{"delete":{"signalDefinitions":["gone"],"authenticationSettings":["auth-system"],"discoveryRules":["nope"]}}""", "authenticationSettings/auth-system", "discoveryRules/nope,signalDefinitions/gone")]
    public void Plan_DeletesWhatIsLive_AndFindsNothingToDoForWhatIsGone(string manifest, string deleted, string unchanged)
    {
        var plan = Plan(manifest, LiveModel());

        Assert.Equal(deleted, string.Join(',', Labels(plan, HealthModelBuildAction.Deleted)));
        Assert.Equal(unchanged, string.Join(',', Labels(plan, HealthModelBuildAction.Unchanged)));
        Assert.All(plan.Where(step => step.Action == HealthModelBuildAction.Deleted), step => Assert.Null(step.Body));
    }
}
