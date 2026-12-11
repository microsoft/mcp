// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using Azure.Core;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tests.Helpers;
using Azure.Mcp.Tools.Monitor.Commands;
using Azure.Mcp.Tools.Monitor.Commands.HealthModels;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.Mcp.Tools.Monitor.Options.HealthModels;
using Azure.Mcp.Tools.Monitor.Services;
using Azure.ResourceManager;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;
using NSubstitute;
using Xunit;

namespace Azure.Mcp.Tools.Monitor.Tests.HealthModels;

public sealed class HealthModelBuildPublicApiTests
{
    private const string SubscriptionId = "11111111-1111-1111-1111-111111111111";
    private const string ResourceGroup = "rg";
    private const string ModelName = "hm";
    private const string ModelPath = $"/subscriptions/{SubscriptionId}/resourceGroups/{ResourceGroup}/providers/Microsoft.CloudHealth/healthmodels/{ModelName}";

    [Fact]
    public void BuildHealthModel_ResultKind_UsesOneEnumSchemaAndWireName()
    {
        string[] kinds = ["model", "authenticationSettings", "signalDefinitions", "entities", "discoveryRules", "relationships"];
        var schema = JsonSchemaExporter.GetJsonSchemaAsNode(MonitorJsonContext.Default.HealthModelBuildResult);
        var properties = schema["properties"]!.AsObject();

        foreach (var collection in new[] { "succeeded", "errors" })
        {
            var kindSchema = properties[collection]!["items"]!["properties"]!["kind"]!.AsObject();
            var enumNode = kindSchema["enum"];
            Assert.NotNull(enumNode);
            var values = enumNode.AsArray()
                .Select(value => value!.GetValue<string>());
            Assert.Equal(kinds, values);
        }

        var succeeded = kinds.Select(kind => new JsonObject
        {
            ["kind"] = kind,
            ["name"] = kind,
            ["action"] = "Created",
        });
        var errors = kinds.Select(kind => new JsonObject
        {
            ["kind"] = kind,
            ["name"] = kind,
            ["message"] = "Rejected.",
        });
        var input = new JsonObject
        {
            ["succeeded"] = new JsonArray([.. succeeded]),
            ["errors"] = new JsonArray([.. errors]),
        };
        var result = JsonSerializer.Deserialize(input.ToJsonString(), MonitorJsonContext.Default.HealthModelBuildResult)!;
        var output = JsonSerializer.SerializeToElement(result, MonitorJsonContext.Default.HealthModelBuildResult);

        Assert.Equal(kinds, output.GetProperty("succeeded").EnumerateArray().Select(item => item.GetProperty("kind").GetString()));
        Assert.Equal(kinds, output.GetProperty("errors").EnumerateArray().Select(item => item.GetProperty("kind").GetString()));
    }

    [Theory]
    [InlineData("canvasPosition")]
    [InlineData("icon")]
    [InlineData("alerts")]
    [InlineData("healthObjective")]
    public async Task BuildHealthModel_NewEntityWithNullOptionalProperty_CreatesEntityOmittingProperty(string propertyName)
    {
        using var harness = CreateHarness(SeedModel());
        var manifest = $$$"""{"entities":[{"name":"web","properties":{"displayName":"Web","{{{propertyName}}}":null}}]}""";

        var result = await harness.BuildAsync(manifest);

        Assert.Empty(result.Errors);
        Assert.Equal([new HealthModelBuildSuccess(HealthModelResourceType.Entities, "web", HealthModelBuildAction.Created)], result.Succeeded);
        var put = Assert.Single(harness.Requests(HttpMethod.Put));
        Assert.Equal(ChildPath("entities", "web"), put.Path, ignoreCase: true);
        var sentProperties = JsonNode.Parse(put.Body!)!["properties"]!.AsObject();
        Assert.Equal("Web", sentProperties["displayName"]!.GetValue<string>());
        Assert.False(sentProperties.ContainsKey(propertyName));
    }

