// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.ResourceHealth.Models.Internal;

/// <summary>
/// Internal model representing the Azure REST API response structure for service health events
/// </summary>
internal class ServiceHealthEventResponse
{
    public string? Id { get; set; }

    public string? Name { get; set; }

    public string? Type { get; set; }

    public ServiceHealthEventProperties? Properties { get; set; }
}

internal class ServiceHealthEventProperties
{
    public string? Title { get; set; }

    public string? Summary { get; set; }

    public string? Description { get; set; }

    public string? EventType { get; set; }

    public string? Status { get; set; }

    public string? EventLevel { get; set; }

    public string? TrackingId { get; set; }

    public string? ImpactStartTime { get; set; }

    public string? ImpactMitigationTime { get; set; }

    public string? LastUpdateTime { get; set; }

    public string? CommunicationId { get; set; }

    public List<ServiceHealthEventImpact>? Impact { get; set; }
}

internal class ServiceHealthEventImpact
{
    public string? ImpactedService { get; set; }

    public List<ServiceHealthEventRegion>? ImpactedRegions { get; set; }
}

internal class ServiceHealthEventRegion
{
    public string? ImpactedRegion { get; set; }
}

/// <summary>
/// Internal model representing the Azure REST API list response for service health events
/// </summary>
internal class ServiceHealthEventListResponse
{
    public List<ServiceHealthEventResponse>? Value { get; set; }

    public string? NextLink { get; set; }
}
