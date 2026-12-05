// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Advisor.Models;

/// <summary>
/// Type-level facts that explain why a recommendation type is ranked where it is in a prioritized summary.
/// </summary>
/// <remarks>
/// <para>
/// Every value appears once. Absent, unknown, or not-meaningful values are omitted rather than emitted as
/// <c>null</c>, <c>0</c>, or <c>Unknown</c>, so a caller can never mistake "no data" for "no savings" or "no risk".
/// </para>
/// <para>
/// <see cref="Category"/>, <see cref="Impact"/>, <see cref="SubCategory"/>, and <see cref="RetirementDate"/> come from the
/// recommendation-type metadata. The published <c>recommendationImpact</c> and <c>recommendationSubcategory</c> signals are
/// not emitted: the impact signal is a binary high/other bucket of <see cref="Impact"/>, and the subcategory signal is either
/// the same as <see cref="SubCategory"/> or a scoring bucket. The only extra information it carries, the retirement band,
/// is emitted as <see cref="RetirementWindow"/>.
/// </para>
/// <para>
/// Signal values are the published strings, unchanged, with their published casing; compare them case-insensitively.
/// See <c>PrioritizationSignalFilter</c> for which values are emitted.
/// </para>
/// </remarks>
public sealed record RecommendationPrioritizationSignals
{
    /// <summary>Metadata recommendation category, such as HighAvailability or Cost.</summary>
    public string? Category { get; init; }

    /// <summary>Metadata business impact: High, Medium, or Low.</summary>
    public string? Impact { get; init; }

    /// <summary>Metadata subcategory, such as ZoneResiliency or ServiceUpgradeAndRetirement.</summary>
    public string? SubCategory { get; init; }

    /// <summary>Metadata service-retirement date in yyyy-MM-dd format.</summary>
    public string? RetirementDate { get; init; }

    /// <summary>
    /// Published retirement band, for example retirementPastDue, retirementInDays25, or retirementWithin180Days.
    /// It is taken from the published signal and is not recomputed from <see cref="RetirementDate"/>.
    /// </summary>
    public string? RetirementWindow { get; init; }

    /// <summary>Sum of per-resource annual potential savings. Omitted when no resource reports savings.</summary>
    public double? AnnualSavings { get; init; }

    /// <summary>Currency of <see cref="AnnualSavings"/>; emitted only with savings.</summary>
    public string? AnnualSavingsCurrency { get; init; }

    /// <summary>Annualized retail potential savings for the recommendation type.</summary>
    public double? YearlyPotentialSavings { get; init; }

    /// <summary>Accumulated retail cost for open recommendations, when available.</summary>
    public double? Cost { get; init; }

    /// <summary>Realized retail savings for completed recommendations, when available.</summary>
    public double? RealizedSavings { get; init; }

    /// <summary>Currency for the returned savings values.</summary>
    public string? Currency { get; init; }

    /// <summary>Pricing basis for the returned savings values.</summary>
    public string? PricingBasis { get; init; }

    /// <summary>Lifecycle state used for this prioritized group.</summary>
    public string? Status { get; init; }

    /// <summary>Published resource-type criticality, such as Networking, OperationalData, Compute, or Storage.</summary>
    public string? ResourceTypeCriticality { get; init; }

    /// <summary>Published critical-service signal; emitted only as qcs (a critical service).</summary>
    public string? CriticalService { get; init; }

    /// <summary>Published remediation effort: Low, Medium, or High.</summary>
    public string? Effort { get; init; }

    /// <summary>Published actionability; emitted only as OneClickOrFullyExecutable.</summary>
    public string? Actionability { get; init; }

    /// <summary>Published cost implication, such as noCostImpact, lowCost, or otherCost (medium or high).</summary>
    public string? CostImplication { get; init; }
}