    [Theory]
    [InlineData(HealthModelResourceType.Entities, "web", """{"entities":[{"name":"web","properties":{}}]}""")]
    [InlineData(HealthModelResourceType.Entities, "web", """{"entities":[{"name":"web","properties":{"canvasPosition":null}}]}""")]
    [InlineData(HealthModelResourceType.Entities, "web", """{"entities":[{"name":"web","properties":{"icon":null}}]}""")]
    [InlineData(HealthModelResourceType.Entities, "web", """{"entities":[{"name":"web","properties":{"alerts":null}}]}""")]
    [InlineData(HealthModelResourceType.Entities, "web", """{"entities":[{"name":"web","properties":{"healthObjective":null}}]}""")]
    [InlineData(HealthModelResourceType.Entities, "web", """{"entities":[{"name":"web","systemData":{"createdBy":null}}]}""")]
    [InlineData(HealthModelResourceType.AuthenticationSettings, "auth1", """{"authenticationSettings":[{"name":"auth1","properties":{"displayName":null}}]}""")]
    [InlineData(HealthModelResourceType.SignalDefinitions, "metric1", """{"signalDefinitions":[{"name":"metric1","properties":{"dimensionFilter":null}}]}""")]
    [InlineData(HealthModelResourceType.DiscoveryRules, "rule1", """{"discoveryRules":[{"name":"rule1","properties":{"displayName":null}}]}""")]
    [InlineData(HealthModelResourceType.Relationships, "rel1", """{"relationships":[{"name":"rel1","properties":{"displayName":null}}]}""")]
    [InlineData(HealthModelResourceType.Entities, "web", """{"entities":[{"name":"web","properties":{"signalGroups":{"azureResource":{"authenticationSetting":null}}}}]}""")]
    public async Task BuildHealthModel_ExistingResourceClearingAbsentOptionalProperty_ReturnsUnchangedWithoutPut(
        HealthModelResourceType expectedKind,
        string expectedName,
        string manifest)
    {
        using var harness = CreateHarness(SeedModelWithAllChildren());

        var result = await harness.BuildAsync(manifest);

        Assert.Empty(result.Errors);
        Assert.Equal([new HealthModelBuildSuccess(expectedKind, expectedName, HealthModelBuildAction.Unchanged)], result.Succeeded);
        Assert.Empty(harness.Requests(HttpMethod.Put));
    }

    [Fact]
    public async Task BuildHealthModel_ExistingEntityClearingPresentCanvasPosition_UpdatesAndOmitsProperty()
    {
        var live = SeedModel();
        live[ChildPath("entities", "web")] = ChildJson("entities", "web", """{"displayName":"Web","canvasPosition":{"x":100,"y":200},"provisioningState":"Succeeded"}""");
        using var harness = CreateHarness(live);

        var result = await harness.BuildAsync("""{"entities":[{"name":"web","properties":{"canvasPosition":null}}]}""");

        Assert.Empty(result.Errors);
        Assert.Equal([new HealthModelBuildSuccess(HealthModelResourceType.Entities, "web", HealthModelBuildAction.Updated)], result.Succeeded);
        var put = Assert.Single(harness.Requests(HttpMethod.Put));
        var sentProperties = JsonNode.Parse(put.Body!)!["properties"]!.AsObject();
        Assert.Equal("Web", sentProperties["displayName"]!.GetValue<string>());
        Assert.False(sentProperties.ContainsKey("canvasPosition"));
    }

    [Fact]
    public async Task BuildHealthModel_NullForARequiredValue_IsRefusedWithoutPut()
    {
        var live = SeedModel();
        live[ChildPath("entities", "web")] = ChildJson("entities", "web", """{"displayName":"Web","canvasPosition":{"x":100,"y":200},"provisioningState":"Succeeded"}""");
        using var harness = CreateHarness(live);

        var failure = await Assert.ThrowsAsync<ArgumentException>(() => harness.BuildAsync("""{"entities":[{"name":"web","properties":{"canvasPosition":{"x":null,"y":200},"icon":null}}]}"""));

        Assert.Contains("entities/web", failure.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Requests(HttpMethod.Put));
    }

