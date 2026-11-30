// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Support.Models;

[JsonConverter(typeof(JsonStringEnumConverter<SupportTicketSeverity>))]
public enum SupportTicketSeverity
{
    Minimal,
    Moderate,
    Critical,
    HighestCriticalImpact,
}
