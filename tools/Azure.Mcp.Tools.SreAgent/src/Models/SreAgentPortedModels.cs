// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.SreAgent.Models;

public sealed record SreAgentTextResult(string Message);

public sealed record IncidentFilter
{
    public string? Id { get; init; }
    public string? ImpactedService { get; init; }
    public List<string>? Priorities { get; init; }
    public string? TitleContains { get; init; }
    public string? AgentMode { get; init; }
    public string? HandlingAgent { get; init; }
    public bool? IsEnabled { get; init; }
    public bool? IsDeleted { get; init; }
}

public sealed record IncidentHandler
{
    public string? Id { get; init; }
    public string? Name { get; init; }
    public string? Description { get; init; }
    public string? IncidentFilterId { get; init; }
    public List<string>? IncidentProcessingGuide { get; init; }
    public List<string>? Tools { get; init; }
    public List<string>? Incidents { get; init; }
    public string? CustomInstructions { get; init; }
}

// Filter PUT body intentionally uses Pascal-case property names. The data-plane
// handler reads the body as a raw JsonNode using nameof(...) lookups, so
// camelCase keys silently miss and the filter is created with empty values.
public sealed record IncidentFilterPayload
{
    [JsonPropertyName("Id")]
    public string? Id { get; init; }
    [JsonPropertyName("ImpactedService")]
    public string? ImpactedService { get; init; }
    [JsonPropertyName("Priorities")]
    public List<string>? Priorities { get; init; }
    [JsonPropertyName("TitleContains")]
    public string? TitleContains { get; init; }
    [JsonPropertyName("AgentMode")]
    public string? AgentMode { get; init; }
    [JsonPropertyName("HandlingAgent")]
    public string? HandlingAgent { get; init; }
}

public sealed record IncidentThreadCreateRequest
{
    public IncidentThreadStartMessage StartMessage { get; init; } = new();
}

public sealed record IncidentThreadStartMessage
{
    public string? Text { get; init; }
    public string? UserId { get; init; }
    public string? DisplayName { get; init; }
    public string? Agent { get; init; }
}

public sealed record CommonPromptEnvelope
{
    public string? Name { get; init; }
    public string? Type { get; init; }
    public CommonPromptProperties? Properties { get; init; }
}

public sealed record CommonPromptProperties
{
    public string? Prompt { get; init; }
}

public sealed record ExtendedAgentResourceEnvelope
{
    public string? Name { get; init; }
    public string? Type { get; init; }
    public List<string>? Tags { get; init; }
    public string? Owner { get; init; }
    public Dictionary<string, JsonElement>? Properties { get; init; }
}

public sealed record IncidentThreadResponse(string? Id, string? Status);

public sealed record ThreadListItem
{
    public string? Id { get; init; }
    public string? Title { get; init; }
    public ThreadStatus? Status { get; init; }
    public ThreadStartMessage? StartMessage { get; init; }
    public string? ModifiedTimestamp { get; init; }
}

public sealed record ThreadStatus(ThreadActionsStatus? ActionsStatus, ThreadIncidentStatus? IncidentStatus);
public sealed record ThreadActionsStatus(bool? HasCriticalActions, bool? HasWarningActions);
public sealed record ThreadIncidentStatus(string? IncidentId, string? Status);
public sealed record ThreadStartMessage(ThreadAuthor? Author, string? Text);
public sealed record ThreadAuthor(string? Role, string? DisplayName);

public sealed record DocumentInfo
{
    public string? Name { get; init; }
    public string? FileName { get; init; }
    public long? Size { get; init; }
    public string? LastModified { get; init; }
    public bool? IsIndexed { get; init; }
    public string? ErrorReason { get; init; }
}

public sealed record MemorySearchResult
{
    [JsonPropertyName("Id")]
    public string? Id { get; init; }
    [JsonPropertyName("Title")]
    public string? Title { get; init; }
    [JsonPropertyName("Type")]
    public string? Type { get; init; }
    [JsonPropertyName("Filter")]
    public string? Filter { get; init; }
    [JsonPropertyName("Contents")]
    public string? Contents { get; init; }
    [JsonPropertyName("DerivedTypeName")]
    public string? DerivedTypeName { get; init; }
}