    [Fact]
    public async Task BuildHealthModel_NewEntityWithNullOptionalPropertyInsideSignalArray_CreatesEntityOmittingProperty()
    {
        using var harness = CreateHarness(SeedModel());
        const string manifest = """{"entities":[{"name":"web","properties":{"displayName":"Web","signalGroups":{"azureResource":{"authenticationSetting":"auth1","azureResourceId":"/subscriptions/11111111-1111-1111-1111-111111111111/resourceGroups/rg/providers/Microsoft.App/containerApps/app","signals":[{"signalKind":"AzureResourceMetric","name":"cpu","metricNamespace":"Microsoft.App/containerApps","metricName":"CpuPercentage","timeGrain":"PT5M","aggregationType":"Average","dimensionFilter":null}]}}}}]}""";

        var result = await harness.BuildAsync(manifest);

        Assert.Empty(result.Errors);
        Assert.Equal([new HealthModelBuildSuccess(HealthModelResourceType.Entities, "web", HealthModelBuildAction.Created)], result.Succeeded);
        var signal = JsonNode.Parse(Assert.Single(harness.Requests(HttpMethod.Put)).Body!)!["properties"]!["signalGroups"]!["azureResource"]!["signals"]![0]!.AsObject();
        Assert.False(signal.ContainsKey("dimensionFilter"));
    }

    [Theory]
    [InlineData(false, """{"entities":[{"name":"web","properties":{"displayName":"Web","notARealProperty":"x"}}]}""", "'properties.notARealProperty'")]
    [InlineData(true, """{"entities":[{"name":"web","properties":{"displayName":"Web","notARealProperty":"x"}}]}""", "'properties.notARealProperty'")]
    [InlineData(false, """{"entities":[{"name":"web","properties":{"notARealProperty":null}}]}""", "'properties.notARealProperty'")]
    [InlineData(true, """{"entities":[{"name":"web","properties":{"notARealProperty":null}}]}""", "'properties.notARealProperty'")]
    [InlineData(true, """{"entities":[{"name":"web","properties":{"unknownOptional":null}}]}""", "'properties.unknownOptional'")]
    [InlineData(true, """{"entities":[{"name":"web","properties":{"DisplayName":"Web"}}]}""", "'properties.DisplayName'")]
    [InlineData(true, """{"entities":[{"name":"web","tags":{"env":"test"}}],"delete":{"relationships":["rel1"]}}""", "'tags'")]
    public async Task BuildHealthModel_UnknownProperty_IsRefusedBeforeAnyWrite(bool seedExisting, string manifest, string expected)
    {
        using var harness = CreateHarness(seedExisting ? SeedModelWithAllChildren() : SeedModel());

        var failure = await Assert.ThrowsAsync<ArgumentException>(() => harness.BuildAsync(manifest));

        Assert.Contains($"does not support {expected}", failure.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Requests(HttpMethod.Put));
        Assert.Empty(harness.Requests(HttpMethod.Delete));
    }

    [Fact]
    public async Task BuildHealthModel_MissingModelWithLocation_CreatesItWithASystemAssignedIdentity()
    {
        using var harness = CreateHarness();

        var result = await harness.BuildAsync("""{"entities":[{"name":"web","properties":{"displayName":"Web"}}]}""", "swedencentral");

        Assert.Empty(result.Errors);
        Assert.Equal([new HealthModelBuildSuccess(HealthModelResourceType.HealthModel, ModelName, HealthModelBuildAction.Created), new HealthModelBuildSuccess(HealthModelResourceType.Entities, "web", HealthModelBuildAction.Created)], result.Succeeded);
        var puts = harness.Requests(HttpMethod.Put);
        Assert.Equal([ModelPath, ChildPath("entities", "web")], puts.Select(put => put.Path), StringComparer.OrdinalIgnoreCase);
        var model = JsonNode.Parse(puts[0].Body!)!;
        Assert.Equal(("swedencentral", "SystemAssigned"), (model["location"]!.GetValue<string>(), model["identity"]!["type"]!.GetValue<string>()));
    }

