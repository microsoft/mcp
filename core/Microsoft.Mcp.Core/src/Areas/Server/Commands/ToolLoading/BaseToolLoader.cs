// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.
// cspell:ignore Mrtr

using System.CommandLine;
using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Identity.Web;
using Microsoft.Mcp.Core.Areas.Server.Models;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Extensions;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Models;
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
        return [.. properties.EnumerateObject()
            .Select(p => (Name: p.Name, Required: required.Contains(p.Name)))
            .OrderByDescending(a => a.Required)];
    }

    private const int MaxShortDescriptionLength = 200;

    internal sealed record LearnResponse(string Text, JsonArray Tools, string? UnknownCommandMessage = null);

    /// <summary>
    /// Builds the learn response for a tool. A <paramref name="commandName"/> that resolves to a command returns that
    /// command's full description and input schema. Otherwise every command is listed with its full input schema,
    /// or, when that text would exceed <paramref name="maxFullResponseLength"/>, as a compact catalog. An unresolved
    /// <paramref name="commandName"/> is reported ahead of the listing.
    /// </summary>
    internal static LearnResponse CreateLearnResponse(string toolName, IReadOnlyList<Tool> tools, string? commandName, int? maxFullResponseLength)
    {
        if (tools.FirstOrDefault(t => string.Equals(t.Name, commandName, StringComparison.OrdinalIgnoreCase)) is { } tool)
        {
            var toolJson = JsonSerializer.Serialize([new ToolCommandInfo(tool)], ServerJsonContext.Default.IEnumerableToolCommandInfo);
            var toolText = $"""
                Here is the full description and input schema for the '{tool.Name}' command of the '{toolName}' tool.
                To run it, call this tool again with "command" set to "{tool.Name}" and "parameters" matching the input schema, including any "required" parameters.

                {toolJson}
                """;
            return new(toolText, JsonNode.Parse(toolJson)!.AsArray());
        }

        var preamble = string.IsNullOrWhiteSpace(commandName)
            ? null
            : $"The command '{commandName}' is not available for the '{toolName}' tool.";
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

        if (maxFullResponseLength is not int limit || fullText.Length <= limit)
        {
            return new(fullText, JsonNode.Parse(toolsJson)!.AsArray(), preamble);
        }

        var (compactText, entries) = CreateCompactCatalog(toolName, tools, preamble);
        return new(compactText, entries, preamble);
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

            text.Append(" Arguments: ")
                .Append(arguments.Count > 0 ? string.Join(", ", arguments.Select(a => a.Required ? $"{a.Name} (required)" : a.Name)) : "none")
                .Append('\n');
            entries.Add((JsonNode)new JsonObject
            {
                ["command"] = tool.Name,
                ["description"] = description,
                ["arguments"] = new JsonArray([.. arguments
                    .Select(a => (JsonNode?)new JsonObject { ["name"] = a.Name, ["required"] = a.Required })]),
            });
        }

        return (text.ToString().TrimEnd('\n'), entries);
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

    internal static CallToolResult CreateUnknownCommandResult(string toolName, string commandName, IEnumerable<string> availableCommandNames)
    {
        var names = availableCommandNames.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var availableCommands = names.Length == 0
            ? "No commands are available for this tool in the current server configuration."
            : $"Available commands: {string.Join(", ", names)}";
        var selectionGuidance = names.Length == 0
            ? string.Empty
            : "Select the command that best matches the current intent. ";

        return new CallToolResult
        {
            Content =
            [
                new TextContentBlock
                {
                    Text = $"""
                        The command '{commandName}' is not available for the '{toolName}' tool.
                        {availableCommands}
                        {selectionGuidance}Use "learn=true" with an empty "intent" to get command descriptions and parameter schemas without executing a command.
                        """
                }
            ],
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
    /// Structured-content commands require confirmation even when dangerous bypass is configured.
    /// </summary>
    /// <param name="request">The request context containing the MCP server.</param>
    /// <param name="toolName">The name of the tool being invoked.</param>
    /// <param name="command">The tool command being invoked.</param>
    /// <param name="dangerouslyDisableElicitation">Whether elicitation has been disabled via dangerous option.</param>
    /// <param name="logger">Logger instance for recording elicitation events.</param>
    /// <param name="cancellationToken">Cancellation token for the operation.</param>
    /// <param name="commandContext">The server-owned execution context for structured commands.</param>
    /// <param name="commandOptions">Successfully parsed command options, including effective defaults.</param>
    /// <param name="isHttpMode">Whether the host is running the HTTP transport.</param>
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
        CancellationToken cancellationToken,
        CommandContext? commandContext = null,
        ParseResult? commandOptions = null,
        bool isHttpMode = false)
    {
        bool isSecret = command.Metadata.Secret;
        bool isDestructive = command.Metadata.Destructive;
        bool structuredOnly = command is IStructuredContentCommand;

        if (!isSecret && !isDestructive && !structuredOnly)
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
            if (structuredOnly)
            {
                return StructuredContentPolicy.Failure(command, "ConfirmationUnavailable", "authorization",
                    "Mandatory confirmation cannot be disabled for this command.", "confirmation");
            }

            logger.LogWarning("Tool '{Tool}' {Reason} but elicitation is disabled via --dangerously-disable-elicitation. Proceeding without user consent.", toolName, reason);
            return null;
        }

        // Modern HTTP is stateless even when the SDK exposes capabilities on the server instance.
        bool stateless = structuredOnly && (request.Server.ClientCapabilities is null
            || (isHttpMode && StructuredContentPolicy.UsesPerRequestCapabilities(request)));
        if (stateless && (!request.Server.IsMrtrSupported
            || commandContext is null || commandOptions is null))
        {
            return StructuredContentPolicy.Failure(command, "ConfirmationUnavailable", "authorization",
                "Mandatory stateless confirmation requires protected continuation support.", "confirmation");
        }

        if (structuredOnly && StructuredContentPolicy.GetClientCapabilities(request)?.Elicitation?.Form == null)
        {
            return StructuredContentPolicy.Failure(command, "ConfirmationUnavailable", "authorization",
                "The client must support form confirmation for this command.", "confirmation");
        }

        if (!stateless && !request.Server.SupportsElicitation())
        {
            if (structuredOnly)
            {
                return StructuredContentPolicy.Failure(command, "ConfirmationUnavailable", "authorization",
                    "The client must support confirmation for this command.", "confirmation");
            }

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
            var protector = stateless ? request.Services?.GetService<IContinuationProtector>() : null;
            if (stateless && protector is null)
            {
                return StructuredContentPolicy.Failure(command, "ConfirmationUnavailable", "authorization",
                    "Mandatory stateless confirmation requires protected continuation support.", "confirmation");
            }

            string? caller = null;
            if (stateless)
            {
                if (request.User?.Identity?.IsAuthenticated != true
                    || !Guid.TryParse(request.User.GetTenantId(), out var tenant)
                    || !Guid.TryParse(request.User.GetObjectId(), out var objectId))
                {
                    return StructuredContentPolicy.Failure(command, "ConfirmationUnavailable", "authentication",
                        "Authenticated tenant and caller identity are required.", "confirmation");
                }

                caller = $"{tenant:D}:{objectId:D}";
            }

            CommandConfirmation? prepared = null;
            if (command is IStructuredContentCommand contract && commandContext is not null && commandOptions is not null)
            {
                prepared = await contract.PrepareConfirmationAsync(commandContext, commandOptions, cancellationToken);
            }

            if (stateless && prepared is null)
            {
                return StructuredContentPolicy.Failure(command, "ConfirmationUnavailable", "authorization",
                    "The command cannot prepare bound stateless confirmation.", "confirmation");
            }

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
                Message = prepared?.Message ?? message,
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

            var protocolResponse = stateless
                ? ResolveStatelessConfirmation(request, command, (IStructuredContentCommand)command,
                    protector!, prepared!, caller!, protocolRequest)
                : await request.Server.ElicitAsync(protocolRequest, cancellationToken);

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
                if (structuredOnly)
                {
                    return StructuredContentPolicy.Failure(command, "ConfirmationDeclined", "authorization",
                        "The command was not explicitly approved.", "confirmation");
                }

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
        catch (InputRequiredException) when (structuredOnly)
        {
            throw;
        }
        catch (CommandValidationException ex) when (structuredOnly)
        {
            var unavailable = (int)ex.StatusCode >= 500;
            RecordToolFailure(Activity.Current, unavailable ? ToolFailureReason.ElicitationFailed : ToolFailureReason.InvalidArguments);
            return StructuredContentPolicy.Failure(command, ex.Code, unavailable ? "internal" : "validation",
                unavailable ? "The command preparation is unavailable." : "The command arguments are invalid.",
                unavailable ? "configuration" : "validation");
        }
        catch (Exception ex)
        {
            if (structuredOnly)
            {
                logger.LogWarning("Confirmation failed for structured command '{CommandId}'.", command.Id);
                return StructuredContentPolicy.Failure(command, "ConfirmationUnavailable", "authorization",
                    "Confirmation could not be obtained.", "confirmation");
            }

            logger.LogError(ex, "Error during elicitation for tool '{Tool}': {Error}", toolName, ex.Message);
            RecordToolFailure(Activity.Current, ToolFailureReason.ElicitationFailed);
            return McpHelper.InjectToolIdMetadata(new CallToolResult
            {
                Content = [new TextContentBlock { Text = $"Elicitation failed for tool '{toolName}': {ex.Message}. Operation not executed for security." }],
                IsError = true
            }, command.Id);
        }
    }

    private static ElicitResult ResolveStatelessConfirmation(
        RequestContext<CallToolRequestParams> request,
        IBaseCommand command,
        IStructuredContentCommand contract,
        IContinuationProtector protector,
        CommandConfirmation prepared,
        string caller,
        ElicitRequestParams prompt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prepared.Message);
        ArgumentException.ThrowIfNullOrWhiteSpace(prepared.Scope);
        var scope = new JsonObject
        {
            ["commandId"] = command.Id,
            ["operation"] = prepared.Scope,
            ["prompt"] = prepared.Message
        };
        var binding = new ContinuationBinding(
            $"{contract.RequiredExtension}.confirmation.v{contract.StructuredContentVersion}",
            caller, scope.ToJsonString());
        var parameters = request.Params;
        if (parameters.RequestState is null)
        {
            if (parameters.InputResponses is { Count: > 0 })
            {
                throw new CryptographicException("Confirmation responses require protected request state.");
            }

            string inputId = Guid.NewGuid().ToString("N");
            var state = JsonSerializer.SerializeToElement(
                new JsonObject { ["confirmationId"] = inputId }, ServerJsonContext.Default.JsonObject);
            throw new InputRequiredException(
                inputRequests: new Dictionary<string, InputRequest>
                {
                    [inputId] = InputRequest.ForElicitation(prompt)
                },
                requestState: protector.Protect(state, binding, prepared.CredentialExpiresOn).Token);
        }

        var restored = protector.Unprotect(parameters.RequestState, binding);
        if (restored.ValueKind != JsonValueKind.Object
            || !restored.TryGetProperty("confirmationId", out var identifier)
            || identifier.ValueKind != JsonValueKind.String
            || identifier.GetString() is not string expectedId
            || parameters.InputResponses is not { Count: 1 }
            || !parameters.InputResponses.TryGetValue(expectedId, out var response))
        {
            throw new CryptographicException("The confirmation response does not match its protected request.");
        }

        return response.Deserialize(InputResponse.ElicitResultJsonTypeInfo)
            ?? throw new CryptographicException("The confirmation response is invalid.");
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
