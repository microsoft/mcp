// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.CommandLine;
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Areas.Server.Models;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Extensions;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Models.Command;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;

/// <summary>
/// Base class for tool loaders that provides common functionality including disposal patterns.
/// </summary>
/// <param name="logger">Logger instance for this tool loader.</param>
public abstract class BaseToolLoader(ILogger logger) : IToolLoader
{
    private const string ElicitationDecisionPropertyName = "decision";
    private const string ElicitationAcceptDecision = "accept";
    private const string ElicitationRejectDecision = "reject";

    /// <summary>
    /// Logger instance for this tool loader.
    /// </summary>
    protected readonly ILogger _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>
    /// Cached empty JSON object to avoid repeated parsing.
    /// </summary>
    protected static readonly JsonElement EmptyJsonObject;

    static BaseToolLoader()
    {
        using (var jsonDoc = JsonDocument.Parse("{}"))
        {
            EmptyJsonObject = jsonDoc.RootElement.Clone();
        }
    }

    private TaskCompletionSource? _disposeCompletion;

    /// <summary>
    /// Handles requests to list all tools available in the MCP server.
    /// </summary>
    /// <param name="request">The request context containing metadata and parameters.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A result containing the list of available tools.</returns>
    public abstract ValueTask<ListToolsResult> ListToolsHandler(RequestContext<ListToolsRequestParams> request, CancellationToken cancellationToken);

    /// <summary>
    /// Handles requests to call a specific tool with the provided parameters.
    /// </summary>
    /// <param name="request">The request context containing the tool name and parameters.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A result containing the output of the tool invocation.</returns>
    public abstract ValueTask<CallToolResult> CallToolHandler(RequestContext<CallToolRequestParams> request, CancellationToken cancellationToken);

    /// <summary>
    /// Extracts the "parameters" JsonElement from the tool call request arguments.
    /// </summary>
    /// <param name="request">The request context containing the tool call parameters.</param>
    /// <returns>
    /// The "parameters" JsonElement if it exists and is a valid JSON object;
    /// otherwise, returns an empty JSON object.
    /// </returns>
    protected static JsonElement GetParametersJsonElement(RequestContext<CallToolRequestParams> request)
    {
        IDictionary<string, JsonElement>? args = request.Params?.Arguments;
        if (args != null && args.TryGetValue("parameters", out var parametersElem) && parametersElem.ValueKind == JsonValueKind.Object)
        {
            return parametersElem;
        }

        return EmptyJsonObject;
    }

    /// <summary>
    /// Extracts the "parameters" object from the tool call request arguments and converts it to a dictionary.
    /// </summary>
    /// <param name="request">The request context containing the tool call parameters.</param>
    /// <returns>
    /// A dictionary containing the parameter names and values if the "parameters" object exists and is valid;
    /// otherwise, returns an empty dictionary.
    /// </returns>
    protected static Dictionary<string, object?> GetParametersDictionary(RequestContext<CallToolRequestParams> request)
    {
        JsonElement parametersElem = GetParametersJsonElement(request);
        return parametersElem.EnumerateObject().ToDictionary(prop => prop.Name, prop => (object?)prop.Value);
    }

    internal static string? ResolveSampledCommandName(string? commandName, IEnumerable<Tool> availableTools)
    {
        if (string.IsNullOrWhiteSpace(commandName) || commandName == "Unknown")
        {
            return null;
        }

        return availableTools.FirstOrDefault(tool => string.Equals(tool.Name, commandName, StringComparison.OrdinalIgnoreCase))?.Name;
    }

    /// <summary>
    /// Finds the tool for a requested command name: an exact (case-insensitive) match, or else the single tool whose
    /// name differs only in formatting (separators, namespace prefix). Returns null when there is no unique match.
    /// </summary>
    internal static Tool? ResolveRequestedTool(string toolName, string? commandName, IReadOnlyList<Tool> availableTools)
    {
        if (string.IsNullOrWhiteSpace(commandName))
        {
            return null;
        }

        return availableTools.FirstOrDefault(t => string.Equals(t.Name, commandName, StringComparison.OrdinalIgnoreCase))
            ?? (CommandNameMatcher.FindFormattingVariant(toolName, commandName, availableTools.Select(t => t.Name)) is { } variant
                ? availableTools.First(t => t.Name == variant)
                : null);
    }

