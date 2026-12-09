// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Azure.Mcp.Tools.Monitor.Commands.ActivityLog;
using Azure.Mcp.Tools.Monitor.Commands.HealthModels;
using Azure.Mcp.Tools.Monitor.Commands.Instrumentation;
using Azure.Mcp.Tools.Monitor.Commands.Log;
using Azure.Mcp.Tools.Monitor.Commands.Metrics;
using Azure.Mcp.Tools.Monitor.Commands.Table;
using Azure.Mcp.Tools.Monitor.Commands.TableType;
using Azure.Mcp.Tools.Monitor.Commands.Traces;
using Azure.Mcp.Tools.Monitor.Commands.WebTests;
using Azure.Mcp.Tools.Monitor.Commands.Workspace;
using Azure.Mcp.Tools.Monitor.Models.ActivityLog;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.Mcp.Tools.Monitor.Models.Ingestion;
using Azure.Mcp.Tools.Monitor.Models.Log;
using Azure.Mcp.Tools.Monitor.Models.Traces;
using Azure.ResourceManager.ApplicationInsights.Models;

namespace Azure.Mcp.Tools.Monitor.Commands;

[JsonSerializable(typeof(ActivityLogEventData))]
[JsonSerializable(typeof(ActivityLogEventLevel))]
[JsonSerializable(typeof(ActivityLogListCommand.ActivityLogListCommandResult))]
[JsonSerializable(typeof(ActivityLogListResponse))]
[JsonSerializable(typeof(ActivityLogLocalizableString))]
[JsonSerializable(typeof(GetLearningResourceCommand.GetLearningResourceCommandResult))]
[JsonSerializable(typeof(HealthModelDetail))]
[JsonSerializable(typeof(HealthModelGetCommand.HealthModelGetCommandResult))]
[JsonSerializable(typeof(HealthModelIdentity))]
[JsonSerializable(typeof(HealthModelInspectResult))]
[JsonSerializable(typeof(HealthModelListCommand.HealthModelListCommandResult))]
[JsonSerializable(typeof(HealthModelSummary))]
[JsonSerializable(typeof(IngestionUploadResult))]
[JsonSerializable(typeof(IngestionValidationIssue))]
[JsonSerializable(typeof(IngestionValidationResult))]
[JsonSerializable(typeof(LogSearchApiColumn))]
[JsonSerializable(typeof(LogSearchApiError))]
[JsonSerializable(typeof(LogSearchApiErrorDetail))]
[JsonSerializable(typeof(LogSearchApiRequest))]
[JsonSerializable(typeof(LogSearchApiResponse))]
[JsonSerializable(typeof(LogSearchApiTable))]
[JsonSerializable(typeof(LogSearchColumn))]
[JsonSerializable(typeof(LogSearchError))]
[JsonSerializable(typeof(LogSearchErrorDetail))]
[JsonSerializable(typeof(List<HealthModelSummary>))]
[JsonSerializable(typeof(List<JsonNode>))]
[JsonSerializable(typeof(MetricsBatchQueryCommand.MetricsBatchQueryCommandResult))]
[JsonSerializable(typeof(MetricsDefinitionsCommand.MetricsDefinitionsCommandResult))]
[JsonSerializable(typeof(MetricsDefinitionsCommand.MetricsDefinitionsCommandResult))]
[JsonSerializable(typeof(MetricsQueryCommand.MetricsQueryCommandResult))]
[JsonSerializable(typeof(MetricsQueryCommand.MetricsQueryCommandResult))]
[JsonSerializable(typeof(OrchestratorNextCommand.OrchestratorNextCommandResult))]
[JsonSerializable(typeof(OrchestratorStartCommand.OrchestratorStartCommandResult))]
[JsonSerializable(typeof(ResourceLogQueryCommand.ResourceLogQueryCommandResult))]
[JsonSerializable(typeof(SendBrownfieldAnalysisCommand.SendBrownfieldAnalysisCommandResult))]
[JsonSerializable(typeof(SendEnhancementSelectCommand.SendEnhancementSelectCommandResult))]
[JsonSerializable(typeof(Azure.Mcp.Tools.Monitor.Models.ResourceMetricsResult))]
[JsonSerializable(typeof(List<Azure.Mcp.Tools.Monitor.Models.ResourceMetricsResult>))]
[JsonSerializable(typeof(TableListCommand.TableListCommandResult))]
[JsonSerializable(typeof(TableTypeListCommand.TableTypeListCommandResult))]
[JsonSerializable(typeof(WebTestsCreateOrUpdateCommand.WebTestsCreateOrUpdateCommandResult))]
[JsonSerializable(typeof(WebTestsGetCommand.WebTestsGetCommandResult))]
[JsonSerializable(typeof(WebTestRequest))]
[JsonSerializable(typeof(WebTestValidationRules))]
[JsonSerializable(typeof(WorkspaceListCommand.WorkspaceListCommandResult))]
[JsonSerializable(typeof(WorkspaceLogQueryCommand.WorkspaceLogQueryCommandResult))]
[JsonSerializable(typeof(WorkspaceLogSearchResult))]
[JsonSerializable(typeof(TraceAccountListCommand.TraceAccountListCommandResult))]
[JsonSerializable(typeof(TraceDetailsComponent))]
[JsonSerializable(typeof(TraceDetailsData))]
[JsonSerializable(typeof(List<TraceExplorerSelection>))]
[JsonSerializable(typeof(TraceExplorerState))]
[JsonSerializable(typeof(TraceFieldListCommand.TraceFieldListCommandResult))]
[JsonSerializable(typeof(TraceMetricsQuery))]
[JsonSerializable(typeof(TraceQueryCommandResult))]
[JsonSerializable(typeof(TracePortalLinkResult))]
[JsonSerializable(typeof(TraceQueryCancelCommand.TraceQueryCancelCommandResult))]
[JsonSerializable(typeof(TraceAccountInfo))]
[JsonSerializable(typeof(List<TraceAccountInfo>))]
[JsonSerializable(typeof(TraceFieldName))]
[JsonSerializable(typeof(List<TraceFieldName>))]
[JsonSerializable(typeof(TraceFieldNames))]
[JsonSerializable(typeof(TraceQueryResult))]
[JsonSerializable(typeof(TraceQueryPage))]
[JsonSerializable(typeof(TraceQueryRequest))]
[JsonSerializable(typeof(TraceQueryCancelResult))]
[JsonSerializable(typeof(Dictionary<string, object>))]
[JsonSerializable(typeof(Dictionary<string, object?>))]
[JsonSerializable(typeof(object))]
[JsonSerializable(typeof(object[]))]
[JsonSerializable(typeof(List<object>))]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(JsonElement?))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(int?))]
[JsonSerializable(typeof(long))]
[JsonSerializable(typeof(long?))]
[JsonSerializable(typeof(double))]
[JsonSerializable(typeof(double?))]
[JsonSerializable(typeof(bool))]
[JsonSerializable(typeof(bool?))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class MonitorJsonContext : JsonSerializerContext;
