// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ClientModel.Primitives;
using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.Mcp.Tools.Monitor.Services;

namespace Azure.Mcp.Tools.Monitor.Tests.HealthModels;

/// <summary>
/// This fixture defines a travel assistant model with 27 entities and 26 relationships. The root uses the model name. Twelve resource
/// entities each contain one metric signal.
/// </summary>
internal static class HealthModelBuildFixture
{
    internal const string Model = "hm-test";

    internal const string Location = "swedencentral";

    internal const string ModelId = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg/providers/Microsoft.CloudHealth/healthmodels/" + Model;

    // Each tuple defines an entity suffix, parent, display name, impact, position, and metric.
    // A null parent identifies the root. An empty parent identifies a child of the root.
    // The metric format is namespace|name|aggregation|threshold.
    internal static readonly (string Suffix, string? Parent, string Display, string Impact, int X, int Y, string? Metric)[] Entities =
    [
        ("", null, Model, "Standard", 1480, 40, null),
        ("flow-1", "", "Open the travel assistant", "Standard", 520, 210, null),
        ("component-1-1", "flow-1", "Web front end", "Standard", 40, 380, null),
        ("resource-1", "component-1-1", "ui-angular", "Standard", 40, 550, "Microsoft.App/containerApps|CpuPercentage|Average|80"),
        ("component-1-2", "flow-1", "Release platform", "Standard", 400, 380, null),
        ("resource-2", "component-1-2", "cae-shared", "Limited", 280, 550, "Microsoft.App/managedEnvironments|IngressCpuPercentage|Average|80"),
        ("resource-3", "component-1-2", "registry-shared", "Limited", 520, 550, "Microsoft.ContainerRegistry/registries|Transactions|Total|50"),
        ("component-1-3", "flow-1", "Support telemetry", "Standard", 880, 380, null),
        ("resource-4", "component-1-3", "insights-shared", "Limited", 760, 550, "Microsoft.Insights/components|requests/failed|Count|0"),
        ("resource-5", "component-1-3", "workspace-shared", "Suppressed", 1000, 550, null),
        ("flow-2", "", "Get destination recommendations", "Standard", 1480, 210, null),
        ("component-2-1", "flow-2", "Assistant orchestration", "Standard", 1240, 380, null),
        ("resource-6", "component-2-1", "api-langchain-js", "Standard", 1240, 550, "Microsoft.App/containerApps|CpuPercentage|Average|80"),
        ("component-2-2", "flow-2", "Recommendation engine", "Standard", 1480, 380, null),
        ("resource-7", "component-2-2", "mcp-destination-recommendation", "Standard", 1480, 550, "Microsoft.App/containerApps|CpuPercentage|Average|80"),
        ("component-2-3", "flow-2", "AI model service", "Standard", 1720, 380, null),
        ("resource-8", "component-2-3", "model-service-shared", "Standard", 1720, 550, "Microsoft.CognitiveServices/accounts|ServerErrors|Total|0"),
        ("flow-3", "", "Plan an itinerary", "Standard", 2440, 210, null),
        ("component-3-1", "flow-3", "Trip context services", "Standard", 2080, 380, null),
        ("resource-9", "component-3-1", "api-index-ts", "Standard", 1960, 550, "Microsoft.App/containerApps|CpuPercentage|Average|80"),
        ("resource-10", "component-3-1", "api-maf-python", "Standard", 2200, 550, "Microsoft.App/containerApps|CpuPercentage|Average|80"),
        ("component-3-2", "flow-3", "Customer lookup tool", "Standard", 2440, 380, null),
        ("resource-11", "component-3-2", "mcp-customer-query", "Standard", 2440, 550, "Microsoft.App/containerApps|CpuPercentage|Average|80"),
        ("component-3-3", "flow-3", "Itinerary builder", "Standard", 2680, 380, null),
        ("resource-12", "component-3-3", "mcp-itinerary-planning", "Standard", 2680, 550, "Microsoft.App/containerApps|CpuPercentage|Average|80"),
        ("component-3-4", "flow-3", "Fallback reachability", "Standard", 2920, 380, null),
        ("resource-13", "component-3-4", "mcp-echo-ping", "Limited", 2920, 550, "Microsoft.App/containerApps|CpuPercentage|Average|80"),
    ];

    internal static string EntityName(string suffix) => suffix.Length == 0 ? Model : $"{Model}-{suffix}";