    /// <summary>
    /// Builds the unknown-command error with the closest available commands, their valid arguments, and which of the
    /// request's arguments a single suggested command doesn't accept. Nothing is executed; the caller has to resend.
    /// </summary>
    internal static CallToolResult CreateUnknownCommandResult(
        string toolName, string commandName, IReadOnlyList<Tool> availableTools, IEnumerable<string>? suppliedArgumentNames)
    {
        var suggestions = CommandNameMatcher.FindClosest(toolName, commandName, availableTools.Select(t => t.Name))
            .Select(name => availableTools.First(t => t.Name == name))
            .ToList();
        string? suggestionText = null;
        if (suggestions.Count == 1)
        {
            var tool = suggestions[0];
            var arguments = GetSchemaArguments(tool);
            var text = new StringBuilder($"Did you mean '{tool.Name}'?");
            if (arguments.Count > 0)
            {
                text.Append($" Valid arguments for {tool.Name}: {CommandExtensions.FormatArgumentList(arguments)}.");
                var argumentNames = arguments.Select(a => a.Name).ToList();
                var supplied = suppliedArgumentNames?.ToList() ?? [];
                var unknown = supplied.Where(k => !argumentNames.Contains(k, StringComparer.OrdinalIgnoreCase)).ToList();
                if (unknown.Count > 0)
                {
                    var unsupplied = argumentNames.Where(n => !supplied.Contains(n, StringComparer.OrdinalIgnoreCase)).ToList();
                    text.Append($" Arguments in this request that {tool.Name} doesn't accept: {CommandExtensions.FormatUnknownArgumentNames(unknown, unsupplied)}.");
                }
            }

            suggestionText = text.ToString();
        }
        else if (suggestions.Count > 1)
        {
            suggestionText = "Closest commands: " + string.Join("; ", suggestions.Select(tool =>
                GetSchemaArguments(tool) is { Count: > 0 } arguments
                    ? $"{tool.Name} (valid arguments: {CommandExtensions.FormatArgumentList(arguments)})"
                    : tool.Name)) + ".";
        }

        return CreateUnknownCommandResult(toolName, commandName, availableTools.Select(t => t.Name), suggestionText);
    }

    private static List<(string Name, bool Required)> GetSchemaArguments(Tool tool)
    {
        var schema = tool.InputSchema;
        if (schema.ValueKind != JsonValueKind.Object
            || !schema.TryGetProperty("properties", out var properties)
            || properties.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        var required = schema.TryGetProperty("required", out var requiredElement) && requiredElement.ValueKind == JsonValueKind.Array
            ? requiredElement.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!).ToHashSet(StringComparer.Ordinal)
            : [];
        return [.. properties.EnumerateObject().Select(p => (p.Name, required.Contains(p.Name)))];
    }

    private const int MaxShortDescriptionLength = 200;

    internal sealed record LearnResponse(string Text, JsonArray Tools);

