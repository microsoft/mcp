// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.ResourceHealth.Models.Internal;

/// <summary>
/// Internal model representing the Azure REST API response structure for availability status
/// </summary>
internal class AvailabilityStatusResponse
{
    public string? Id { get; set; }

    public string? Name { get; set; }

    public string? Type { get; set; }

    public string? Location { get; set; }

    public AvailabilityStatusProperties? Properties { get; set; }
}

internal class AvailabilityStatusProperties
{
    public string? AvailabilityState { get; set; }

    public string? Summary { get; set; }

    public string? DetailedStatus { get; set; }

    public string? ReasonType { get; set; }

    [JsonPropertyName("occuredTime")]
    public string? OccurredTime { get; set; }

    public string? ReportedTime { get; set; }

    public string? ReasonChronicity { get; set; }

    public string? RootCauseAttributionTime { get; set; }

    public string? HealthEventCategory { get; set; }

    public string? Title { get; set; }
}

/// <summary>
/// Internal model representing the Azure REST API list response for availability statuses
/// </summary>
internal class AvailabilityStatusListResponse
{
    public List<AvailabilityStatusResponse>? Value { get; set; }

    public string? NextLink { get; set; }
}