    [Theory]
    [InlineData("""{"entities":[{"name":"web","properties":{"displayName":"Web","canvasPosition":null}}]}""", HttpStatusCode.OK, 1)]
    [InlineData("""{"entities":[{"name":"web","properties":{"displayName":"Web","notARealProperty":null}}]}""", HttpStatusCode.BadRequest, 0)]
    [InlineData("""{"entities":[{"name":"web","tags":{"env":"test"}}]}""", HttpStatusCode.BadRequest, 0)]
    public async Task CommandExecuteAsync_HandlesOptionalNullAndRefusesUnknownProperties(
        string manifest,
        HttpStatusCode expectedStatus,
        int expectedPuts)
    {
        using var harness = CreateHarness(SeedModel(tags: """{"owner":"andre"}"""));
        var options = new HealthModelBuildOptions
        {
            Subscription = SubscriptionId,
            ResourceGroup = ResourceGroup,
            HealthModel = ModelName,
            Manifest = manifest,
        };
        var validation = new ValidationResult();
        harness.Command.ValidateOptions(options, validation);
        Assert.True(validation.IsValid);

        var response = await harness.Command.ExecuteAsync(new CommandContext(), options, TestContext.Current.CancellationToken);

        Assert.True(expectedStatus == response.Status, response.Message);
        Assert.Equal(expectedPuts, harness.Requests(HttpMethod.Put).Count);
    }

    [Theory]
    [InlineData(HealthModelResourceType.Entities, "web", """{"entities":[{"name":"web","properties":{"tags":{"env":null}}}]}""", HealthModelBuildAction.Unchanged, 0)]
    [InlineData(HealthModelResourceType.Entities, "web", """{"entities":[{"name":"web","properties":{"tags":null}}]}""", HealthModelBuildAction.Updated, 1)]
    [InlineData(HealthModelResourceType.Relationships, "rel1", """{"relationships":[{"name":"rel1","properties":{"tags":{"env":null}}}]}""", HealthModelBuildAction.Unchanged, 0)]
    [InlineData(HealthModelResourceType.SignalDefinitions, "metric1", """{"signalDefinitions":[{"name":"metric1","properties":{"tags":{"env":null}}}]}""", HealthModelBuildAction.Unchanged, 0)]
    public async Task BuildHealthModel_SupportedTagLocationClearingAbsentTagKey_Succeeds(
        HealthModelResourceType expectedKind,
        string expectedName,
        string manifest,
        HealthModelBuildAction expectedAction,
        int expectedPuts)
    {
        using var harness = CreateHarness(SeedModelWithAllChildren());

        var result = await harness.BuildAsync(manifest);

        Assert.Empty(result.Errors);
        Assert.Equal([new HealthModelBuildSuccess(expectedKind, expectedName, expectedAction)], result.Succeeded);
        Assert.Equal(expectedPuts, harness.Requests(HttpMethod.Put).Count);
    }

    [Theory]
    [InlineData("""{"delete":{"entities":["web"],"Entities":["other"]}}""")]
    [InlineData("""{"delete":{"relationships":["rel1"],"RELATIONSHIPS":["rel2"]}}""")]
    public void CommandValidateOptions_CaseAliasedDuplicateDeleteSections_IsInvalid(string manifest)
    {
        using var harness = CreateHarness(SeedModelWithAllChildren());
        var options = new HealthModelBuildOptions
        {
            Subscription = SubscriptionId,
            ResourceGroup = ResourceGroup,
            HealthModel = ModelName,
            Manifest = manifest,
        };
        var validation = new ValidationResult();

        harness.Command.ValidateOptions(options, validation);

        Assert.False(validation.IsValid);
    }

    [Theory]
    [InlineData("""{"delete":{"entities":["web"],"Entities":["other"]}}""")]
    [InlineData("""{"delete":{"relationships":["rel1"],"RELATIONSHIPS":["rel2"]}}""")]
    public async Task BuildHealthModel_CaseAliasedDuplicateDeleteSections_ThrowsWithoutDelete(string manifest)
    {
        using var harness = CreateHarness(SeedModelWithAllChildren());

        var exception = await Record.ExceptionAsync(() => harness.BuildAsync(manifest));

        Assert.Empty(harness.Requests(HttpMethod.Delete));
        Assert.IsType<ArgumentException>(exception);
    }

