// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Monitor.Models.HealthModels;

/// <summary>How a build ended. Only Applied and PartiallyApplied wrote anything.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HealthModelBuildOutcome>))]
public enum HealthModelBuildOutcome
{
    /// <summary>The changes were planned and nothing was written, as asked.</summary>
    Previewed,

    /// <summary>Every change was made.</summary>
    Applied,

    /// <summary>Some changes were made; the items marked Failed and Skipped were not.</summary>
    PartiallyApplied,

    /// <summary>Nothing was written: the service refused every change that was tried, and the items marked Failed say why.</summary>
    Failed,

    /// <summary>The server's policy does not allow one of the changes.</summary>
    Blocked,

    /// <summary>The plan holds a High risk change and the apply named no plan ID.</summary>
    PlanRequired,

    /// <summary>The plan ID the apply named is not the ID of the plan the health model yields now.</summary>
    PlanChanged,
}
