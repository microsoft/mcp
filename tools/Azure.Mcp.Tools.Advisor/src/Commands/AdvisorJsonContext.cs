using System.Text.Json;
using System.Text.Json.Serialization;
using Azure.Mcp.Tools.Advisor.Commands.Insight;
using Azure.Mcp.Tools.Advisor.Commands.Metadata;
using Azure.Mcp.Tools.Advisor.Commands.Recommendation;
using Azure.Mcp.Tools.Advisor.Commands.Remediation;
using Azure.Mcp.Tools.Advisor.Commands.ServiceGroupIntelligence;
using Azure.Mcp.Tools.Advisor.Models;
using Azure.Mcp.Tools.Advisor.Services.Models;

namespace Azure.Mcp.Tools.Advisor.Commands;

[JsonSerializable(typeof(Models.AdvisorInsight))]
[JsonSerializable(typeof(Models.AdvisorInsightKpi))]
[JsonSerializable(typeof(Models.AdvisorServiceGroupStatus))]
[JsonSerializable(typeof(Dictionary<string, JsonElement>))]
[JsonSerializable(typeof(InsightData))]
[JsonSerializable(typeof(InsightDataProperties))]
[JsonSerializable(typeof(InsightKpiData))]
[JsonSerializable(typeof(InsightListCommand.InsightListResult))]
[JsonSerializable(typeof(MetadataGetCommand.MetadataGetResult))]
[JsonSerializable(typeof(PreValidationBucketSummary))]
[JsonSerializable(typeof(PreValidationCheckResult))]
[JsonSerializable(typeof(PreValidationResourceResult))]
[JsonSerializable(typeof(PreValidationResult))]
[JsonSerializable(typeof(Models.Recommendation))]
[JsonSerializable(typeof(RecommendationCostCurrencySummary))]
[JsonSerializable(typeof(RecommendationCostStatusSummary))]
[JsonSerializable(typeof(RecommendationCostSummary))]
[JsonSerializable(typeof(RecommendationCostTypeSummary))]
[JsonSerializable(typeof(RecommendationData))]
[JsonSerializable(typeof(Models.RecommendationGroup))]
[JsonSerializable(typeof(RecommendationListCommand.RecommendationListResult))]
[JsonSerializable(typeof(Models.RecommendationMetadata))]
[JsonSerializable(typeof(RecommendationMetadataActionData))]
[JsonSerializable(typeof(RecommendationMetadataData))]
[JsonSerializable(typeof(RecommendationMetadataDataProperties))]
[JsonSerializable(typeof(RecommendationMetadataListCommand.RecommendationMetadataListResult))]
[JsonSerializable(typeof(RecommendationMetadataResourceMetadata))]
[JsonSerializable(typeof(RecommendationMetadataServiceHealthData))]
[JsonSerializable(typeof(RecommendationMetadataServiceRetirementData))]
[JsonSerializable(typeof(RecommendationMetadataSourceProperties))]
[JsonSerializable(typeof(global::Azure.Mcp.Tools.Advisor.Models.RecommendationProperties), TypeInfoPropertyName = "RecommendationResponseProperties")]
[JsonSerializable(typeof(global::Azure.Mcp.Tools.Advisor.Models.RecommendationResourceMetadata), TypeInfoPropertyName = "RecommendationResponseResourceMetadata")]
[JsonSerializable(typeof(Models.RecommendationShortDescription))]
[JsonSerializable(typeof(RecommendationStatePatchProperties))]
[JsonSerializable(typeof(RecommendationStatePatchRequest))]
[JsonSerializable(typeof(Models.RecommendationSummary))]
[JsonSerializable(typeof(RecommendationSummaryCommand.RecommendationSummaryResult))]
[JsonSerializable(typeof(RecommendationUpdateCommand.RecommendationUpdateResult))]
[JsonSerializable(typeof(RecommendationUpdateItemResult))]
[JsonSerializable(typeof(RecommendationUpdateOutcome))]
[JsonSerializable(typeof(RemediationGetCommand.RemediationGetResult))]
[JsonSerializable(typeof(Models.RemediationPackage))]
[JsonSerializable(typeof(ServiceGroupIntelligenceData))]
[JsonSerializable(typeof(ServiceGroupIntelligenceDataProperties))]
[JsonSerializable(typeof(ServiceGroupIntelligenceGetCommand.ServiceGroupIntelligenceGetResult))]
[JsonSerializable(typeof(ServiceGroupIntelligenceKpiData))]
[JsonSerializable(typeof(string))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal partial class AdvisorJsonContext : JsonSerializerContext;