    [Theory]
    [InlineData("""{"entities":[{"name":"new-entity","properties":{"displayName":"New","tags":{"env":"test"}}}]}""", ModelPath + "/entities/new-entity")]
    [InlineData("""{"relationships":[{"name":"new-rel","properties":{"parentEntityName":"hm","childEntityName":"web","tags":{"env":"test"}}}]}""", ModelPath + "/relationships/new-rel")]
    [InlineData("""{"signalDefinitions":[{"name":"new-sig","properties":{"signalKind":"PrometheusMetricsQuery","queryText":"up","evaluationRules":{"unhealthyRule":{"operator":"LessThan","threshold":1}},"tags":{"env":"test"}}}]}""", ModelPath + "/signaldefinitions/new-sig")]
    public async Task BuildHealthModel_SupportedTagLocation_AppliesTagsOnPut(string manifest, string expectedPutPath)
    {
        using var harness = CreateHarness(SeedModel());

        var result = await harness.BuildAsync(manifest);

        Assert.Empty(result.Errors);
        var put = Assert.Single(harness.Requests(HttpMethod.Put));
        Assert.Equal(expectedPutPath, put.Path, ignoreCase: true);
        var root = JsonNode.Parse(put.Body!)!.AsObject();
        var tags = root["properties"]!["tags"]!.AsObject();
        Assert.Equal("test", tags["env"]!.GetValue<string>());
    }

    // The schema check is linear in the number of values. Thus a large manifest does not use much CPU before Azure checks it.
    [Fact]
    public async Task CommandValidateOptions_FiftyThousandTagManifest_PassesCharacterLimit()
    {
        var manifest = $$$"""{"entities":[{"name":"web","properties":{"displayName":"Web","tags":{{{BuildTagObjectJson("t", 50_000, "\"v\"")}}}}}]}""";
        Assert.True(manifest.Length <= 1_000_000);
        using var harness = CreateHarness(SeedModel());
        var options = new HealthModelBuildOptions
        {
            Subscription = SubscriptionId,
            ResourceGroup = ResourceGroup,
            HealthModel = ModelName,
            Manifest = manifest,
        };
        var validation = new ValidationResult();

        harness.Command.ValidateOptions(options, validation);

        Assert.True(validation.IsValid);
        Assert.Empty(validation.Errors);
        Assert.Empty((await harness.BuildAsync(manifest)).Errors);
    }

