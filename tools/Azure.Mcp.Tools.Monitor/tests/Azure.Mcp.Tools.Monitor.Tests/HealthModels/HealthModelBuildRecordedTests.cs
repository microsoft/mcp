// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Mcp.Tests;
using Microsoft.Mcp.Tests.Client;
using Microsoft.Mcp.Tests.Client.Helpers;
using Microsoft.Mcp.Tests.Generated.Models;
using Xunit;

namespace Azure.Mcp.Tools.Monitor.Tests.HealthModels;

// The build makes its own health model, <base>-hm-build, and leaves it complete. It borrows the storage account and the
// identity of test-resources.healthmodels.module.bicep: the identity may read the resource group, so a signal on the
// storage account can be evaluated.
public sealed class HealthModelBuildRecordedTests(ITestOutputHelper output, TestProxyFixture fixture, LiveServerFixture liveServerFixture)
    : RecordedCommandTestsBase(output, fixture, liveServerFixture)
{
    private const string Threshold = "/properties/signalGroups/azureResource/signals/transactions/evaluationRules/unhealthyRule/threshold";

    private static readonly string[] s_sanitizedHeaders =
    [
        "x-ms-correlation-request-id",
        "x-ms-operation-identifier",
        "x-ms-routing-request-id",
        "x-ms-served-by",
        "X-MSEdge-Ref"
    ];

    private string _model = string.Empty;

    // The default AZSDK3493 replaces every $..name with "Sanitized". A build tells its objects apart by name.
    public override List<string> DisabledDefaultSanitizers =>
        [.. base.DisabledDefaultSanitizers, "AZSDK3493"];

    private List<GeneralRegexSanitizer>? _generalRegexSanitizers;

    public override List<GeneralRegexSanitizer> GeneralRegexSanitizers =>
        _generalRegexSanitizers ??=
        [
            .. base.GeneralRegexSanitizers,
            new(new GeneralRegexSanitizerBody
            {
                Regex = @"ResourceHealth-[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}",
                Value = "ResourceHealth-Sanitized"
            }),
            new(new GeneralRegexSanitizerBody
            {
                Regex = Regex.Escape(Settings.ResourceGroupName),
                Value = "Sanitized"
            })
        ];

    public override List<UriRegexSanitizer> UriRegexSanitizers { get; } =
    [
        new(new UriRegexSanitizerBody
        {
            Regex = "resource[Gg]roups/([^?\\/]+)",
            Value = "Sanitized",
            GroupForReplace = "1"
        })
    ];

    public override List<BodyKeySanitizer> BodyKeySanitizers =>
    [
        .. base.BodyKeySanitizers,
        new BodyKeySanitizer(new BodyKeySanitizerBody("$..resourceGroup")),
        new BodyKeySanitizer(new BodyKeySanitizerBody("$..Owners")),
        new BodyKeySanitizer(new BodyKeySanitizerBody("$..id")
        {
            Regex = "resource[Gg]roups/([^?\\/]+)",
            Value = "Sanitized",
            GroupForReplace = "1"
        })
    ];

    public override List<HeaderRegexSanitizer> HeaderRegexSanitizers =>
    [
        .. base.HeaderRegexSanitizers,
        .. s_sanitizedHeaders.Select(h => new HeaderRegexSanitizer(new HeaderRegexSanitizerBody(h)))
    ];

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        _model = $"{Settings.ResourceBaseName}-hm-build";
    }

    // The whole life of a model through the tool: build it, find nothing left to do, change one value of one signal by a patch,
    // delete an entity (which needs a reviewed plan and takes its relationship along), and put everything back.
    [Fact]
    public async Task Should_Build_Change_And_Restore_A_HealthModel()
    {
        var manifest = Manifest();

        var built = await BuildAsync(manifest, ("mode", "Apply"));
        Assert.Equal((200, "Applied"), (Status(built), Outcome(built)));

        var settled = await BuildAsync(manifest);
        Assert.Equal(("Previewed", 0, 9), (Outcome(settled), Changing(settled), Count(settled, "Unchanged")));

        var patch = new JsonObject
        {
            ["patches"] = new JsonArray(new JsonObject { ["kind"] = "entities", ["names"] = new JsonArray("storage"), ["set"] = new JsonObject { [Threshold] = 2000000 } }),
        }.ToJsonString();
        var patched = await BuildAsync(patch, ("mode", "Apply"));
        Assert.Equal((200, "Applied", 1), (Status(patched), Outcome(patched), Count(patched, "Update")));

        // Against the manifest, the model now differs in exactly that value.
        var drifted = await BuildAsync(manifest);
        var update = Assert.Single(Items(drifted).EnumerateArray());
        Assert.Equal(("entities", "Update", "storage"), (update.GetProperty("kind").GetString(), update.GetProperty("action").GetString(), update.GetProperty("names")[0].GetString()));
        var change = Assert.Single(update.GetProperty("changes").EnumerateArray());
        Assert.Equal(
            ("properties.signalGroups.azureResource.signals[transactions].evaluationRules.unhealthyRule.threshold", 2000000, 1000000),
            (change.GetProperty("path").GetString(), change.GetProperty("before").GetInt32(), change.GetProperty("after").GetInt32()));

        // The model's own tags: one added, then removed again with null.
        var tagged = await BuildAsync("""{"healthModel":{"tags":{"purpose":"build-test"}}}""", ("mode", "Apply"));
        Assert.Equal((200, "Applied", 1), (Status(tagged), Outcome(tagged), Count(tagged, "Update")));
        var untagged = await BuildAsync("""{"healthModel":{"tags":{"purpose":null}}}""", ("mode", "Apply"));
        Assert.Equal((200, "Applied", 1), (Status(untagged), Outcome(untagged), Count(untagged, "Update")));

        // Taking a signal off an entity is high risk, though it is an update.
        var unhook = new JsonObject
        {
            ["patches"] = new JsonArray(new JsonObject { ["kind"] = "entities", ["names"] = new JsonArray("storage"), ["remove"] = new JsonArray(Threshold[..Threshold.IndexOf("/evaluationRules", StringComparison.Ordinal)]) }),
        }.ToJsonString();
        var unhookRefused = await BuildAsync(unhook, ("mode", "Apply"));
        Assert.Equal((409, "PlanRequired", 1), (Status(unhookRefused), Outcome(unhookRefused), Count(unhookRefused, "Update")));
        Assert.Equal("High", Assert.Single(Items(unhookRefused).EnumerateArray()).GetProperty("risk").GetString());
        var unhooked = await BuildAsync(unhook, ("mode", "Apply"), ("expected-plan", Results(unhookRefused).GetProperty("planId").GetString()!));
        Assert.Equal((200, "Applied"), (Status(unhooked), Outcome(unhooked)));
        Assert.Equal(0, Changing(await BuildAsync(unhook)));

        // Deleting an entity is high risk: it is not applied without the ID of a plan, nor with the ID of another plan.
        const string Delete = """{"delete":{"entities":["audit"]}}""";
        var unreviewed = await BuildAsync(Delete, ("mode", "Apply"));
        Assert.Equal((409, "PlanRequired", 2), (Status(unreviewed), Outcome(unreviewed), Count(unreviewed, "Delete")));
        Assert.Contains(Items(unreviewed).EnumerateArray(), item => item.GetProperty("kind").GetString() == "entities" && item.GetProperty("risk").GetString() == "High");
        Assert.Contains(Items(unreviewed).EnumerateArray(), item => item.GetProperty("kind").GetString() == "relationships" && item.GetProperty("names")[0].GetString() == "checkout-audit");

        var stale = await BuildAsync(Delete, ("mode", "Apply"), ("expected-plan", "0000000000000000"));
        Assert.Equal((409, "PlanChanged"), (Status(stale), Outcome(stale)));

        var deleted = await BuildAsync(Delete, ("mode", "Apply"), ("expected-plan", Results(unreviewed).GetProperty("planId").GetString()!));
        Assert.Equal((200, "Applied", 2), (Status(deleted), Outcome(deleted), Count(deleted, "Delete")));

        // Asking again for what is gone changes nothing.
        var gone = await BuildAsync(Delete);
        Assert.Equal((0, 1), (Changing(gone), Count(gone, "Unchanged")));

        var restored = await BuildAsync(manifest, ("mode", "Apply"));
        Assert.Equal((200, "Applied", 2, 1), (Status(restored), Outcome(restored), Count(restored, "Create"), Count(restored, "Update")));

        // With output Full every object is listed with its body, as the API shapes it.
        var final = await BuildAsync(manifest, ("output", "Full"));
        Assert.Equal((0, 9), (Changing(final), Count(final, "Unchanged")));
        Assert.Equal(9, Items(final).GetArrayLength());
        var storage = Items(final).EnumerateArray().Single(item => item.GetProperty("names")[0].GetString() == "storage").GetProperty("resource");
        Assert.Equal(1000000, storage.GetProperty("properties").GetProperty("signalGroups").GetProperty("azureResource").GetProperty("signals")[0]
            .GetProperty("evaluationRules").GetProperty("unhealthyRule").GetProperty("threshold").GetInt32());
    }

    // A graph of thirteen entities with none of them placed, one of them under two parents. The layout gives every entity its
    // own place below its parents, one patch changes four entities, and an entity moves to another parent in one apply.
    [Fact]
    public async Task Should_Lay_Out_Patch_And_Rewire_A_Graph()
    {
        var model = $"{Settings.ResourceBaseName}-hm-build-graph";
        string[] resources = ["res-1", "res-2", "res-3", "res-4"];
        (string Parent, string Child)[] edges =
        [
            (model, "flow-1"), (model, "flow-2"), ("flow-1", "comp-1"), ("flow-1", "comp-2"), ("flow-2", "comp-3"), ("flow-2", "comp-4"), ("flow-1", "events"), ("flow-2", "events"),
            ("comp-1", "res-1"), ("comp-2", "res-2"), ("comp-3", "res-3"), ("comp-4", "res-4"), ("events", "audit"),
        ];
        var entities = new JsonArray();
        foreach (var name in edges.Select(edge => edge.Child).Prepend(model).Distinct())
        {
            var entity = new JsonObject { ["name"] = name, ["properties"] = new JsonObject { ["displayName"] = name == model ? "Graph" : name.ToUpperInvariant() } };
            if (resources.Contains(name))
            {
                entity["properties"]!["signalGroups"] = StorageSignals(1000000);
            }

            entities.Add((JsonNode)entity);
        }

        var canonical = new JsonObject
        {
            ["healthModel"] = Model(),
            ["authenticationSettings"] = new JsonArray(Authentication()),
            ["entities"] = entities,
            ["relationships"] = new JsonArray([.. edges.Select(edge => (JsonNode)Relationship($"{(edge.Parent == model ? "root" : edge.Parent)}-{edge.Child}", edge.Parent, edge.Child))]),
            ["delete"] = new JsonObject { ["relationships"] = new JsonArray("moved-res-1") },
        }.ToJsonString();

        var built = await BuildInAsync(model, canonical, ("mode", "Apply"));
        Assert.Equal((200, "Applied"), (Status(built), Outcome(built)));

        var settled = await BuildInAsync(model, canonical, ("output", "Full"));
        Assert.Equal((0, 1 + 1 + 13 + 13 + 1), (Changing(settled), Count(settled, "Unchanged")));
        var places = Items(settled).EnumerateArray()
            .Where(item => item.GetProperty("kind").GetString() == "entities")
            .ToDictionary(
                item => item.GetProperty("names")[0].GetString()!,
                item => item.GetProperty("resource").GetProperty("properties").GetProperty("canvasPosition") is var spot ? (X: spot.GetProperty("x").GetDouble(), Y: spot.GetProperty("y").GetDouble()) : default);
        Assert.Equal(13, places.Values.Distinct().Count());
        Assert.All(edges, edge => Assert.True(places[edge.Parent].Y < places[edge.Child].Y, $"{edge.Parent} is not above {edge.Child}"));

        // One patch, four entities, one item in the result.
        var patch = new JsonObject
        {
            ["patches"] = new JsonArray(new JsonObject { ["kind"] = "entities", ["names"] = new JsonArray([.. resources.Select(name => (JsonNode)name)]), ["set"] = new JsonObject { [Threshold] = 500000 } }),
        }.ToJsonString();
        var planned = await BuildInAsync(model, patch);
        Assert.Equal(4, Assert.Single(Items(planned).EnumerateArray()).GetProperty("names").GetArrayLength());
        var patched = await BuildInAsync(model, patch, ("mode", "Apply"));
        Assert.Equal((200, "Applied", 4), (Status(patched), Outcome(patched), Count(patched, "Update")));

        // res-1 moves from comp-1 to events. Relationship changes are low risk, so this needs no plan.
        var move = new JsonObject
        {
            ["relationships"] = new JsonArray(Relationship("moved-res-1", "events", "res-1")),
            ["delete"] = new JsonObject { ["relationships"] = new JsonArray("comp-1-res-1") },
        }.ToJsonString();
        var moved = await BuildInAsync(model, move, ("mode", "Apply"));
        Assert.Equal((200, "Applied", 1, 1), (Status(moved), Outcome(moved), Count(moved, "Create"), Count(moved, "Delete")));

        var restored = await BuildInAsync(model, canonical, ("mode", "Apply"));
        Assert.Equal((200, "Applied", 1, 4, 1), (Status(restored), Outcome(restored), Count(restored, "Create"), Count(restored, "Update"), Count(restored, "Delete")));
        Assert.Equal(0, Changing(await BuildInAsync(model, canonical)));
    }

    // A signal definition, and a whole model: both are created without a plan and deleted only with one. The model deleted
    // here is one this test made a moment before; it holds nothing.
    [Fact]
    public async Task Should_Delete_A_Signal_Definition_And_A_Model_Only_With_A_Plan()
    {
        Assert.Equal("Applied", Outcome(await BuildAsync(Manifest(), ("mode", "Apply"))));
        const string Definition = """
            {"signalDefinitions":[{"name":"storage-transactions","properties":{"signalKind":"AzureResourceMetric","displayName":"Storage transactions",
            "metricNamespace":"Microsoft.Storage/storageAccounts","metricName":"Transactions","aggregationType":"Total","timeGrain":"PT5M","refreshInterval":"PT5M",
            "evaluationRules":{"unhealthyRule":{"operator":"GreaterThan","threshold":1000000}}}}]}
            """;
        var defined = await BuildAsync(Definition, ("mode", "Apply"));
        Assert.Equal((200, "Applied"), (Status(defined), Outcome(defined)));
        Assert.Equal((0, 1), (Changing(await BuildAsync(Definition)), Count(await BuildAsync(Definition), "Unchanged")));
        await DeleteWithPlanAsync(_model, """{"delete":{"signalDefinitions":["storage-transactions"]}}""");

        var temporary = $"{Settings.ResourceBaseName}-hm-build-tmp";
        var created = await BuildInAsync(temporary, """{"healthModel":{"location":"swedencentral"}}""", ("mode", "Apply"));
        Assert.Equal((200, "Applied"), (Status(created), Outcome(created)));
        await DeleteWithPlanAsync(temporary, """{"delete":{"healthModel":true}}""");
    }

    // A high-risk delete: refused without a plan, applied with the plan it was refused for, and nothing to do after.
    private async Task DeleteWithPlanAsync(string model, string manifest)
    {
        var refused = await BuildInAsync(model, manifest, ("mode", "Apply"));
        Assert.Equal((409, "PlanRequired", 1), (Status(refused), Outcome(refused), Count(refused, "Delete")));

        var deleted = await BuildInAsync(model, manifest, ("mode", "Apply"), ("expected-plan", Results(refused).GetProperty("planId").GetString()!));
        Assert.Equal((200, "Applied", 1), (Status(deleted), Outcome(deleted), Count(deleted, "Delete")));

        var again = await BuildInAsync(model, manifest);
        Assert.Equal((0, 1), (Changing(again), Count(again, "Unchanged")));
    }

    // What the API cannot store, and what is not there to patch, is refused by name, and nothing is written.
    [Theory]
    [InlineData("""{"entities":[{"name":"checkout","properties":{"purpose":"Take payment"}}]}""", "has no properties.purpose")]
    [InlineData("""{"healthModel":{"description":"Shop availability"}}""", "has no description")]
    [InlineData("""{"patches":[{"kind":"entities","names":["nobody"],"set":{"/properties/displayName":"Nobody"}}]}""", "entities/nobody does not exist")]
    public async Task Should_Refuse_What_Cannot_Be_Planned(string manifest, string expected)
    {
        var refused = await BuildAsync(manifest, ("mode", "Apply"));

        Assert.Equal(400, Status(refused));
        Assert.Contains(expected, refused.GetProperty("message").GetString(), StringComparison.Ordinal);
    }

    // A name the API does not accept is not checked by the build. The API refuses it, and its own words come back on the item.
    [Fact]
    public async Task Should_Return_The_Apis_Own_Error_When_It_Refuses_An_Object()
    {
        Assert.Equal("Applied", Outcome(await BuildAsync(Manifest(), ("mode", "Apply"))));

        var refused = await BuildAsync("""{"entities":[{"name":"c1","properties":{"displayName":"Name too short for the API"}}]}""", ("mode", "Apply"));

        Assert.Equal((400, "Failed", 1), (Status(refused), Outcome(refused), Count(refused, "Failed")));
        var failed = Assert.Single(Items(refused).EnumerateArray());
        Assert.Contains("HTTP 400", failed.GetProperty("error").GetString(), StringComparison.Ordinal);
        Assert.Contains("does not match pattern", failed.GetProperty("error").GetString(), StringComparison.Ordinal);
        Assert.Contains("azure-rest-api-specs", refused.GetProperty("message").GetString(), StringComparison.Ordinal);
    }

    private string Scope => $"/subscriptions/{Settings.SubscriptionId}/resourceGroups/{Settings.ResourceGroupName}/providers";

    private string Identity => $"{Scope}/Microsoft.ManagedIdentity/userAssignedIdentities/{Settings.ResourceBaseName}-hm-id";

    // A model that runs as the identity of the fixtures and carries no tag named purpose.
    private JsonObject Model() => new()
    {
        ["location"] = "swedencentral",
        ["identity"] = new JsonObject { ["type"] = "UserAssigned", ["userAssignedIdentities"] = new JsonObject { [Identity] = new JsonObject() } },
        ["tags"] = new JsonObject { ["purpose"] = null },
    };

    private JsonObject Authentication() => new()
    {
        ["name"] = "default",
        ["properties"] = new JsonObject { ["authenticationKind"] = "ManagedIdentity", ["displayName"] = "Health model managed identity", ["managedIdentityName"] = Identity },
    };

    // One metric signal, named transactions, on the storage account of the fixtures.
    private JsonObject StorageSignals(int threshold) => new()
    {
        ["azureResource"] = new JsonObject
        {
            ["authenticationSetting"] = "default",
            ["azureResourceId"] = $"{Scope}/Microsoft.Storage/storageAccounts/{Settings.ResourceBaseName.ToLowerInvariant()}hm",
            ["signals"] = new JsonArray(new JsonObject
            {
                ["signalKind"] = "AzureResourceMetric",
                ["name"] = "transactions",
                ["displayName"] = "Transactions",
                ["metricNamespace"] = "Microsoft.Storage/storageAccounts",
                ["metricName"] = "Transactions",
                ["aggregationType"] = "Total",
                ["timeGrain"] = "PT5M",
                ["refreshInterval"] = "PT5M",
                ["evaluationRules"] = new JsonObject { ["unhealthyRule"] = new JsonObject { ["operator"] = "GreaterThan", ["threshold"] = threshold } },
            }),
        },
    };

    private static JsonObject Relationship(string name, string parent, string child) =>
        new() { ["name"] = name, ["properties"] = new JsonObject { ["parentEntityName"] = parent, ["childEntityName"] = child } };

    private string Manifest()
    {
        JsonObject Entity(string name, string displayName) => new() { ["name"] = name, ["properties"] = new JsonObject { ["displayName"] = displayName } };
        var storage = Entity("storage", "Order storage");
        storage["properties"]!["signalGroups"] = StorageSignals(1000000);
        return new JsonObject
        {
            ["healthModel"] = Model(),
            ["authenticationSettings"] = new JsonArray(Authentication()),
            ["entities"] = new JsonArray(Entity(_model, "Shop"), Entity("checkout", "Checkout"), storage, Entity("audit", "Audit trail")),
            ["relationships"] = new JsonArray(
                Relationship("shop-checkout", _model, "checkout"),
                Relationship("checkout-storage", "checkout", "storage"),
                Relationship("checkout-audit", "checkout", "audit")),
        }.ToJsonString();
    }

    // The whole response of one build: status, message and results.
    private Task<JsonElement> BuildAsync(string manifest, params (string Name, object Value)[] options) => BuildInAsync(_model, manifest, options);

    private async Task<JsonElement> BuildInAsync(string model, string manifest, params (string Name, object Value)[] options)
    {
        var arguments = new Dictionary<string, object?>
        {
            { "subscription", Settings.SubscriptionId },
            { "resource-group", Settings.ResourceGroupName },
            { "health-model", model },
            { "manifest", manifest },
        };
        foreach (var (name, value) in options)
        {
            arguments[name] = value;
        }

        return (await CallToolAsync("monitor_healthmodels_build", arguments, null, root => root))!.Value;
    }

    private static int Status(JsonElement response) => response.GetProperty("status").GetInt32();

    private static JsonElement Results(JsonElement response) => response.GetProperty("results");

    private static string? Outcome(JsonElement response) => Results(response).GetProperty("outcome").GetString();

    private static JsonElement Items(JsonElement response) => Results(response).GetProperty("items");

    private static int Count(JsonElement response, string action) =>
        Results(response).GetProperty("counts").TryGetProperty(action, out var sections) ? sections.EnumerateObject().Sum(section => section.Value.GetInt32()) : 0;

    private static int Changing(JsonElement response) => Count(response, "Create") + Count(response, "Update") + Count(response, "Delete");
}