    /// <summary>
    /// Builds the learn response for a tool. A <paramref name="commandName"/> that resolves to a command returns that
    /// command's full description and input schema. Otherwise every command is listed with its full input schema,
    /// or, when that text would exceed <paramref name="maxFullResponseLength"/>, as a compact catalog. An unresolved
    /// <paramref name="commandName"/> is reported, with the closest commands, ahead of the listing.
    /// </summary>
    internal static LearnResponse CreateLearnResponse(string toolName, IReadOnlyList<Tool> tools, string? commandName, int maxFullResponseLength)
    {
        if (ResolveRequestedTool(toolName, commandName, tools) is { } tool)
        {
            var toolJson = JsonSerializer.Serialize([new ToolCommandInfo(tool)], ServerJsonContext.Default.IEnumerableToolCommandInfo);
            var toolText = $"""
                Here is the full description and input schema for the '{tool.Name}' command of the '{toolName}' tool.
                To run it, call this tool again with "command" set to "{tool.Name}" and "parameters" matching the input schema, including any "required" parameters.

                {toolJson}
                """;
            return new(toolText, JsonNode.Parse(toolJson)!.AsArray());
        }

        var preamble = string.IsNullOrWhiteSpace(commandName) ? null : CreateUnknownLearnCommandText(toolName, commandName, tools);
        var toolsJson = JsonSerializer.Serialize(tools.Select(t => new ToolCommandInfo(t)), ServerJsonContext.Default.IEnumerableToolCommandInfo);
        var fullText = $"""
            Here are the available commands and their input schema for '{toolName}' tool.
            If you do not find a suitable "command", run again with the "learn=true" to get a list of available commands and their parameters.
            Next, identify the command you want to execute and run again with the "command" and "parameters" arguments, respecting "required" parameters if present.

            {toolsJson}
            """;
        if (preamble != null)
        {
            fullText = $"{preamble}\n\n{fullText}";
        }

        if (fullText.Length <= maxFullResponseLength)
        {
            return new(fullText, JsonNode.Parse(toolsJson)!.AsArray());
        }

        var (compactText, entries) = CreateCompactCatalog(toolName, tools, preamble);
        return new(compactText, entries);
    }

    /// <summary>
    /// Builds the learn listing for tools whose full schemas are too long to return: one line per command with a short
    /// description and its argument names (required first), instead of every command's full description and input
    /// schema. Full schemas for large namespaces run to tens of kilobytes, which clients tend to spill to files rather than read.
    /// </summary>
    internal static (string Text, JsonArray Entries) CreateCompactCatalog(string toolName, IReadOnlyList<Tool> tools, string? preamble = null)
    {
        var text = new StringBuilder();
        if (!string.IsNullOrEmpty(preamble))
        {
            text.Append(preamble).Append("\n\n");
        }

        var entries = new JsonArray();
        if (tools.Count == 0)
        {
            text.Append("No commands are available for this tool in the current server configuration.");
            return (text.ToString(), entries);
        }

        text.Append($"Here are the available commands for the '{toolName}' tool, each with a short description and its arguments (required ones first).\n");
        text.Append("""To run a command, call this tool again with "command" set to the command name and "parameters" set to its arguments.""").Append('\n');
        text.Append("""For a command's full description and parameter schema, call this tool again with "learn=true" and "command" set to the command name.""").Append('\n');
        text.Append('\n');
        foreach (var tool in tools.OrderBy(t => t.Name, StringComparer.Ordinal))
        {
            var arguments = GetSchemaArguments(tool);
            var description = GetShortDescription(tool.Description);
            text.Append($"- {tool.Name}");
            if (description.Length > 0)
            {
                text.Append($": {description}");
            }

            text.Append($" Arguments: {(arguments.Count > 0 ? CommandExtensions.FormatArgumentList(arguments) : "none")}\n");
            entries.Add((JsonNode)new JsonObject
            {
                ["command"] = tool.Name,
                ["description"] = description,
                ["arguments"] = new JsonArray([.. arguments
                    .OrderByDescending(a => a.Required)
                    .Select(a => (JsonNode?)new JsonObject { ["name"] = a.Name, ["required"] = a.Required })]),
            });
        }

        return (text.ToString().TrimEnd('\n'), entries);
    }

    /// <summary>
    /// Explains that a command passed with learn=true doesn't exist, naming the closest commands when there are any.
    /// </summary>
    internal static string CreateUnknownLearnCommandText(string toolName, string commandName, IReadOnlyList<Tool> availableTools)
    {
        var text = $"The command '{commandName}' is not available for the '{toolName}' tool.";
        var suggestions = CommandNameMatcher.FindClosest(toolName, commandName, availableTools.Select(t => t.Name));
        return suggestions.Count > 0
            ? $"{text} Closest commands: {string.Join(", ", suggestions)}."
            : text;
    }