    [Theory]
    [InlineData(HealthModelResourceType.Entities, false)]
    [InlineData(HealthModelResourceType.Entities, true)]
    [InlineData(HealthModelResourceType.DiscoveryRules, false)]
    [InlineData(HealthModelResourceType.DiscoveryRules, true)]
    public async Task BuildHealthModel_InspectOutputWithReadOnlyFields_IsAcceptedAndStrippedOnPut(HealthModelResourceType kind, bool seedExisting)
    {
        var entityResource = $$$$$"""{"id":"{{{{{ChildPath("entities", "web")}}}}}","name":"web","type":"Microsoft.CloudHealth/healthmodels/entities","systemData":{"lastModifiedBy":"user@contoso.com","lastModifiedByType":"User","lastModifiedAt":"2026-10-28T00:00:00Z"},"properties":{"provisioningState":"Succeeded","displayName":"Web","impact":"Standard","discoveredBy":"rule1","healthState":"Unhealthy","signalGroups":{"azureResource":{"authenticationSetting":"auth1","azureResourceId":"/subscriptions/{{{{{SubscriptionId}}}}}/resourceGroups/{{{{{ResourceGroup}}}}}/providers/Microsoft.Storage/storageAccounts/acct1","azureResourceKind":"Microsoft.Storage/storageAccounts","resourceHealth":{"enabled":"Enabled","signalName":"ResourceHealth-acct1","status":{"healthState":"Healthy","reportedAt":"2026-11-18T13:35:40Z","availabilityState":"Available","summary":"Healthy"}}},"external":{"signals":[{"signalKind":"External","name":"manual-check","status":{"healthState":"Unhealthy","reportedAt":"2026-11-18T13:37:06Z"}}]}},"signalAggregationGroups":[{"name":"g1","aggregationType":"WorstOf","members":["cpu"],"aggregatedHealthState":"Healthy","unresolvedMembers":["missing"]}]}}""";
        var ruleResource = $$$$$"""{"id":"{{{{{ChildPath("discoveryrules", "rule1")}}}}}","name":"rule1","type":"Microsoft.CloudHealth/healthmodels/discoveryrules","systemData":{"createdBy":"user@contoso.com","createdByType":"User","createdAt":"2026-10-27T22:26:24Z"},"properties":{"provisioningState":"Succeeded","displayName":"Rule 1","authenticationSetting":"auth1","discoverRelationships":"Enabled","addRecommendedSignals":"Enabled","specification":{"kind":"ResourceGraphQuery","resourceGraphQuery":"Resources"},"entityName":"discovered-root","error":{"message":"Partial failure","context":["sub-1"]}}}""";

        var (live, manifest, expectedName) = kind switch
        {
            HealthModelResourceType.Entities => (
                seedExisting
                    ? new Dictionary<string, string>(SeedModel(), StringComparer.OrdinalIgnoreCase) { [ChildPath("entities", "web")] = entityResource }
                    : SeedModel(),
                $$$"""{"entities":[{{{entityResource}}}]}""",
                "web"),
            _ => (
                seedExisting
                    ? new Dictionary<string, string>(SeedModel(), StringComparer.OrdinalIgnoreCase) { [ChildPath("discoveryrules", "rule1")] = ruleResource }
                    : SeedModel(),
                $$$"""{"discoveryRules":[{{{ruleResource}}}]}""",
                "rule1"),
        };

        using var harness = CreateHarness(live);

        var result = await harness.BuildAsync(manifest);

        Assert.Empty(result.Errors);
        Assert.Equal([new HealthModelBuildSuccess(kind, expectedName, seedExisting ? HealthModelBuildAction.Unchanged : HealthModelBuildAction.Created)], result.Succeeded);
        if (seedExisting)
        {
            Assert.Empty(harness.Requests(HttpMethod.Put));
            return;
        }

        var sent = JsonNode.Parse(Assert.Single(harness.Requests(HttpMethod.Put)).Body!)!.AsObject();
        Assert.False(sent.ContainsKey("id"));
        Assert.False(sent.ContainsKey("name"));
        Assert.False(sent.ContainsKey("type"));
        Assert.False(sent.ContainsKey("systemData"));
        var sentProps = sent["properties"]!.AsObject();
        Assert.False(sentProps.ContainsKey("provisioningState"));
        if (kind == HealthModelResourceType.Entities)
        {
            Assert.Equal("Web", sentProps["displayName"]!.GetValue<string>());
            Assert.False(sentProps.ContainsKey("discoveredBy"));
            Assert.False(sentProps.ContainsKey("healthState"));
            var azureResource = sentProps["signalGroups"]!["azureResource"]!.AsObject();
            Assert.Equal("Microsoft.Storage/storageAccounts", azureResource["azureResourceKind"]!.GetValue<string>());
            var resourceHealth = azureResource["resourceHealth"]!.AsObject();
            Assert.Equal("Enabled", resourceHealth["enabled"]!.GetValue<string>());
            Assert.False(resourceHealth.ContainsKey("signalName"));
            Assert.False(resourceHealth.ContainsKey("status"));
            Assert.False(sentProps["signalGroups"]!.AsObject().ContainsKey("external"));
            var aggGroup = sentProps["signalAggregationGroups"]![0]!.AsObject();
            Assert.False(aggGroup.ContainsKey("aggregatedHealthState"));
            Assert.False(aggGroup.ContainsKey("unresolvedMembers"));
        }
        else
        {
            Assert.Equal("Rule 1", sentProps["displayName"]!.GetValue<string>());
            Assert.False(sentProps.ContainsKey("entityName"));
            Assert.False(sentProps.ContainsKey("error"));
        }
    }

