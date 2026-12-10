// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Azure.Mcp.Core.Services.Azure.Subscription;
using Azure.Mcp.Tools.Monitor.Models.Traces;
using Azure.Mcp.Tools.Monitor.Options.Traces;
using Azure.Mcp.Tools.Monitor.Services.Traces;
using Azure.Mcp.Tools.Monitor.Validation;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.Monitor.Commands.Traces;

public abstract class BaseTraceCompareCommand<
    [DynamicallyAccessedMembers(TrimAnnotations.CommandAnnotations)] TOptions>(
    ILogger logger,
    IMonitorTracesService service,
    ISubscriptionResolver subscriptionResolver,
    string analysis)
    : BaseTraceCommand<TOptions, TraceQueryCommandResult>(subscriptionResolver)
    where TOptions : class, ITraceCompareOptions
{
    public override void ValidateOptions(TOptions options, ValidationResult validationResult)
    {
        base.ValidateOptions(options, validationResult);
        void Reject(string message) => validationResult.AddError(message, message);
        if (options.Workspace?.IndexOfAny(['/', '\\', '?', '#']) >= 0)
        {
            Reject("--workspace must be a workspace resource name.");
        }
        ValidateWindow(options.StartTime, options.EndTime, "current", validationResult);
        if (options.CompareStartTime is not null || options.CompareEndTime is not null)
        {
            ValidateWindow(options.CompareStartTime, options.CompareEndTime, "comparison", validationResult);
        }
        foreach (string? query in new[] { options.Query, options.CompareQuery })
        {
            if (query is not null && (string.IsNullOrWhiteSpace(query) || query.Length > 100000))
            {
                Reject("Population queries must contain 1..100000 characters.");
            }
        }
        ValidatePopulations(options, validationResult);
    }

    protected virtual void ValidatePopulations(TOptions options, ValidationResult validationResult)
    {
        void Reject(string message) => validationResult.AddError(message, message);
        if (string.IsNullOrWhiteSpace(options.Query))
        {
            Reject("--query is required.");
        }
        if (string.IsNullOrWhiteSpace(options.CompareQuery) && options.CompareStartTime is null)
        {
            Reject("Supply --compare-query or both comparison timestamps.");
        }
    }

    // Returns the shared critical-path aggregation, if the analysis needs one.
    protected virtual string? CompleteRequest(TOptions options, TraceComparisonRequest request) => null;

    public override async Task<CommandResponse> ExecuteAsync(
        CommandContext context, TOptions options, CancellationToken cancellationToken)
    {
        try
        {
            var request = new TraceComparisonRequest
            {
                Current = new()
                {
                    Query = options.Query,
                    Language = "KQL",
                    TimeRange = Window(options.StartTime, options.EndTime),
                    Options = new() { MaxResults = Math.Clamp(options.MaxResults ?? 10000, 1, 10000) },
                },
                CompareTo = new()
                {
                    Query = options.CompareQuery,
                    TimeRange = options.CompareStartTime is null ? null : Window(options.CompareStartTime, options.CompareEndTime!),
                },
            };
            string? aggregation = CompleteRequest(options, request);
            TraceQueryResult result = await service.ComparePopulationsAsync(
                options.Subscription!, options.ResourceGroup, options.Workspace, analysis, request,
                aggregation, options.Tenant, cancellationToken);
            context.Response.Results = ResponseResult.Create(new TraceQueryCommandResult(result),
                MonitorJsonContext.Default.TraceQueryCommandResult);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error comparing trace populations. Analysis: {Analysis}, Subscription: {Subscription}", analysis, options.Subscription);
            HandleException(context, ex);
        }
        return context.Response;
    }

    private static TraceQueryTimeRange Window(string start, string end) => new()
    {
        StartTime = MonitorTracesService.FormatUtc(ParseTime(start)),
        EndTime = MonitorTracesService.FormatUtc(ParseTime(end)),
    };

    private static DateTimeOffset ParseTime(string value) =>
        DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

    private static void ValidateWindow(string? start, string? end, string population, ValidationResult validation)
    {
        if (!DateTimeOffset.TryParse(start, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var startTime)
            || !DateTimeOffset.TryParse(end, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var endTime))
        {
            string message = $"The {population} window requires both ISO 8601 timestamps.";
            validation.AddError(message, message);
            return;
        }
        var windowValidation = new ValidationResult();
        TraceQueryValidator.ValidateWindow(startTime, endTime, windowValidation);
        foreach (string error in windowValidation.Errors)
        {
            validation.AddError($"The {population} window: {error}", error);
        }
    }
}
