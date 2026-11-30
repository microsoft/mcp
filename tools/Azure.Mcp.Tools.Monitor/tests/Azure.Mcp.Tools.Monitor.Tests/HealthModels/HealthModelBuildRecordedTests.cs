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
        // Root only: the subscription's display name. The displayName of an entity sits under properties and is compared by the build, so it stays.
        new BodyKeySanitizer(new BodyKeySanitizerBody("$.displayName")),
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

    // The whole life of a model through the tool: build it, find nothing left to do, change one value of one signal, add and remove
    // a tag, take a signal off an entity, delete an entity (the API takes its relationship along), and put everything back.
    [Fact]
    public async Task Should_Build_Change_And_Restore_A_HealthModel()
    {
        var manifest = Manifest();

        // The model may be left complete by an earlier run, so what is created, and what is not, is not asserted here.
        var built = await BuildAsync(manifest);
        Assert.Equal((200, 9, 0), (Status(built), Succeeded(built).GetArrayLength(), Errors(built).GetArrayLength()));

        var settled = await BuildAsync(manifest);
        Assert.Equal((200, 9), (Status(settled), Count(settled, "Unchanged")));

        // An array replaces the live one, so the signal goes in whole, and only the value that changed is a change.
        var changed = await BuildAsync(StorageEntity(2000000));
        Assert.Equal((200, "storage"), (Status(changed), Names(changed, "Updated")));

        // Against the manifest, the model now differs in exactly that value.
        var drifted = await BuildAsync(manifest);
        Assert.Equal(("storage", 8), (Names(drifted, "Updated"), Count(drifted, "Unchanged")));

        // The model's own tags: one added, then removed again with null.
        var tagged = await BuildAsync("""{"healthModel":{"tags":{"purpose":"build-test"}}}""");
        Assert.Equal(_model, Names(tagged, "Updated"));
        var untagged = await BuildAsync("""{"healthModel":{"tags":{"purpose":null}}}""");
        Assert.Equal(_model, Names(untagged, "Updated"));

        // A signal is taken off an entity by sending the entity's signals without it: the PUT replaces what was there.
        const string unhook = """{"entities":[{"name":"storage","properties":{"signalGroups":{"azureResource":{"signals":[]}}}}]}""";
        Assert.Equal("storage", Names(await BuildAsync(unhook), "Updated"));
        Assert.Equal("storage", Names(await BuildAsync(unhook), "Unchanged"));
        Assert.Equal("storage", Names(await BuildAsync(manifest), "Updated"));

        // Deleting an entity takes its relationship along, and what is already gone is done.
        const string delete = """{"delete":{"entities":["audit"]}}""";
        var deleted = await BuildAsync(delete);
        Assert.Equal((200, "audit"), (Status(deleted), Names(deleted, "Deleted")));
        Assert.Equal("audit", Names(await BuildAsync(delete), "Unchanged"));
        Assert.Equal("checkout-audit", Names(await BuildAsync("""{"delete":{"relationships":["checkout-audit"]}}"""), "Unchanged"));

        var restored = await BuildAsync(manifest);
        Assert.Equal((200, "audit,checkout-audit", 7), (Status(restored), Names(restored, "Created"), Count(restored, "Unchanged")));
    }

    // A graph of thirteen entities, one of them under two parents, built without a position for any of them. An entity moves to
    // another parent in one run: the new relationship is written, then the old one deleted.
    [Fact]
    public async Task Should_Build_And_Rewire_A_Graph()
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

        var built = await BuildInAsync(model, canonical);
        Assert.Equal((200, 0), (Status(built), Errors(built).GetArrayLength()));
        var settled = await BuildInAsync(model, canonical);
        Assert.Equal((200, 1 + 1 + 13 + 13 + 1), (Status(settled), Count(settled, "Unchanged")));

        // One manifest, four entities changed.
        var changed = new JsonObject
        {
            ["entities"] = new JsonArray([.. resources.Select(name => (JsonNode)new JsonObject { ["name"] = name, ["properties"] = new JsonObject { ["signalGroups"] = StorageSignals(500000) } })]),
        }.ToJsonString();
        var updated = await BuildInAsync(model, changed);
        Assert.Equal((200, 4), (Status(updated), Count(updated, "Updated")));

        // res-1 moves from comp-1 to events.
        var move = new JsonObject
        {
            ["relationships"] = new JsonArray(Relationship("moved-res-1", "events", "res-1")),
            ["delete"] = new JsonObject { ["relationships"] = new JsonArray("comp-1-res-1") },
        }.ToJsonString();
        var moved = await BuildInAsync(model, move);
        Assert.Equal((200, 1, 1), (Status(moved), Count(moved, "Created"), Count(moved, "Deleted")));

        var restored = await BuildInAsync(model, canonical);
        Assert.Equal((200, 1, 4, 1), (Status(restored), Count(restored, "Created"), Count(restored, "Updated"), Count(restored, "Deleted")));
        Assert.Equal(0, Count(await BuildInAsync(model, canonical), "Created") + Count(await BuildInAsync(model, canonical), "Updated"));
    }

    // A signal definition is created and deleted by name, and deleting it again is done.
    [Fact]
    public async Task Should_Create_And_Delete_A_Signal_Definition()
    {
        Assert.Equal(0, Errors(await BuildAsync(Manifest())).GetArrayLength());
        const string Definition = """
            {"signalDefinitions":[{"name":"storage-transactions","properties":{"signalKind":"AzureResourceMetric","displayName":"Storage transactions",
            "metricNamespace":"Microsoft.Storage/storageAccounts","metricName":"Transactions","aggregationType":"Total","timeGrain":"PT5M","refreshInterval":"PT5M",
            "evaluationRules":{"unhealthyRule":{"operator":"GreaterThan","threshold":1000000}}}}]}
            """;
        const string Delete = """{"delete":{"signalDefinitions":["storage-transactions"]}}""";

        Assert.Equal("storage-transactions", Names(await BuildAsync(Definition), "Created"));
        Assert.Equal("storage-transactions", Names(await BuildAsync(Definition), "Unchanged"));
        Assert.Equal("storage-transactions", Names(await BuildAsync(Delete), "Deleted"));
        Assert.Equal("storage-transactions", Names(await BuildAsync(Delete), "Unchanged"));
    }

    // What the API cannot store is refused by name, and a model that is not there is told by name, before anything is written.
    [Theory]
    [InlineData("""{"entities":[{"name":"checkout","properties":{"purpose":"Take payment"}}]}""", "has no properties.purpose")]
    [InlineData("""{"healthModel":{"description":"Shop availability"}}""", "has no description")]
    public async Task Should_Refuse_What_Cannot_Be_Sent(string manifest, string expected)
    {
        var refused = await BuildAsync(manifest);

        Assert.Equal(400, Status(refused));
        Assert.Contains(expected, refused.GetProperty("message").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Should_Name_A_Model_That_Does_Not_Exist()
    {
        var refused = await BuildInAsync($"{Settings.ResourceBaseName}-hm-missing", """{"delete":{"entities":["checkout"]}}""");

        Assert.Equal(400, Status(refused));
        Assert.Contains($"Health model '{Settings.ResourceBaseName}-hm-missing' does not exist", refused.GetProperty("message").GetString(), StringComparison.Ordinal);
    }

    // A name the API does not accept is not checked by the build. The API refuses it and its own words come back for that resource.
    // The kinds after the entities are not tried, and the authentication setting before them is written.
    [Fact]
    public async Task Should_Return_The_Apis_Own_Error_And_Stop_The_Later_Kinds()
    {
        Assert.Equal(0, Errors(await BuildAsync(Manifest())).GetArrayLength());
        var second = Authentication();
        second["name"] = "second";
        var manifest = new JsonObject
        {
            ["authenticationSettings"] = new JsonArray(second),
            ["entities"] = new JsonArray(new JsonObject { ["name"] = "c1", ["properties"] = new JsonObject { ["displayName"] = "Name too short for the API" } }),
            ["relationships"] = new JsonArray(Relationship("shop-c1", _model, "c1")),
        }.ToJsonString();

        var partial = await BuildAsync(manifest);

        Assert.Equal((207, "second"), (Status(partial), Names(partial, "Created")));
        var errors = Errors(partial).EnumerateArray().ToDictionary(error => error.GetProperty("name").GetString()!, error => error.GetProperty("message").GetString()!);
        Assert.Contains("does not match pattern", errors["c1"], StringComparison.Ordinal);
        Assert.Equal("Skipped: it waits for the write of entities, which failed.", errors["shop-c1"]);
        Assert.Contains("azure-rest-api-specs", partial.GetProperty("message").GetString(), StringComparison.Ordinal);

        Assert.Equal("second", Names(await BuildAsync("""{"delete":{"authenticationSettings":["second"]}}"""), "Deleted"));

        var nothing = await BuildAsync("""{"entities":[{"name":"c1","properties":{"displayName":"Name too short for the API"}}]}""");
        Assert.Equal((400, 0), (Status(nothing), Succeeded(nothing).GetArrayLength()));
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
            // Not lowercased: the base name already is, and in playback the recording holds "Sanitizedhm".
            ["azureResourceId"] = $"{Scope}/Microsoft.Storage/storageAccounts/{Settings.ResourceBaseName}hm",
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

    // The entity storage with its signal at a threshold: the signals array goes in whole.
    private string StorageEntity(int threshold)
    {
        var storage = new JsonObject { ["name"] = "storage", ["properties"] = new JsonObject { ["signalGroups"] = StorageSignals(threshold) } };
        return new JsonObject { ["entities"] = new JsonArray(storage) }.ToJsonString();
    }

    // The whole response of one build: status, message and results.
    private Task<JsonElement> BuildAsync(string manifest) => BuildInAsync(_model, manifest);

    private async Task<JsonElement> BuildInAsync(string model, string manifest)
    {
        var arguments = new Dictionary<string, object?>
        {
            { "subscription", Settings.SubscriptionId },
            { "resource-group", Settings.ResourceGroupName },
            { "health-model", model },
            { "manifest", manifest },
        };

        return (await CallToolAsync("monitor_healthmodels_build", arguments, null, root => root))!.Value;
    }

    private static int Status(JsonElement response) => response.GetProperty("status").GetInt32();

    private static JsonElement Succeeded(JsonElement response) => response.GetProperty("results").GetProperty("succeeded");

    private static JsonElement Errors(JsonElement response) => response.GetProperty("results").GetProperty("errors");

    private static int Count(JsonElement response, string action) => Succeeded(response).EnumerateArray().Count(item => item.GetProperty("action").GetString() == action);

    // The names of the resources an action covers, in name order, joined by commas.
    private static string Names(JsonElement response, string action) =>
        string.Join(',', Succeeded(response).EnumerateArray().Where(item => item.GetProperty("action").GetString() == action).Select(item => item.GetProperty("name").GetString()!).Order(StringComparer.Ordinal));
}
