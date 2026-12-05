// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.Advisor.Models;

namespace Azure.Mcp.Tools.Advisor.Services.Models;

internal sealed record RecommendationStatePatchProperties(
    RecommendationStatus RecommendationStatus,
    DateTimeOffset? PostponedUntilDateTime = null,
    RecommendationDismissReason? RecommendationDismissReason = null);