    internal static string RelationshipName(string suffix) => $"link-{EntityName(suffix)}";

    internal static string Key(HealthModelResourceType type, string name) => HealthModelBuildManifest.Key(type, name);

    internal static JsonObject Manifest(bool positions = false)
    {
        var entities = new JsonArray();
        var relationships = new JsonArray();
        foreach (var (suffix, parent, display, impact, x, y, metric) in Entities)
        {
            var groups = new JsonObject { ["dependencies"] = new JsonObject { ["aggregationType"] = "WorstOf", ["ignoreUnknown"] = false } };
            if (suffix.StartsWith("resource-", StringComparison.Ordinal))
            {
                var azureResource = new JsonObject
                {
                    ["authenticationSetting"] = "auth-system",
                    ["azureResourceId"] = $"/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg/providers/Microsoft.App/containerApps/{display}",
                    ["resourceHealth"] = new JsonObject { ["enabled"] = "Disabled" },
                };
                if (metric?.Split('|') is [var metricNamespace, var metricName, var aggregation, var threshold])
                {
                    azureResource["signals"] = new JsonArray(new JsonObject
                    {
                        ["signalKind"] = "AzureResourceMetric",
                        ["name"] = "workload-metric",
                        ["metricNamespace"] = metricNamespace,
                        ["metricName"] = metricName,
                        ["timeGrain"] = "PT5M",
                        ["aggregationType"] = aggregation,
                        ["displayName"] = metricName,
                        ["refreshInterval"] = "PT5M",
                        ["evaluationRules"] = new JsonObject { ["unhealthyRule"] = new JsonObject { ["operator"] = "GreaterThan", ["threshold"] = int.Parse(threshold) } },
                    });
                }
                groups["azureResource"] = azureResource;
            }

            var properties = new JsonObject { ["displayName"] = display, ["impact"] = impact, ["signalGroups"] = groups };
            if (positions)
            {
                properties["canvasPosition"] = new JsonObject { ["x"] = x, ["y"] = y };
            }
            entities.Add(new JsonObject { ["name"] = EntityName(suffix), ["properties"] = properties });

            if (parent is not null)
            {
                relationships.Add(new JsonObject
                {
                    ["name"] = RelationshipName(suffix),
                    ["properties"] = new JsonObject { ["parentEntityName"] = EntityName(parent), ["childEntityName"] = EntityName(suffix) },
                });
            }
        }

        return new JsonObject
        {
            ["authenticationSettings"] = new JsonArray(new JsonObject
            {
                ["name"] = "auth-system",
                ["properties"] = new JsonObject { ["authenticationKind"] = "ManagedIdentity", ["managedIdentityName"] = "SystemAssigned", ["displayName"] = "Health model system identity" },
            }),
            ["entities"] = entities,
            ["relationships"] = relationships,
        };
    }

    internal static List<HealthModelBuildStep> Plan(string manifest, Dictionary<string, object>? live = null, string? location = Location)
    {
        using var parsed = HealthModelBuildManifest.Parse(manifest);
        return HealthModelBuildPlanner.Plan(parsed, Model, location, live ?? new());
    }

    internal static Dictionary<string, object> LiveModel() => Live(Plan(Manifest(positions: true).ToJsonString()));

    internal static Dictionary<string, object> Live(IEnumerable<HealthModelBuildStep> created) =>
        new(created.Select(step => KeyValuePair.Create(Key(step.Type, step.Name), AsStored(step.Type, step.Name, step.Data!))), StringComparer.Ordinal);

    internal static JsonObject ToJson(object data, ModelReaderWriterOptions? options = null)
    {
        using var doc = HealthModelWire.Write(data, options);
        return JsonNode.Parse(doc.RootElement.GetRawText())!.AsObject();
    }

    internal static object AsStored(HealthModelResourceType type, string name, object data)
    {
        var stored = ToJson(data, SdkModelSchema.Wire);
        stored["name"] = name;
        stored["id"] = $"{ModelId}/{name}";
        if (stored["properties"] is JsonObject properties)
        {
            properties["provisioningState"] = "Succeeded";
            if (type == HealthModelResourceType.Entities)
            {
                properties["healthState"] = "Healthy";
            }
        }

        return HealthModelWire.Read(type, BinaryData.FromString(stored.ToJsonString()), ModelReaderWriterOptions.Json);
    }
}