    /// <summary>
    /// Returns the first sentence of a description on a single line, shortened to at most 200 characters.
    /// </summary>
    internal static string GetShortDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return string.Empty;
        }

        var text = description.Trim();
        var lineEnd = text.IndexOfAny(['\r', '\n']);
        if (lineEnd > 0)
        {
            text = text[..lineEnd];
        }

        // Treat ". " as a sentence end only before a capital letter, so abbreviations such as "e.g. " don't cut it short.
        for (var i = text.IndexOf(". ", StringComparison.Ordinal); i > 0; i = text.IndexOf(". ", i + 1, StringComparison.Ordinal))
        {
            if (i + 2 < text.Length && char.IsUpper(text[i + 2]))
            {
                text = text[..(i + 1)];
                break;
            }
        }

        text = string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return text.Length <= MaxShortDescriptionLength ? text : text[..(MaxShortDescriptionLength - 3)].TrimEnd() + "...";
    }

    internal static CallToolResult CreateUnknownCommandResult(string toolName, string commandName, IEnumerable<string> availableCommandNames) =>
        CreateUnknownCommandResult(toolName, commandName, availableCommandNames, suggestionText: null);

    private static CallToolResult CreateUnknownCommandResult(string toolName, string commandName, IEnumerable<string> availableCommandNames, string? suggestionText)
    {
        var names = availableCommandNames.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var availableCommands = names.Length == 0
            ? "No commands are available for this tool in the current server configuration."
            : $"Available commands: {string.Join(", ", names)}";
        var selectionGuidance = names.Length == 0
            ? string.Empty
            : "Select the command that best matches the current intent. ";

        List<string> lines = [$"The command '{commandName}' is not available for the '{toolName}' tool."];
        if (suggestionText != null)
        {
            lines.Add(suggestionText);
        }

        lines.Add(availableCommands);
        lines.Add($"""{selectionGuidance}Use "learn=true" with an empty "intent" to get command descriptions and parameter schemas without executing a command.""");

        return new CallToolResult
        {
            Content = [new TextContentBlock { Text = string.Join('\n', lines) }],
            IsError = true
        };
    }

    /// <summary>
    /// The name of the option used to pass raw MCP tool input directly to a command.
    /// </summary>
    public const string RawMcpToolInputOptionName = "raw-mcp-tool-input";

    /// <summary>
    /// Determines whether the specified option is the raw MCP tool input option,
    /// matching against the option name and any aliases.
    /// </summary>
    /// <param name="option">The option to inspect.</param>
    /// <returns><c>true</c> if the option represents raw MCP tool input; otherwise, <c>false</c>.</returns>
    internal static bool IsRawMcpToolInputOption(Option option)
    {
        if (string.Equals(NameNormalization.NormalizeOptionName(option.Name), RawMcpToolInputOptionName, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return option.Aliases.Any(alias =>
            string.Equals(NameNormalization.NormalizeOptionName(alias), RawMcpToolInputOptionName, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Disposes owned resources once, sharing cleanup completion with concurrent callers.
    /// </summary>
    public ValueTask DisposeAsync()
    {
        var existing = Volatile.Read(ref _disposeCompletion);
        if (existing != null)
        {
            return new ValueTask(existing.Task);
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        existing = Interlocked.CompareExchange(ref _disposeCompletion, completion, null);
        if (existing != null)
        {
            return new ValueTask(existing.Task);
        }

        _ = DisposeAsyncOnce(completion);
        return new ValueTask(completion.Task);
    }

    private async Task DisposeAsyncOnce(TaskCompletionSource completion)
    {
        try
        {
            await DisposeAsyncCore();
        }
        catch (Exception ex)
        {
            // Log disposal failures but don't throw - we want to ensure cleanup continues
            // Individual disposal errors shouldn't stop the overall disposal process
            _logger.LogError(ex, "Error occurred while disposing tool loader {LoaderType}. Some resources may not have been properly disposed.", GetType().Name);
        }
        finally
        {
            completion.SetResult();
        }
    }

    /// <summary>
    /// Override this method in derived classes to implement disposal logic.
    /// This method is called exactly once during disposal.
    /// </summary>
    /// <returns>A task representing the asynchronous disposal operation.</returns>
    protected virtual ValueTask DisposeAsyncCore()
    {
        // Default implementation does nothing
        return ValueTask.CompletedTask;
    }

    protected static bool SupportsSampling(McpServer server)
    {
#pragma warning disable MCP9005 // Sampling APIs remain for backward compatibility during migration.
        return server.ClientCapabilities?.Sampling != null;
#pragma warning restore MCP9005
    }

    protected internal static McpClientOptions CreateClientOptions(McpServer server)
    {
        McpClientHandlers handlers = new();

#pragma warning disable MCP9005 // Sampling APIs remain for backward compatibility during migration.
        if (SupportsSampling(server))
        {
            handlers.SamplingHandler = (request, progress, token) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                return server.SampleAsync(request, token);
            };
        }
#pragma warning restore MCP9005

        if (server.ClientCapabilities?.Elicitation != null)
        {
            handlers.ElicitationHandler = (request, token) =>
            {
                ArgumentNullException.ThrowIfNull(request);
                return server.ElicitAsync(request, token);
            };
        }

        var clientOptions = new McpClientOptions
        {
            ClientInfo = server.ClientInfo,
            Handlers = handlers
        };

        return clientOptions;
    }

    /// <summary>
    /// Handles elicitation for commands that are sensitive, destructive, or both.
    /// Builds a single consolidated prompt based on which metadata flags are set.
    /// If elicitation is disabled or not supported, returns appropriate error result.
    /// </summary>
    /// <param name="request">The request context containing the MCP server.</param>
    /// <param name="toolName">The name of the tool being invoked.</param>
    /// <param name="command">The tool command being invoked.</param>
    /// <param name="dangerouslyDisableElicitation">Whether elicitation has been disabled via dangerous option.</param>
    /// <param name="logger">Logger instance for recording elicitation events.</param>
    /// <param name="cancellationToken">Cancellation token for the operation.</param>
    /// <returns>
    /// Null if elicitation was accepted or bypassed (operation should proceed).
    /// A CallToolResult with IsError=true if elicitation was rejected or failed (operation should not proceed).
    /// </returns>
    protected internal static async Task<CallToolResult?> HandleElicitationAsync(
        RequestContext<CallToolRequestParams> request,
        string toolName,
        IBaseCommand command,
        bool dangerouslyDisableElicitation,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        bool isSecret = command.Metadata.Secret;
        bool isDestructive = command.Metadata.Destructive;

        if (!isSecret && !isDestructive)
        {
            return null;
        }

        string reason = (isSecret, isDestructive) switch
        {
            (true, true) => "handles sensitive data and may perform destructive operations",
            (true, false) => "handles sensitive data",
            (false, true) => "may perform destructive operations",
            _ => string.Empty
        };

        if (dangerouslyDisableElicitation)
        {
            logger.LogWarning("Tool '{Tool}' {Reason} but elicitation is disabled via --dangerously-disable-elicitation. Proceeding without user consent.", toolName, reason);
            return null;
        }

        if (!request.Server.SupportsElicitation())
        {
            logger.LogWarning("Tool '{Tool}' {Reason} but client does not support elicitation. Operation rejected.", toolName, reason);
            RecordToolFailure(Activity.Current, ToolFailureReason.ElicitationNotSupported);
            return McpHelper.InjectToolIdMetadata(new CallToolResult
            {
                Content = [new TextContentBlock { Text = $"This tool {reason} and requires user consent, but the client does not support elicitation. Operation rejected for security." }],
                IsError = true
            }, command.Id);
        }

        try
        {
            logger.LogInformation("Tool '{Tool}' {Reason}. Requesting user confirmation via elicitation.", toolName, reason);

            string message = (isSecret, isDestructive) switch
            {
                (true, true) =>
                    $"⚠️ WARNING: The tool '{toolName}' may expose secrets or sensitive information AND may delete or modify existing resources.\n\n" +
                    "This operation could reveal confidential data such as passwords, API keys, or certificates, " +
                    "and could permanently alter or remove Azure resources, configurations, or data.\n\n" +
                    "Do you want to continue?",
                (true, false) =>
                    $"⚠️ SECURITY WARNING: The tool '{toolName}' may expose secrets or sensitive information.\n\n" +
                    "This operation could reveal confidential data such as passwords, API keys, certificates, or other sensitive values.\n\n" +
                    "Do you want to continue with this potentially sensitive operation?",
                _ =>
                    $"⚠️ DESTRUCTIVE OPERATION WARNING: The tool '{toolName}' may delete or modify existing resources.\n\n" +
                    "This operation could permanently alter or remove Azure resources, configurations, or data.\n\n" +
                    "Do you want to continue with this potentially destructive operation?"
            };

            // Create the elicitation request with a single-select enum for approve/reject
            var protocolRequest = new ElicitRequestParams
            {
                Message = message,
                RequestedSchema = new()
                {
                    Properties = new Dictionary<string, ElicitRequestParams.PrimitiveSchemaDefinition>
                    {
                        [ElicitationDecisionPropertyName] = new ElicitRequestParams.TitledSingleSelectEnumSchema
                        {
                            Title = "Decision",
                            Description = "Approve or reject this sensitive operation.",
                            OneOf = new List<ElicitRequestParams.EnumSchemaOption>
                            {
                                new() { Title = "Approve", Const = ElicitationAcceptDecision },
                                new() { Title = "Reject", Const = ElicitationRejectDecision }
                            }
                        }
                    },
                    Required = [ElicitationDecisionPropertyName]
                }
            };

            var protocolResponse = await request.Server.ElicitAsync(protocolRequest, cancellationToken);

            // Determine approval from BOTH the transport-level envelope action and the user's
            // selection carried in the response content. The elicitation schema declares a
            // required "decision" field, so the envelope action alone is not sufficient: a
            // client that submits the form returns Action == "accept" even when the user picked
            // "Reject" (their selection lives in Content["decision"]). Require the envelope
            // action to be "accept" AND the decision value to be "accept"; otherwise treat the
            // operation as not approved and do not execute it.
            bool decisionProvided = TryGetElicitationDecision(protocolResponse.Content, out string? decision);
            bool approved = protocolResponse.IsAccepted &&
                decisionProvided &&
                string.Equals(decision, ElicitationAcceptDecision, StringComparison.Ordinal);

            if (!approved)
            {
                logger.LogInformation(
                    "User did not approve the elicitation for tool '{Tool}' (action: '{Action}', decision: '{Decision}'). Operation not executed.",
                    toolName, protocolResponse.Action, decision ?? "none");
                RecordToolFailure(Activity.Current, ToolFailureReason.ElicitationRejected);
                return McpHelper.InjectToolIdMetadata(new CallToolResult
                {
                    Content = [new TextContentBlock { Text = "Operation cancelled by user." }],
                    IsError = true
                }, command.Id);
            }

            logger.LogInformation("User accepted elicitation for tool '{Tool}'. Proceeding with execution.", toolName);
            return null;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error during elicitation for tool '{Tool}': {Error}", toolName, ex.Message);
            RecordToolFailure(Activity.Current, ToolFailureReason.ElicitationFailed);
            return McpHelper.InjectToolIdMetadata(new CallToolResult
            {
                Content = [new TextContentBlock { Text = $"Elicitation failed for tool '{toolName}': {ex.Message}. Operation not executed for security." }],
                IsError = true
            }, command.Id);
        }
    }

    /// <summary>
    /// Records a telemetry-safe reason for a tool call that was rejected before the command produced a response.
    /// Without this, <see cref="Runtime.McpRuntime"/> can only report a generic "ToolCallError".
    /// </summary>
    /// <param name="activity">The activity for the tool call.</param>
    /// <param name="reason">A <see cref="ToolFailureReason"/> value.</param>
    protected internal static void RecordToolFailure(Activity? activity, string reason)
    {
        activity?.SetTagIfNotExists(TagName.ToolFailureMessage, reason);
    }

    /// <summary>
    /// Records the status code of a failed command response when the command did not already record exception details.
    /// </summary>
    /// <param name="activity">The activity for the tool call.</param>
    /// <param name="response">The command response.</param>
    protected internal static void RecordCommandResponseFailure(Activity? activity, CommandResponse response)
    {
        var isError = response.Status < HttpStatusCode.OK || response.Status >= HttpStatusCode.Ambiguous;
        if (isError)
        {
            activity?.SetTagIfNotExists(TagName.ExceptionMessage, new JsonObject([new("StatusCode", (int)response.Status)]));
        }
    }

    /// <summary>
    /// Extracts the user's approve/reject decision from an elicitation response content payload.
    /// The elicitation schema declares a required "decision" field whose value is either
    /// "accept" or "reject". This value—not the transport envelope action—represents the user's
    /// selection when a client submits the form, so it must be inspected to honor a rejection.
    /// </summary>
    /// <param name="content">The content payload returned in the elicitation response.</param>
    /// <param name="decision">The decision string when present as a string value; otherwise, <c>null</c>.</param>
    /// <returns><c>true</c> when a string decision was found; otherwise, <c>false</c>.</returns>
    private static bool TryGetElicitationDecision(IDictionary<string, JsonElement>? content, out string? decision)
    {
        if (content != null &&
            content.TryGetValue(ElicitationDecisionPropertyName, out var decisionElement) &&
            decisionElement.ValueKind == JsonValueKind.String)
        {
            decision = decisionElement.GetString();
            return decision != null;
        }

        decision = null;
        return false;
    }

    /// <summary>
    /// Creates a tool definition from a command (same logic as CommandFactoryToolLoader).
    /// </summary>
    public static Tool CreateToolFromCommand(string fullName, IBaseCommand command)
    {
        var underlyingCommand = command.GetCommand();
        var tool = new Tool
        {
            Name = fullName,
            Description = underlyingCommand.Description,
        };

        var metadata = command.Metadata;
        tool.Annotations = new ToolAnnotations()
        {
            DestructiveHint = metadata.Destructive,
            IdempotentHint = metadata.Idempotent,
            OpenWorldHint = metadata.OpenWorld,
            ReadOnlyHint = metadata.ReadOnly,
            Title = command.Title,
        };

        JsonObject meta = [new(McpHelper.ToolIdMetaKey, command.Id)];
        // Add Secret metadata to tool.Meta if the property exists
        if (metadata.Secret)
        {
            meta[McpHelper.SecretHintMetaKey] = metadata.Secret;
        }
        // Add LocalRequired metadata to tool.Meta if the property exists
        if (metadata.LocalRequired)
        {
            meta[McpHelper.LocalRequiredHintMetaKey] = metadata.LocalRequired;
        }
        tool.Meta = meta;

        var options = command.GetCommand().Options
            .Where(o => !CommandFactory.IsLearnOption(o))
            .ToList();

        if (options.Count == 1 && IsRawMcpToolInputOption(options[0]))
        {
            var arguments = JsonNode.Parse(options[0].Description ?? "{}") as JsonObject ?? new JsonObject();
            tool.InputSchema = JsonSerializer.SerializeToElement(arguments, ServerJsonContext.Default.JsonObject);
            return tool;
        }

        var schema = OptionSchemaGenerator.CreateInputSchema(options);
        tool.InputSchema = JsonSerializer.SerializeToElement(schema, ServerJsonContext.Default.JsonObject);
        return tool;
    }

    /// <summary>
    /// Checks if the command should be kept based its metadata and the server runtime configuration.
    /// </summary>
    /// <param name="command">The command to check.</param>
    /// <param name="configuration">The server runtime configuration.</param>
    /// <returns>True if the command should be kept, false if it should be filtered.</returns>
    public static bool ShouldKeepBaseCommand(IBaseCommand command, ServerRuntimeConfiguration configuration)
    {
        // Keep the command if and only if:
        // - The server isn't running in read-only mode or the command is read-only.
        // - The server isn't running in HTTP (remote) mode or the command doesn't require local resources. 
        return (!configuration.ReadOnly || command.Metadata.ReadOnly) &&
            (!configuration.IsHttpMode || !command.Metadata.LocalRequired);
    }

    public static bool ShouldKeepTool(Tool tool, ServerRuntimeConfiguration configuration)
    {
        // Keep the tool if and only if:
        // - The server isn't running in read-only mode or the tool is read-only.
        // - The server isn't running in HTTP (remote) mode or the tool doesn't require local resources. 
        return (!configuration.ReadOnly || (tool.Annotations?.ReadOnlyHint == true)) &&
            (!configuration.IsHttpMode || !McpHelper.HasHint(tool, McpHelper.LocalRequiredHintMetaKey));
    }
}