    private static string BuildTagObjectJson(string prefix, int count, string valueJson)
    {
        var sb = new StringBuilder(count * (prefix.Length + valueJson.Length + 8) + 2).Append('{');
        for (var i = 0; i < count; i++)
        {
            if (i > 0)
            {
                sb.Append(',');
            }

            sb.Append('"').Append(prefix).Append(i).Append("\":").Append(valueJson);
        }

        return sb.Append('}').ToString();
    }

    private static PublicApiHarness CreateHarness(Dictionary<string, string>? initialResources = null)
    {
        var handler = new FakeArmHttpHandler(initialResources);
        var httpClient = new HttpClient(handler);
        var azureService = AzureServiceTestHelpers.CreateAzureService();
        AzureServiceTestHelpers.ConfigureArmClientOptions(azureService, httpClient, ArmEnvironment.AzurePublicCloud);
        azureService.IsSubscriptionId(Arg.Any<string>()).Returns(call => Guid.TryParse(call.Arg<string>(), out _));
        azureService.ResolveTenantIdAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(call => call.ArgAt<string?>(0));

        var credential = Substitute.For<TokenCredential>();
        credential.GetTokenAsync(Arg.Any<TokenRequestContext>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AccessToken>(new AccessToken("fake-token", DateTimeOffset.UtcNow.AddHours(1))));
        azureService.GetTokenCredentialAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(credential);

        var subscriptionResolver = Substitute.For<ISubscriptionResolver>();
        subscriptionResolver.ResolveSubscription(Arg.Any<string?>()).Returns(call => call.ArgAt<string?>(0));

        var services = new ServiceCollection();
        services.AddSingleton(azureService);
        services.AddSingleton(subscriptionResolver);
        services.AddLogging();
        new MonitorSetup().ConfigureServices(services);
        var provider = services.BuildServiceProvider();

        return new PublicApiHarness(
            provider,
            httpClient,
            handler,
            provider.GetRequiredService<IMonitorHealthModelBuildService>(),
            provider.GetRequiredService<HealthModelBuildCommand>());
    }

