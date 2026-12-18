// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Azure.Core;
using Azure.Core.Pipeline;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tools.Monitor.Commands;
using Azure.Mcp.Tools.Monitor.Models;
using Azure.Mcp.Tools.Monitor.Models.ActivityLog;
using Azure.Monitor.Query.Logs;
using Azure.Monitor.Query.Logs.Models;
using Azure.ResourceManager.ApplicationInsights;
using Azure.ResourceManager.OperationalInsights;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Services.Azure.Authentication;
using Microsoft.Mcp.Core.Validation;

namespace Azure.Mcp.Tools.Monitor.Services;

public partial class MonitorService(IAzureService azureService, IResourceResolverService resourceResolverService, ILogger<MonitorService> logger)
    : BaseAzureService(azureService), IMonitorService
{
    private const string ActivityLogApiVersion = "2017-03-01-preview";
    private readonly ILogger<MonitorService> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public async Task<List<JsonNode>> QueryResourceLogs(
        string subscription,
        string resourceId,
        string query,
        string? table,
        int? hours,
        int? limit,
        string? tenant,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters((nameof(subscription), subscription), (nameof(resourceId), resourceId));

        query = BuildQuery(query, table, limit);
        KqlQueryValidator.ValidateQuerySafety(query);
        var parsedResourceId = ParseResourceIdForLogQuery(resourceId);

        var credential = await GetCredential(tenant, cancellationToken);
        var options = AddDefaultPolicies(new LogsQueryClientOptions());
        options.Audience = GetLogsQueryAudience();

        options.Transport = new HttpClientTransport(AzureService.GetClient());
        var client = new LogsQueryClient(credential, options);
        var timeRange = new LogsQueryTimeRange(TimeSpan.FromHours(hours ?? 24));

        try
        {
            try
            {
                var response = await client.QueryResourceAsync(
                    parsedResourceId,
                    query,
                    timeRange,
                    options: null,
                    cancellationToken);
                return ParseQueryResults(response.Value.Table);
            }
            catch (RequestFailedException rfe) when (TryGetUnresolvedClassicAppInsightsTable(rfe.Message, out var classicTable)
                && !IsApplicationInsightsComponent(parsedResourceId))
            {
                // Application Insights telemetry is recorded under the Application Insights resource, not under the app it monitors.
                var components = parsedResourceId.ResourceGroupName == null ? null : await TryListApplicationInsightsComponents(
                    parsedResourceId.SubscriptionId!,
                    tenant,
                    component => string.Equals(component.Id.ResourceGroupName, parsedResourceId.ResourceGroupName, StringComparison.OrdinalIgnoreCase),
                    cancellationToken);
                throw new CommandValidationException(BuildResourceClassicAppInsightsTableMessage(classicTable, parsedResourceId, components))
                {
                    TelemetrySafeMessage = "Resource log query referenced an Application Insights table on a resource that is not an Application Insights resource."
                };
            }
        }
        catch (Exception ex)
        {
            string errorMessage = ex switch
            {
                RequestFailedException rfe => $"Azure request failed: {rfe.Status} - {rfe.Message}",
                TimeoutException => "The query timed out. Try simplifying your query or reducing the time range.",
                _ => $"Error querying resource logs: {ex.Message}"
            };
            _logger.LogError(ex, errorMessage);
            throw;
        }
    }

    private const string TablePlaceholder = "{tableName}";

    private static readonly Dictionary<string, string> s_predefinedQueries = new()
    {
        ["recent"] = """
            {tableName}
            | order by TimeGenerated desc
            """,
        ["errors"] = """
            {tableName}
            | where Level == "ERROR"
            | order by TimeGenerated desc
            """
    };

    public async Task<List<JsonNode>> QueryWorkspace(
        string subscription,
        string workspace,
        string query,
        int timeSpanDays = 1,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters((nameof(subscription), subscription), (nameof(workspace), workspace), (nameof(query), query));
        KqlQueryValidator.ValidateQuerySafety(query);

        var credential = await GetCredential(tenant, cancellationToken);
        var options = AddDefaultPolicies(new LogsQueryClientOptions());
        options.Audience = GetLogsQueryAudience();

        options.Transport = new HttpClientTransport(AzureService.GetClient());
        var client = new LogsQueryClient(credential, options);

        var (workspaceId, _) = await GetWorkspaceInfo(workspace, subscription, tenant, cancellationToken);

        var response = await client.QueryWorkspaceAsync(
            workspaceId,
            query,
            new(TimeSpan.FromDays(timeSpanDays)),
            options: null,
            cancellationToken
        );

        var results = new List<JsonNode>();
        if (response.Value.Table != null)
        {
            var rows = response.Value.Table.Rows;
            var columns = response.Value.Table.Columns;

            if (rows != null && columns != null && rows.Any())
            {
                foreach (var row in rows)
                {
                    var rowDict = new JsonObject();
                    for (int i = 0; i < columns.Count; i++)
                    {
                        rowDict[columns[i].Name] = JsonValue.Create(row[i]?.ToString() ?? "null");
                    }
                    results.Add(rowDict);
                }
            }
        }
        return results;
    }

    public async Task<List<string>> ListTables(
        string subscription,
        string resourceGroup,
        string workspace,
        string? tableType,
        string? tenant,
        CancellationToken cancellationToken)
    {
        ValidateRequiredParameters((nameof(subscription), subscription), (nameof(resourceGroup), resourceGroup), (nameof(workspace), workspace));

        var (_, resolvedWorkspaceName) = await GetWorkspaceInfo(workspace, subscription, tenant, cancellationToken);

        var resourceGroupResource = await AzureService.GetResourceGroupResource(subscription, resourceGroup, tenant, cancellationToken: cancellationToken) ??
            throw new KeyNotFoundException($"Resource group {resourceGroup} not found in subscription {subscription}");
        var workspaceResponse = await resourceGroupResource.GetOperationalInsightsWorkspaceAsync(resolvedWorkspaceName, cancellationToken)
            .ConfigureAwait(false);

        if (workspaceResponse?.Value == null)
        {
            throw new KeyNotFoundException($"Workspace {resolvedWorkspaceName} not found in resource group {resourceGroup}");
        }

        var workspaceResource = workspaceResponse.Value;
        var tableOperations = workspaceResource.GetOperationalInsightsTables();
        var tables = await tableOperations.GetAllAsync(cancellationToken)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return [.. tables
            .Where(table => string.IsNullOrEmpty(tableType) || table.Data.Schema.TableType.ToString() == tableType)
            .Select(table => table.Data.Name ?? string.Empty) // ensure non-null
            .Where(name => !string.IsNullOrEmpty(name))
            .OrderBy(name => name)];
    }

    public async Task<List<WorkspaceInfo>> ListWorkspaces(
        string subscription,
        string? resourceGroup = null,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameters((nameof(subscription), subscription));

        if (!string.IsNullOrEmpty(resourceGroup))
        {
            var rgResource = await AzureService.GetResourceGroupResource(subscription, resourceGroup, tenant, cancellationToken: cancellationToken)
                ?? throw new KeyNotFoundException($"Resource group '{resourceGroup}' not found in subscription '{subscription}'.");

            return await rgResource
                .GetOperationalInsightsWorkspaces()
                .GetAllAsync(cancellationToken)
                .Select(workspace => new WorkspaceInfo
                {
                    Name = workspace.Data.Name,
                    CustomerId = workspace.Data.CustomerId?.ToString() ?? string.Empty,
                    ResourceId = workspace.Id?.ToString(),
                })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        var subscriptionResource = await AzureService.GetSubscription(subscription, tenant, cancellationToken: cancellationToken);

        var workspaces = await subscriptionResource
            .GetOperationalInsightsWorkspacesAsync(cancellationToken)
            .Select(workspace => new WorkspaceInfo
            {
                Name = workspace.Data.Name,
                CustomerId = workspace.Data.CustomerId?.ToString() ?? string.Empty,
                ResourceId = workspace.Id?.ToString(),
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return workspaces;
    }
    public async Task<List<JsonNode>> QueryWorkspaceLogs(
        string subscription,
        string workspace,
        string query,
        string? table,
        int? hours,
        int? limit,
        string? tenant,
        string? resourceGroup,
        CancellationToken cancellationToken)
    {
        ValidateRequiredParameters((nameof(subscription), subscription), (nameof(workspace), workspace));

        query = BuildQuery(query, table, limit);
        ValidateRequiredParameters((nameof(query), query));
        KqlQueryValidator.ValidateQuerySafety(query);
        var resolvedWorkspace = await ResolveWorkspace(workspace, subscription, tenant, cancellationToken, resourceGroup, rejectAmbiguousName: true);

        try
        {
            var credential = await GetCredential(tenant, cancellationToken);
            var options = AddDefaultPolicies(new LogsQueryClientOptions());
            options.Audience = GetLogsQueryAudience();

            options.Transport = new HttpClientTransport(AzureService.GetClient());
            var client = new LogsQueryClient(credential, options);
            var timeRange = new LogsQueryTimeRange(TimeSpan.FromHours(hours ?? 24));

            try
            {
                var response = await client.QueryWorkspaceAsync(
                    resolvedWorkspace.CustomerId,
                    query,
                    timeRange,
                    options: null,
                    cancellationToken);

                return ParseQueryResults(response.Value.Table);
            }
            catch (RequestFailedException rfe) when (TryGetUnresolvedClassicAppInsightsTable(rfe.Message, out var classicTable))
            {
                // Workspace-based Application Insights stores telemetry in App* tables; the classic
                // schema (traces, exceptions, ...) is only queryable through the Application Insights resource.
                var components = await TryListLinkedApplicationInsightsComponents(resolvedWorkspace.ResourceId, subscription, tenant, cancellationToken);
                var message = BuildClassicAppInsightsTableMessage(classicTable, resolvedWorkspace.Name, components);
                throw new CommandValidationException(message)
                {
                    TelemetrySafeMessage = "Query referenced a classic Application Insights table that does not exist in the Log Analytics workspace."
                };
            }
        }
        catch (Exception ex)
        {
            // Provide a more specific error message based on the exception type
            string errorMessage = ex switch
            {
                RequestFailedException rfe => $"Azure request failed: {rfe.Status} - {rfe.Message}",
                TimeoutException => "The query timed out. Try simplifying your query or reducing the time range.",
                _ => $"Error querying logs: {ex.Message}"
            };

            _logger.LogError(ex, errorMessage);
            throw;
        }
    }

    // Helper to build the query string with table and limit
    private static string BuildQuery(string query, string? table, int? limit)
    {
        if (!string.IsNullOrEmpty(query) && s_predefinedQueries.ContainsKey(query.Trim().ToLower()))
        {
            if (string.IsNullOrWhiteSpace(table))
            {
                const string message = "--table is required when --query is a predefined query name ('recent' or 'errors'). Provide --table (for example 'AppTraces'), or pass a full KQL query that names its table.";
                throw new CommandValidationException(message) { TelemetrySafeMessage = message };
            }

            query = s_predefinedQueries[query.Trim().ToLower()];
            query = query.Replace(TablePlaceholder, KqlSanitizer.EscapeIdentifier(table));
        }
        // Add limit if not present
        if (limit.HasValue && !query.Contains("limit", StringComparison.CurrentCultureIgnoreCase))
        {
            query = $"{query}\n| limit {limit}";
        }
        return query;
    }

    // Classic Application Insights table names mapped to their Log Analytics workspace equivalents
    private static readonly Dictionary<string, string> s_classicAppInsightsTables = new(StringComparer.OrdinalIgnoreCase)
    {
        ["traces"] = "AppTraces",
        ["exceptions"] = "AppExceptions",
        ["requests"] = "AppRequests",
        ["dependencies"] = "AppDependencies",
        ["customEvents"] = "AppEvents",
        ["customMetrics"] = "AppMetrics",
        ["pageViews"] = "AppPageViews",
        ["browserTimings"] = "AppBrowserTimings",
        ["availabilityResults"] = "AppAvailabilityResults",
        ["performanceCounters"] = "AppPerformanceCounters",
    };

    [GeneratedRegex("Failed to resolve table or column expression named '([^']+)'")]
    private static partial Regex UnresolvedTableRegex();

    internal static bool TryGetUnresolvedClassicAppInsightsTable(string? errorMessage, [NotNullWhen(true)] out string? table)
    {
        table = null;
        if (string.IsNullOrEmpty(errorMessage))
        {
            return false;
        }

        var match = UnresolvedTableRegex().Match(errorMessage);
        if (match.Success && s_classicAppInsightsTables.ContainsKey(match.Groups[1].Value))
        {
            table = match.Groups[1].Value;
            return true;
        }

        return false;
    }

    internal static string BuildClassicAppInsightsTableMessage(string classicTable, string workspace, IReadOnlyList<string>? linkedComponents)
    {
        var workspaceTable = s_classicAppInsightsTables[classicTable];
        var message = $"Table '{classicTable}' is a classic Application Insights table name and does not exist in Log Analytics workspace '{workspace}'. " +
            $"Rewrite the query to use the workspace table '{workspaceTable}', whose columns use PascalCase names " +
            "(for example TimeGenerated instead of timestamp, Message instead of message, SeverityLevel instead of severityLevel, OperationName instead of operation_Name). ";

        return linkedComponents switch
        {
            null => message + "Could not look up Application Insights resources linked to this workspace.",
            { Count: 0 } => message + "No Application Insights resource linked to this workspace was found to run the classic-schema query against.",
            _ => message + "Alternatively, run the original query with command 'monitor_resource_log_query' and --resource-id set to one of the Application Insights resources linked to this workspace: " +
                string.Join(", ", linkedComponents)
        };
    }

    internal static ResourceIdentifier ParseResourceIdForLogQuery(string resourceId)
    {
        if (ResourceIdentifier.TryParse(resourceId, out var parsed) && parsed?.SubscriptionId != null)
        {
            return parsed;
        }

        const string message = "--resource-id must be a full Azure resource ID, for example " +
            "/subscriptions/<subscription-id>/resourceGroups/<resource-group>/providers/Microsoft.Insights/components/<name>. " +
            "A resource name alone is not accepted; look up the resource's ID (for example with the resource group's resource list) and pass it.";
        throw new CommandValidationException(message) { TelemetrySafeMessage = message };
    }

    private static bool IsApplicationInsightsComponent(ResourceIdentifier resourceId)
        => string.Equals(resourceId.ResourceType.ToString(), "microsoft.insights/components", StringComparison.OrdinalIgnoreCase);

    internal static string BuildResourceClassicAppInsightsTableMessage(string classicTable, ResourceIdentifier resourceId, IReadOnlyList<string>? components)
    {
        var message = $"Table '{classicTable}' is Application Insights telemetry, which is not stored under resource '{resourceId.Name}' of type '{resourceId.ResourceType}'. " +
            "Telemetry from an app (for example a Function App or web app) is recorded under the Application Insights resource it sends data to. " +
            "Re-run the same query with --resource-id set to that Application Insights resource ID (type Microsoft.Insights/components). ";

        return components switch
        {
            null => message + "Could not look up Application Insights resources in the same resource group.",
            { Count: 0 } => message + $"No Application Insights resource was found in resource group '{resourceId.ResourceGroupName}'; check the app's Application Insights connection to find it.",
            _ => message + $"Application Insights resources in resource group '{resourceId.ResourceGroupName}': " + string.Join(", ", components)
        };
    }

    internal async Task<List<string>?> TryListLinkedApplicationInsightsComponents(
        string? workspaceResourceId,
        string subscription,
        string? tenant,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(workspaceResourceId))
        {
            return null;
        }

        return await TryListApplicationInsightsComponents(
            subscription,
            tenant,
            component => string.Equals(component.Data.WorkspaceResourceId?.ToString(), workspaceResourceId, StringComparison.OrdinalIgnoreCase),
            cancellationToken);
    }

    private async Task<List<string>?> TryListApplicationInsightsComponents(
        string subscription,
        string? tenant,
        Func<ApplicationInsightsComponentResource, bool> filter,
        CancellationToken cancellationToken)
    {
        try
        {
            var subscriptionResource = await AzureService.GetSubscription(subscription, tenant, cancellationToken: cancellationToken);
            return await subscriptionResource
                .GetApplicationInsightsComponentsAsync(cancellationToken)
                .Where(filter)
                .Select(component => component.Id.ToString())
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is RequestFailedException or HttpRequestException or KeyNotFoundException or TimeoutException or Azure.Identity.AuthenticationFailedException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _logger.LogWarning("Linked Application Insights resource discovery failed ({ExceptionType}).", ex.GetType().Name);
            return null;
        }
    }

    // Helper to parse query results from a LogsTable
    private static List<JsonNode> ParseQueryResults(LogsTable? table)
    {
        var results = new List<JsonNode>();
        if (table != null)
        {
            var rows = table.Rows;
            var columns = table.Columns;
            if (rows != null && columns != null && rows.Any())
            {
                foreach (var row in rows)
                {
                    var rowDict = new JsonObject();
                    for (int i = 0; i < columns.Count; i++)
                    {
                        rowDict[columns[i].Name] = JsonValue.Create(row[i]?.ToString() ?? "null");
                    }
                    results.Add(rowDict);
                }
            }
        }
        return results;
    }

    public async Task<List<string>> ListTableTypes(
        string subscription,
        string resourceGroup,
        string workspace,
        string? tenant,
        CancellationToken cancellationToken)
    {
        ValidateRequiredParameters((nameof(subscription), subscription), (nameof(resourceGroup), resourceGroup), (nameof(workspace), workspace));

        var (_, resolvedWorkspaceName) = await GetWorkspaceInfo(workspace, subscription, tenant, cancellationToken);

        var resourceGroupResource = await AzureService.GetResourceGroupResource(subscription, resourceGroup, tenant, cancellationToken: cancellationToken)
            ?? throw new KeyNotFoundException($"Resource group {resourceGroup} not found in subscription {subscription}");
        var workspaceResponse = await resourceGroupResource.GetOperationalInsightsWorkspaceAsync(resolvedWorkspaceName, cancellationToken)
            .ConfigureAwait(false);

        if (workspaceResponse?.Value == null)
        {
            throw new KeyNotFoundException($"Workspace {resolvedWorkspaceName} not found in resource group {resourceGroup}");
        }

        var workspaceResource = workspaceResponse.Value;
        var tableOperations = workspaceResource.GetOperationalInsightsTables();
        var tables = await tableOperations.GetAllAsync(cancellationToken).ToListAsync(cancellationToken).ConfigureAwait(false);

        var tableTypes = tables
            .Select(table => table.Data.Schema.TableType?.ToString() ?? string.Empty)
            .Where(type => !string.IsNullOrEmpty(type))
            .Distinct()
            .OrderBy(type => type)
            .ToList();

        return tableTypes;
    }

    public async Task<List<ActivityLogEventData>> ListActivityLogs(
        string subscription,
        string? resourceName,
        string? resourceGroup,
        string? resourceType,
        double hours,
        ActivityLogEventLevel? eventLevel,
        int top,
        string? tenant,
        CancellationToken cancellationToken)
    {
        ValidateRequiredParameters((nameof(subscription), subscription));

        if (top < 1)
        {
            top = 10;
        }

        string subscriptionId;
        string scopeFilter;
        if (string.IsNullOrEmpty(resourceName))
        {
            // Without a resource name, list every event in the resource group, including changes to child resources such as routes.
            ValidateRequiredParameters((nameof(resourceGroup), resourceGroup));
            var subscriptionResource = await AzureService.GetSubscription(subscription, tenant, cancellationToken: cancellationToken);
            subscriptionId = subscriptionResource.Data.SubscriptionId;
            scopeFilter = $"resourceGroupName eq '{resourceGroup!.Replace("'", "''")}'";
        }
        else
        {
            // Resolve the resource ID from the resource name
            var resourceIdentifier = await resourceResolverService.ResolveResourceIdAsync(
                subscription, resourceGroup, resourceType, resourceName, tenant, cancellationToken);

            string resourceId = resourceIdentifier.ToString();
            subscriptionId = resourceIdentifier.SubscriptionId
                ?? throw new ArgumentException($"Unable to extract subscription ID from resource ID: {resourceId}");
            scopeFilter = $"resourceId eq '{resourceId}'";
        }

        // Get the activity logs from the Azure Management API
        var activityLogs = await CallActivityLogApiAsync(subscriptionId, scopeFilter, hours, eventLevel, tenant, cancellationToken);

        // Take only the requested number of logs
        return activityLogs.Take(top).ToList();
    }

    private async Task<List<ActivityLogEventData>> CallActivityLogApiAsync(
        string subscriptionId,
        string scopeFilter,
        double hours,
        ActivityLogEventLevel? eventLevel,
        string? tenant,
        CancellationToken cancellationToken)
    {
        var returnValue = new List<ActivityLogEventData>();

        string endpoint = GetLogActivityEndpointString(subscriptionId);

        // Build the query parameters
        var uriBuilder = new UriBuilder(endpoint);

        // Build the query parameters
        string query = $"api-version={ActivityLogApiVersion}";

        // Create the time filter
        DateTimeOffset startDate = DateTimeOffset.UtcNow.AddHours(-hours).ToUniversalTime();
        DateTimeOffset endDate = DateTimeOffset.UtcNow;
        string filter = $"eventTimestamp ge '{startDate:yyyy-MM-ddTHH:mm:ss.fffZ}' " +
                       $"and eventTimestamp le '{endDate:yyyy-MM-ddTHH:mm:ss.fffZ}' " +
                       $"and {scopeFilter}";

        if (eventLevel != null)
        {
            filter += $" and levels eq '{eventLevel}'";
        }

        query += $"&$filter={Uri.EscapeDataString(filter)}";
        uriBuilder.Query = query;

        var accessToken = await GetArmAccessTokenAsync(tenant, cancellationToken);

        // Make paginated requests
        string? nextRequestUrl = uriBuilder.Uri.ToString();
        do
        {
            ActivityLogListResponse listResponse = await MakeActivityLogRequestAsync(nextRequestUrl, accessToken.Token, cancellationToken);
            returnValue.AddRange(listResponse.Value);
            nextRequestUrl = listResponse.NextLink;
        } while (!string.IsNullOrEmpty(nextRequestUrl));

        return returnValue;
    }

    private async Task<ActivityLogListResponse> MakeActivityLogRequestAsync(string url, string token, CancellationToken cancellationToken)
    {
        using HttpRequestMessage httpRequest = new(HttpMethod.Get, url);
        httpRequest.Headers.Authorization = new("Bearer", token);

        var client = AzureService.GetClient();
        using HttpResponseMessage response = await client.SendAsync(httpRequest, cancellationToken);

        if (response.IsSuccessStatusCode)
        {
            using Stream responseStream = await response.Content.ReadAsStreamAsync(cancellationToken);
            ActivityLogListResponse? responseObject = await JsonSerializer.DeserializeAsync(
                responseStream,
                MonitorJsonContext.Default.ActivityLogListResponse,
                cancellationToken);
            return responseObject ?? new();
        }
        else
        {
            string responseString = await response.Content.ReadAsStringAsync(cancellationToken);
            string errorMessage;
            if (!string.IsNullOrEmpty(responseString))
            {
                errorMessage = responseString;
            }
            else if (!string.IsNullOrEmpty(response.ReasonPhrase))
            {
                errorMessage = response.ReasonPhrase;
            }
            else
            {
                errorMessage = "Unknown Error";
            }
            throw new HttpRequestException($"Activity Log API returned error {response.StatusCode}: {errorMessage}");
        }
    }

    // Workspace IDs are GUIDs
    private static bool IsWorkspaceId(string workspace) => Guid.TryParse(workspace, out _);

    private async Task<WorkspaceInfo> ResolveWorkspace(
        string workspace,
        string subscription,
        string? tenant = null,
        CancellationToken cancellationToken = default,
        string? resourceGroup = null,
        bool rejectAmbiguousName = false)
    {
        var workspaces = await ListWorkspaces(subscription, resourceGroup: resourceGroup, tenant: tenant, cancellationToken: cancellationToken);
        return SelectWorkspace(workspaces, workspace, resourceGroup, rejectAmbiguousName);
    }

    internal static WorkspaceInfo SelectWorkspace(
        IEnumerable<WorkspaceInfo> workspaces,
        string workspace,
        string? resourceGroup,
        bool rejectAmbiguousName)
    {
        bool isId = IsWorkspaceId(workspace);
        var matches = workspaces.Where(w =>
            isId ? w.CustomerId.Equals(workspace, StringComparison.OrdinalIgnoreCase)
                : w.Name.Equals(workspace, StringComparisons.ResourceName));
        using var enumerator = matches.GetEnumerator();

        if (!enumerator.MoveNext())
        {
            var scope = string.IsNullOrEmpty(resourceGroup) ? string.Empty : $" in resource group {resourceGroup}";
            throw new KeyNotFoundException($"Could not find workspace with {(isId ? "ID" : "name")} {workspace}{scope}");
        }

        var matchingWorkspace = enumerator.Current;
        if (rejectAmbiguousName && !isId && string.IsNullOrEmpty(resourceGroup) && enumerator.MoveNext())
        {
            const string guidance = "Specify --resource-group to select the intended workspace, or pass its workspace ID (GUID) in --workspace.";
            throw new CommandValidationException($"More than one Log Analytics workspace named '{workspace}' was found in the selected subscription. {guidance}")
            {
                TelemetrySafeMessage = $"More than one Log Analytics workspace matched the requested name. {guidance}"
            };
        }

        return matchingWorkspace;
    }

    private async Task<(string id, string name)> GetWorkspaceInfo(
        string workspace,
        string subscription,
        string? tenant = null,
        CancellationToken cancellationToken = default)
    {
        var matchingWorkspace = await ResolveWorkspace(workspace, subscription, tenant, cancellationToken);
        return (matchingWorkspace.CustomerId, matchingWorkspace.Name);
    }

    private string GetLogActivityEndpointString(string subscriptionId)
    {
        string subscriptionPath = $"subscriptions/{subscriptionId}/providers/Microsoft.Insights/eventtypes/management/values";
        return AzureService.CloudConfiguration.CloudType switch
        {
            AzureCloudConfiguration.AzureCloud.AzurePublicCloud => $"https://management.azure.com/{subscriptionPath}",
            AzureCloudConfiguration.AzureCloud.AzureChinaCloud => $"https://management.chinacloudapi.cn/{subscriptionPath}",
            AzureCloudConfiguration.AzureCloud.AzureUSGovernmentCloud => $"https://management.usgovcloudapi.net/{subscriptionPath}",
            _ => $"https://management.azure.com/{subscriptionPath}"
        };
    }

    private LogsQueryAudience GetLogsQueryAudience()
    {
        return AzureService.CloudConfiguration.CloudType switch
        {
            AzureCloudConfiguration.AzureCloud.AzurePublicCloud => LogsQueryAudience.AzurePublicCloud,
            AzureCloudConfiguration.AzureCloud.AzureChinaCloud => LogsQueryAudience.AzureChina,
            AzureCloudConfiguration.AzureCloud.AzureUSGovernmentCloud => LogsQueryAudience.AzureGovernment,
            _ => LogsQueryAudience.AzurePublicCloud
        };
    }

}
