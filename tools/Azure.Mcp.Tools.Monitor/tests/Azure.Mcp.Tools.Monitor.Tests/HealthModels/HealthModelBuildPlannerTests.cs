// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ClientModel.Primitives;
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
        [.. plan.Where(step => step.Action == action).Select(step => Key(step.Type, step.Name)).Order(StringComparer.Ordinal)];

    private static string? At(JsonNode? node, string path)
    {
        foreach (var segment in path.Split('.'))
        {
            node = int.TryParse(segment, out var index) ? (node as JsonArray)?[index] : (node as JsonObject)?[segment];
        }

        return node?.ToJsonString();
    }

    [Fact]
    public void Plan_CreatesAFreshModel_AndAddsNothingToIt()
    {
        var plan = Plan(Manifest().ToJsonString());

        Assert.All(plan, step => Assert.Equal(HealthModelBuildAction.Created, step.Action));
        Assert.Equal(
            [(HealthModelResourceType.HealthModel, 1), (HealthModelResourceType.AuthenticationSettings, 1), (HealthModelResourceType.Entities, 27), (HealthModelResourceType.Relationships, 26)],
            plan.GroupBy(step => step.Type).Select(group => (group.Key, group.Count())));
        Assert.All(plan.Where(step => step.Type == HealthModelResourceType.Entities), step => Assert.Null(ToJson(step.Data!)["properties"]!["canvasPosition"]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Plan_FindsNothingToDo_WhenTheLiveModelAlreadyMatches(bool positions)
    {
        var plan = Plan(Manifest(positions).ToJsonString(), LiveModel());

        Assert.Equal(1 + 27 + 26, plan.Count);
        Assert.All(plan, step => Assert.Equal(HealthModelBuildAction.Unchanged, step.Action));
    }

    [Theory]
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
        Assert.Equal((name, HealthModelBuildAction.Updated, expected), (step.Name, step.Action, At(ToJson(step.Data!), path)));
    }

    [Fact]
    public void Plan_RefusesSdkTypeErrors()
    {
        var failure = Assert.Throws<ArgumentException>(
            () => Plan(
                """{"entities":[{"name":"hm-test-flow-1","properties":{"displayName":5}}]}""",
                LiveModel()));

        Assert.StartsWith("The --manifest value is invalid.", failure.Message, StringComparison.Ordinal);
        Assert.Contains("entities/hm-test-flow-1 is not a valid object", failure.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"entities":[{"name":"api","properties":{"displayName":"API"}}]}""", false, null, "Health model 'hm-test' does not exist")]
    [InlineData("""{"delete":{"entities":["checkout"]}}""", false, null, "Health model 'hm-test' does not exist")]
    [InlineData("""{}""", false, null, "To create the health model, set --location.")]
    [InlineData("""{"delete":{"entities":["checkout"]}}""", false, Location, "thus it has no resources to delete")]
    [InlineData("""{}""", true, "westeurope", "Health model 'hm-test' is in swedencentral, not in westeurope.")]
    public void Plan_RefusesAModelThatDoesNotExistOrIsElsewhere(string manifest, bool live, string? location, string expected)
    {
        var failure = Assert.Throws<ArgumentException>(() => Plan(manifest, live ? LiveModel() : null, location));

        Assert.Contains(expected, failure.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"entities":[{"name":"api"}]}""", 2)]
    [InlineData("""{}""", 1)]
    public void Plan_CreatesTheModel_WithTheLocationAndASystemAssignedIdentity(string manifest, int steps)
    {
        var plan = Plan(manifest);

        Assert.Equal(steps, plan.Count);
        var model = ToJson(plan[0].Data!);
        Assert.Equal((HealthModelResourceType.HealthModel, HealthModelBuildAction.Created, Location, "SystemAssigned"), (plan[0].Type, plan[0].Action, model["location"]!.GetValue<string>(), model["identity"]!["type"]!.GetValue<string>()));
    }

    [Theory]
    [InlineData("""{"entities":[{"name":"hm-test-resource-1","properties":{"DisplayName":"UI"}}]}""", "entities/hm-test-resource-1: CloudHealth API 2026-11-01 does not support 'properties.DisplayName'. Property names are case-sensitive.")]
    [InlineData("""{"entities":[{"name":"hm-test-resource-1","properties":{"purpose":null}}]}""", "does not support 'properties.purpose'")]
    [InlineData("""{"entities":[{"name":"hm-test-resource-1","tags":{"env":"test"}}]}""", "does not support 'tags'")]
    [InlineData("""{"relationships":[{"name":"new-link"}]}""", "relationships/new-link: CloudHealth API 2026-11-01 requires 'properties.childEntityName', 'properties.parentEntityName'. Add a value to the manifest.")]
    [InlineData("""{"relationships":[{"name":"new-link","properties":{"parentEntityName":"hm-test"}}]}""", "relationships/new-link: CloudHealth API 2026-11-01 requires 'properties.childEntityName'. Add a value to the manifest.")]
    [InlineData("""{"relationships":[{"name":"link-hm-test-resource-1","properties":{"childEntityName":null}}]}""", "requires 'properties.childEntityName'")]
    [InlineData("""{"entities":[{"name":"new","properties":{"canvasPosition":{}}}]}""", "requires 'properties.canvasPosition.x', 'properties.canvasPosition.y'")]
    [InlineData("""{"signalDefinitions":[{"name":"new"}]}""", "signalDefinitions/new: CloudHealth API 2026-11-01 requires 'properties.evaluationRules', 'properties.signalKind'. Add a value to the manifest.")]
    [InlineData("""{"signalDefinitions":[{"name":"new","properties":{"queryText":"up"}}]}""", "requires 'properties.evaluationRules', 'properties.signalKind'")]
    public void Plan_RefusesAnUnknownPropertyOrAMissingRequiredOne(string manifest, string expected)
    {
        var failure = Assert.Throws<ArgumentException>(() => Plan(manifest, LiveModel()));

        Assert.Contains(expected, failure.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"entities":[{"name":"c1","properties":{"displayName":"Short name"}}]}""", "Created:entities/c1")]
    [InlineData("""{"relationships":[{"name":"new-link","properties":{"parentEntityName":"hm-test-flow-1","childEntityName":"ghost"}}]}""", "Created:relationships/new-link")]
    [InlineData("""{"delete":{"authenticationSettings":["auth-system"]}}""", "Deleted:authenticationSettings/auth-system")]
    public void Plan_LeavesTheApisRulesToTheApi(string manifest, string expected)
    {
        var plan = Plan(manifest, LiveModel());

        Assert.Equal(expected, string.Join(',', plan.Where(step => step.Action != HealthModelBuildAction.Unchanged).Select(step => $"{step.Action}:{Key(step.Type, step.Name)}")));
    }

    [Fact]
    public void Plan_AcceptsAResourceAsTheServiceReturnsIt()
    {
        var live = LiveModel();
        var entityKey = Key(HealthModelResourceType.Entities, EntityName("resource-1"));
        var entity = ToJson(live[entityKey], ModelReaderWriterOptions.Json);
        entity["type"] = "Microsoft.CloudHealth/healthmodels/entities";
        entity["systemData"] = new JsonObject { ["createdBy"] = "someone" };
        entity["properties"]!["signalGroups"]!["azureResource"]!["signals"]![0]!["status"] = new JsonObject { ["healthState"] = "Healthy", ["value"] = 1 };

        var plan = Plan(new JsonObject { ["entities"] = new JsonArray(entity) }.ToJsonString(), live);

        Assert.Equal(HealthModelBuildAction.Unchanged, Assert.Single(plan).Action);
    }

    [Theory]
    [InlineData("""{"delete":{"relationships":["link-hm-test-resource-1","never-there"]}}""", "relationships/link-hm-test-resource-1", "relationships/never-there")]
    [InlineData("""{"delete":{"entities":["hm-test-resource-1"]}}""", "entities/hm-test-resource-1", "")]
    [InlineData("""{"delete":{"signalDefinitions":["gone"],"authenticationSettings":["auth-system"],"discoveryRules":["nope"]}}""", "authenticationSettings/auth-system", "discoveryRules/nope,signalDefinitions/gone")]
    public void Plan_DeletesWhatIsLive_AndFindsNothingToDoForWhatIsGone(string manifest, string deleted, string unchanged)
    {
        var plan = Plan(manifest, LiveModel());

        Assert.Equal(deleted, string.Join(',', Labels(plan, HealthModelBuildAction.Deleted)));
        Assert.Equal(unchanged, string.Join(',', Labels(plan, HealthModelBuildAction.Unchanged)));
        Assert.All(plan.Where(step => step.Action == HealthModelBuildAction.Deleted), step => Assert.Null(step.Data));
    }
}
