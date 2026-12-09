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

#pragma warning disable MSMCPJSON002 // Command responses retain separate options from the indented, case-insensitive onboarding configuration context.
[JsonSerializable(typeof(ActivityLogEventData))]
[JsonSerializable(typeof(ActivityLogEventLevel))]
[JsonSerializable(typeof(ActivityLogListCommand.ActivityLogListCommandResult))]
[JsonSerializable(typeof(ActivityLogListResponse))]
[JsonSerializable(typeof(ActivityLogLocalizableString))]
[JsonSerializable(typeof(Dictionary<string, object>))]
[JsonSerializable(typeof(Dictionary<string, object?>))]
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
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(JsonElement?))]
[JsonSerializable(typeof(List<HealthModelSummary>))]
[JsonSerializable(typeof(List<JsonNode>))]
[JsonSerializable(typeof(List<Azure.Mcp.Tools.Monitor.Models.ResourceMetricsResult>))]
[JsonSerializable(typeof(List<TraceAccountInfo>))]
[JsonSerializable(typeof(List<TraceFieldName>))]
[JsonSerializable(typeof(List<object>))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(LogSearchApiColumn))]
[JsonSerializable(typeof(LogSearchApiError))]
[JsonSerializable(typeof(LogSearchApiErrorDetail))]
[JsonSerializable(typeof(LogSearchApiRequest))]
[JsonSerializable(typeof(LogSearchApiResponse))]
[JsonSerializable(typeof(LogSearchApiTable))]
[JsonSerializable(typeof(LogSearchColumn))]
[JsonSerializable(typeof(LogSearchError))]
[JsonSerializable(typeof(LogSearchErrorDetail))]
[JsonSerializable(typeof(MetricsBatchQueryCommand.MetricsBatchQueryCommandResult))]
[JsonSerializable(typeof(MetricsDefinitionsCommand.MetricsDefinitionsCommandResult))]
[JsonSerializable(typeof(MetricsDefinitionsCommand.MetricsDefinitionsCommandResult))]
[JsonSerializable(typeof(MetricsQueryCommand.MetricsQueryCommandResult))]
[JsonSerializable(typeof(MetricsQueryCommand.MetricsQueryCommandResult))]
[JsonSerializable(typeof(OrchestratorNextCommand.OrchestratorNextCommandResult))]
[JsonSerializable(typeof(OrchestratorStartCommand.OrchestratorStartCommandResult))]
[JsonSerializable(typeof(ResourceLogQueryCommand.ResourceLogQueryCommandResult))]
[JsonSerializable(typeof(Azure.Mcp.Tools.Monitor.Models.ResourceMetricsResult))]
[JsonSerializable(typeof(SendBrownfieldAnalysisCommand.SendBrownfieldAnalysisCommandResult))]
[JsonSerializable(typeof(SendEnhancementSelectCommand.SendEnhancementSelectCommandResult))]
[JsonSerializable(typeof(TableListCommand.TableListCommandResult))]
[JsonSerializable(typeof(TableTypeListCommand.TableTypeListCommandResult))]
[JsonSerializable(typeof(TraceAccountInfo))]
[JsonSerializable(typeof(TraceAccountListCommand.TraceAccountListCommandResult))]
[JsonSerializable(typeof(TraceDetailsComponent))]
[JsonSerializable(typeof(TraceDetailsData))]
[JsonSerializable(typeof(TraceExplorerFilters))]
[JsonSerializable(typeof(TraceExplorerState))]
[JsonSerializable(typeof(TraceFieldListCommand.TraceFieldListCommandResult))]
[JsonSerializable(typeof(TraceFieldName))]
[JsonSerializable(typeof(TraceFieldNames))]
[JsonSerializable(typeof(TraceMetricsQuery))]
[JsonSerializable(typeof(TracePortalLinkResult))]
[JsonSerializable(typeof(TraceQueryCancelCommand.TraceQueryCancelCommandResult))]
[JsonSerializable(typeof(TraceQueryCancelResult))]
[JsonSerializable(typeof(TraceQueryCommandResult))]
[JsonSerializable(typeof(TraceQueryPage))]
[JsonSerializable(typeof(TraceQueryRequest))]
[JsonSerializable(typeof(TraceQueryResult))]
[JsonSerializable(typeof(WebTestRequest))]
[JsonSerializable(typeof(WebTestValidationRules))]
[JsonSerializable(typeof(WebTestsCreateOrUpdateCommand.WebTestsCreateOrUpdateCommandResult))]
[JsonSerializable(typeof(WebTestsGetCommand.WebTestsGetCommandResult))]
[JsonSerializable(typeof(WorkspaceListCommand.WorkspaceListCommandResult))]
[JsonSerializable(typeof(WorkspaceLogQueryCommand.WorkspaceLogQueryCommandResult))]
[JsonSerializable(typeof(WorkspaceLogSearchResult))]
[JsonSerializable(typeof(bool))]
[JsonSerializable(typeof(bool?))]
[JsonSerializable(typeof(double))]
[JsonSerializable(typeof(double?))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(int?))]
[JsonSerializable(typeof(long))]
[JsonSerializable(typeof(long?))]
[JsonSerializable(typeof(object))]
[JsonSerializable(typeof(object[]))]
[JsonSerializable(typeof(string))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class MonitorJsonContext : JsonSerializerContext;
#pragma warning restore MSMCPJSON002
