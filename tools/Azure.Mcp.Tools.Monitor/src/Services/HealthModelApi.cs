// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.ResourceManager;
using Azure.ResourceManager.CloudHealth;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>
/// Contains the CloudHealth REST API version that the tools use, and the published contract of its payloads. The tools
/// make requests from the SDK models. Thus <see cref="Version"/> changes together with the Azure.ResourceManager.CloudHealth
/// package, and it must not be newer than the API version of the SDK models.
/// </summary>
internal static class HealthModelApi
{
    internal const string Version = "2026-11-01";

    /// <summary>The OpenAPI document that defines each CloudHealth payload that the tools return.</summary>
    internal const string Contract =
        $"https://github.com/Azure/azure-rest-api-specs/blob/main/specification/cloudhealth/resource-manager/Microsoft.CloudHealth/CloudHealth/stable/{Version}/cloudhealth.json";

    /// <summary>Returns client options that send <see cref="Version"/> for each CloudHealth resource type.</summary>
    internal static ArmClientOptions ClientOptions()
    {
        var options = new ArmClientOptions();
        foreach (var resourceType in new[]
        {
            HealthModelResource.ResourceType,
            HealthModelEntityResource.ResourceType,
            HealthModelRelationshipResource.ResourceType,
            HealthModelSignalDefinitionResource.ResourceType,
            HealthModelDiscoveryRuleResource.ResourceType,
            HealthModelAuthenticationSettingResource.ResourceType,
        })
        {
            options.SetApiVersion(resourceType, Version);
        }
        return options;
    }
}