    private static Dictionary<string, string> SeedModel(string? tags = null, string? identity = null)
    {
        var tagsJson = tags is null ? string.Empty : $$""" "tags":{{tags}}, """;
        var identityJson = identity is null ? string.Empty : $$""" "identity":{{identity}}, """;
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [ModelPath] = $$$"""{"id":"{{{ModelPath}}}","name":"{{{ModelName}}}","type":"Microsoft.CloudHealth/healthmodels","location":"swedencentral",{{{tagsJson}}}{{{identityJson}}}"properties":{"provisioningState":"Succeeded"}}""",
        };
    }

    private static Dictionary<string, string> SeedModelWithAllChildren()
    {
        var live = SeedModel(tags: """{"owner":"andre"}""");
        live[ChildPath("entities", "web")] = ChildJson("entities", "web", """{"displayName":"Web","tags":{"keep":"yes"},"provisioningState":"Succeeded"}""");
        live[ChildPath("authenticationsettings", "auth1")] = ChildJson("authenticationsettings", "auth1", """{"authenticationKind":"ManagedIdentity","managedIdentityName":"SystemAssigned","provisioningState":"Succeeded"}""");
        live[ChildPath("signaldefinitions", "metric1")] = ChildJson("signaldefinitions", "metric1", """{"signalKind":"AzureResourceMetric","metricNamespace":"Microsoft.App/containerApps","metricName":"CpuPercentage","timeGrain":"PT5M","aggregationType":"Average","evaluationRules":{"unhealthyRule":{"operator":"GreaterThan","threshold":80}},"provisioningState":"Succeeded"}""");
        live[ChildPath("signaldefinitions", "prom1")] = ChildJson("signaldefinitions", "prom1", """{"signalKind":"PrometheusMetricsQuery","queryText":"up","evaluationRules":{"unhealthyRule":{"operator":"LessThan","threshold":1}},"provisioningState":"Succeeded"}""");
        live[ChildPath("discoveryrules", "rule1")] = ChildJson("discoveryrules", "rule1", """{"authenticationSetting":"auth1","discoverRelationships":"Enabled","addRecommendedSignals":"Enabled","specification":{"kind":"ResourceGraphQuery","resourceGraphQuery":"Resources"},"provisioningState":"Succeeded"}""");
        live[ChildPath("relationships", "rel1")] = ChildJson("relationships", "rel1", """{"parentEntityName":"hm","childEntityName":"web","provisioningState":"Succeeded"}""");
        return live;
    }

    private static string ChildPath(string segment, string name) => $"{ModelPath}/{segment}/{name}";

    private static string ChildJson(string segment, string name, string propertiesJson) =>
        $$$"""{"id":"{{{ChildPath(segment, name)}}}","name":"{{{name}}}","type":"Microsoft.CloudHealth/healthmodels/{{{segment}}}","properties":{{{propertiesJson}}}}""";

    private sealed record RecordedHttpRequest(HttpMethod Method, string Path, string? Body);

    private sealed class PublicApiHarness(
        ServiceProvider provider,
        HttpClient httpClient,
        FakeArmHttpHandler handler,
        IMonitorHealthModelBuildService buildService,
        HealthModelBuildCommand command) : IDisposable
    {
        public HealthModelBuildCommand Command { get; } = command;

        public Task<HealthModelBuildResult> BuildAsync(string manifest, string? location = null) =>
            buildService.BuildHealthModel(SubscriptionId, ResourceGroup, ModelName, manifest, location, cancellationToken: TestContext.Current.CancellationToken);

        public List<RecordedHttpRequest> Requests(HttpMethod method) =>
            [.. handler.Requests.Where(req => req.Method == method)];

        public void Dispose()
        {
            provider.Dispose();
            httpClient.Dispose();
            handler.Dispose();
        }
    }

    private sealed class FakeArmHttpHandler(Dictionary<string, string>? initialResources) : HttpMessageHandler
    {
        private readonly Dictionary<string, string> _resources = initialResources is null
            ? new(StringComparer.OrdinalIgnoreCase)
            : new(initialResources, StringComparer.OrdinalIgnoreCase);

        public ConcurrentQueue<RecordedHttpRequest> Requests { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath.TrimEnd('/');
            if (request.Method == HttpMethod.Get)
            {
                Requests.Enqueue(new(HttpMethod.Get, path, null));
                lock (_resources)
                {
                    return Task.FromResult(_resources.TryGetValue(path, out var existing)
                        ? JsonResponse(HttpStatusCode.OK, existing)
                        : JsonResponse(HttpStatusCode.NotFound, """{"error":{"code":"ResourceNotFound","message":"Not found"}}"""));
                }
            }

            if (request.Method == HttpMethod.Delete)
            {
                Requests.Enqueue(new(HttpMethod.Delete, path, null));
                lock (_resources)
                {
                    _resources.Remove(path);
                }

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            }

            return HandlePutAsync(request, path, cancellationToken);
        }

        private async Task<HttpResponseMessage> HandlePutAsync(HttpRequestMessage request, string path, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? "{}" : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Enqueue(new(request.Method, path, body));

            var stored = JsonNode.Parse(body)?.AsObject() ?? new JsonObject();
            var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            stored["id"] = path;
            stored["name"] = segments[^1];
            stored["type"] = path.Equals(ModelPath, StringComparison.OrdinalIgnoreCase)
                ? "Microsoft.CloudHealth/healthmodels"
                : $"Microsoft.CloudHealth/healthmodels/{segments[^2]}";
            if (stored["properties"] is not JsonObject props)
            {
                stored["properties"] = props = new JsonObject();
            }

            props["provisioningState"] = "Succeeded";
            var storedJson = stored.ToJsonString();
            lock (_resources)
            {
                _resources[path] = storedJson;
            }

            return JsonResponse(HttpStatusCode.OK, storedJson);
        }

        private static HttpResponseMessage JsonResponse(HttpStatusCode status, string json) =>
            new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}
