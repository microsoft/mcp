// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Frozen;
using System.CommandLine;
using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Mcp.Core.Areas.Server.Commands.Discovery;
using Microsoft.Mcp.Core.Areas.Server.Models;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Models;
using Microsoft.Mcp.Core.Models.Command;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;

/// <summary>
/// A tool loader that exposes command groups as hierarchical namespace tools with direct in-process execution.
/// Provides the same functionality as <see cref="ServerToolLoader"/> but without spawning child azmcp processes.
/// Supports learn functionality for progressive discovery of commands within each namespace.
/// </summary>
/// <param name="contextAccessor">The singleton accessor shared with services executing command work.</param>
/// <param name="commandFactory">The factory supplying ordinary or consolidated command groups.</param>
/// <param name="configuration">The server's filtering, transport, consent, and output settings.</param>
/// <param name="logger">The logger for discovery, sampling, and command execution.</param>
/// <param name="applyFilter">Whether to apply ignored-group and configured namespace filters.</param>
/// <remarks>
/// Discovery, learn responses, sampling callbacks, and elicitation run without a new execution
/// scope. When a request or sampling result selects a real command, the loader scopes that
/// command's awaited execution using its original namespace, not the displayed group name.
/// </remarks>
public sealed class NamespaceToolLoader(
    ICommandContextAccessor contextAccessor,
    ICommandFactory commandFactory,
    IOptions<ServerRuntimeConfiguration> configuration,
    ILogger<NamespaceToolLoader> logger,
    bool applyFilter = true) : BaseToolLoader(logger)
{
    private readonly ICommandContextAccessor _contextAccessor = contextAccessor ?? throw new ArgumentNullException(nameof(contextAccessor));
    private readonly ICommandFactory _commandFactory = commandFactory ?? throw new ArgumentNullException(nameof(commandFactory));
    private readonly IOptions<ServerRuntimeConfiguration> _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));

    private readonly Lazy<(
        IReadOnlyList<string> Names,
        FrozenDictionary<string, Func<IReadOnlyList<Tool>>> ToolLists)> _namespaceCatalog = new(() =>
    {
        IEnumerable<CommandGroup> allSubGroups = commandFactory.RootGroup.SubGroup;

        if (applyFilter)
        {
            allSubGroups = allSubGroups
                .Where(group => !DiscoveryConstants.IgnoredCommandGroups.Contains(group.Name, StringComparer.OrdinalIgnoreCase))
                .Where(group => configuration.Value.Namespace == null ||
                               configuration.Value.Namespace.Length == 0 ||
                               configuration.Value.Namespace.Contains(group.Name, StringComparer.OrdinalIgnoreCase));
        }

        IReadOnlyList<string> names = [.. allSubGroups.Select(group => group.Name)];
        return (names, names.ToFrozenDictionary(
            name => name,
            name => CreateChildToolListAccessor(commandFactory, configuration, logger, name),
            StringComparer.OrdinalIgnoreCase));
    });

    private ListToolsResult? _cachedListToolsResult;
    private bool StructuredOutputEnabled => _configuration.Value.StructuredOutputMode != null;

    private const string ToolCallProxyInputSchema = """
        {
          "type": "object",
          "properties": {
            "command": {
              "type": "string",
              "description": "The name of the command to call."
            },
            "parameters": {
              "type": "object",
              "description": "A key/value pair of parameters names and values to pass to the command."
            }
          },
          "additionalProperties": false
        }
        """;

    private static readonly HashSet<string> s_metaKeys = new(StringComparer.OrdinalIgnoreCase) { "intent", "command", "learn", "parameters" };

    private static readonly JsonElement s_toolSchema = JsonSerializer.Deserialize("""
        {
            "type": "object",
            "properties": {
            "intent": {
                "type": "string",
                "description": "The intent of the operation to perform."
            },
            "command": {
                "type": "string",
                "description": "The command to execute against the specified tool."
            },
            "parameters": {
                "type": "object",
                "description": "The parameters to pass to the tool command."
            },
            "learn": {
                "type": "boolean",
                "description": "To learn about the tool's commands and their parameters. Also set \"command\" to get the full parameter schema of one command.",
                "default": false
            }
            },
            "required": ["intent"],
            "additionalProperties": false
        }
        """, ServerJsonContext.Default.JsonElement);

    public override ValueTask<ListToolsResult> ListToolsHandler(RequestContext<ListToolsRequestParams> request, CancellationToken cancellationToken)
    {
        if (_cachedListToolsResult != null)
        {
            return ValueTask.FromResult(_cachedListToolsResult);
        }

        var namespaces = _namespaceCatalog.Value.Names;
        var allToolsResponse = new ListToolsResult
        {
            Tools = []
        };

        foreach (var namespaceName in namespaces)
        {
            var group = _commandFactory.RootGroup.SubGroup
                .First(g => string.Equals(g.Name, namespaceName, StringComparison.OrdinalIgnoreCase));

            if (_configuration.Value.ReadOnly && group.AllToolsInGroupMatch(meta => !meta.ReadOnly))
            {
                // If ReadOnly mode is enabled and all commands in the group are not read-only, skip exposing this namespace as a tool.
                continue;
            }

            if (_configuration.Value.IsHttpMode && group.AllToolsInGroupMatch(meta => meta.LocalRequired))
            {
                // If HTTP mode is enabled and all commands in the group are local-required, skip exposing this namespace as a tool.
                continue;
            }

            var tool = new Tool
            {
                Name = namespaceName,
                Description = CreateNamespaceToolDescription(group, _configuration.Value),
                InputSchema = s_toolSchema,
                OutputSchema = StructuredOutputEnabled ? AggregateStructuredOutput.NamespaceOutputSchema : null,
                Annotations = new ToolAnnotations()
                {
                    Title = group.Title ?? namespaceName,
                    DestructiveHint = group.ToolMetadata?.Destructive,
                    IdempotentHint = group.ToolMetadata?.Idempotent,
                    OpenWorldHint = group.ToolMetadata?.OpenWorld,
                    ReadOnlyHint = group.ToolMetadata?.ReadOnly,
                },
            };

            allToolsResponse.Tools.Add(tool);
        }

        // Cache the result
        _cachedListToolsResult = allToolsResponse;
        return ValueTask.FromResult(allToolsResponse);
    }

    /// <summary>
    /// Creates a namespace tool description that lists the exact command names the router accepts.
    /// </summary>
    /// <remarks>
    /// Without these names, agents guess CLI-style names such as "account get" on their first call
    /// instead of "storage_account_get". Names come from the command tree, not from per-namespace
    /// schema generation, so listing tools stays lazy.
    /// </remarks>
    internal static string CreateNamespaceToolDescription(CommandGroup group, ServerRuntimeConfiguration configuration)
    {
        var commandNames = CommandFactory.GetVisibleCommands(CommandFactory.CreateCommandDictionaryInner(group, string.Empty))
            .Where(kvp => !configuration.ReadOnly || kvp.Value.Command.Metadata.ReadOnly)
            .Where(kvp => !configuration.IsHttpMode || !kvp.Value.Command.Metadata.LocalRequired)
            .Select(kvp => kvp.Key)
            .ToList();

        var commandList = commandNames.Count == 0
            ? string.Empty
            : $"Command names (use exactly as written): {string.Join(", ", commandNames)}.{Environment.NewLine}";

        return group.Description + Environment.NewLine + Environment.NewLine +
            "This tool is a hierarchical MCP command router." + Environment.NewLine +
            commandList + """
            To invoke a command, set "command" and wrap its args in "parameters".
            Set "learn=true" to discover available sub commands, or "learn=true" with "command" to get one command's full parameter schema.
            """;
    }

    public override async ValueTask<CallToolResult> CallToolHandler(RequestContext<CallToolRequestParams> request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Params?.Name))
        {
            throw new ArgumentNullException(nameof(request.Params.Name), "Tool name cannot be null or empty.");
        }

        string tool = _namespaceCatalog.Value.Names.FirstOrDefault(namespaceName =>
            string.Equals(namespaceName, request.Params.Name, StringComparison.OrdinalIgnoreCase)) ?? request.Params.Name;
        var args = request.Params.Arguments;
        string? intent = null;
        string? command = null;
        bool learn = false;

        // In namespace mode, the name of the tool is also its IAreaSetup name.
        var activity = Activity.Current?.SetTag(TagName.IsServerCommandInvoked, false)
            // At this point the tool parameters is the namespace tool schema
            .SetTag(TagName.ToolParameters, McpHelper.CreateToolParametersTelemetry(request.Params.Arguments?.Keys));

        if (args != null)
        {
            if (args.TryGetValue("intent", out var intentElem) && intentElem.ValueKind == JsonValueKind.String)
            {
                intent = intentElem.GetString();
            }
            if (args.TryGetValue("learn", out var learnElem) && learnElem.ValueKind == JsonValueKind.True)
            {
                learn = true;
            }
            if (args.TryGetValue("command", out var commandElem) && commandElem.ValueKind == JsonValueKind.String)
            {
                command = commandElem.GetString();
            }
        }

        if (!learn && !string.IsNullOrEmpty(intent) && string.IsNullOrEmpty(command))
        {
            learn = true;
        }

        try
        {
            if (learn)
            {
                return await InvokeToolLearn(request, intent ?? "", tool, command, cancellationToken);
            }
            else if (!string.IsNullOrEmpty(tool) && !string.IsNullOrEmpty(command))
            {
                // We no longer spawn new processes to handle child tool invocations.
                // So, we have to update ToolName to represent the namespace's child tool name
                // rather than what is exposed to the user. The following inputs would
                // be routed here.  In both examples, the end-user's MCP client sees that we expose
                // a tool called "storage" and would invoke our "storage" tool.
                //
                // A) {
                //       "intent": "List storage blobs.",
                //       "command": "blob_list",
                //       "parameters": [ "--name", "foo", "--subscription-id", "bar" ]
                //    }
                //
                // This is the case where the LLM knows what tool should be executed, so it passes
                // in all the parameters required to execute the underlying Storage tool.
                //
                // B) {
                //       "intent": "List storage blobs.",
                //       "command": "blob_list",
                //       "parameters": []
                //       "learn": true
                //    }
                //
                // This command attempts to learn what the command "blob_list" entails by
                // invoking it with no parameters and "learn" == "true".  The command will
                // generally fail, providing the LLM with extra information it needs to pass
                // in for the command to succeed the next time.
                var toolParams = GetParametersFromArgs(args);
                return await InvokeChildToolAsync(
                    request,
                    intent ?? "",
                    tool,
                    command,
                    toolParams,
                    cancellationToken);
            }
        }
        catch (KeyNotFoundException ex)
        {
            _logger.LogError(ex, "Key not found while calling tool: {Tool}", tool);

            return new CallToolResult
            {
                Content =
                [
                    new TextContentBlock {
                        Text = $"""
                            The tool '{tool}.{command}' was not found or does not support the specified command.
                            Please ensure the tool name and command are correct.
                            If you want to learn about available tools, run again with the "learn=true" argument.
                            """
                    }
                ],
                IsError = true
            };
        }

        const string helpMessage = """
            The "command" parameter is required when not learning.
            Run again with the "learn" argument to get a list of available tools and their parameters.
            To learn about a specific tool, use the "command" argument with the name of the tool.
            """;
        return StructuredOutputHelper.CreateCallToolResult(
            _configuration.Value.StructuredOutputMode,
            () => helpMessage,
            () => AggregateStructuredOutput.CreateMessage(helpMessage),
            isError: false);
    }

    private async Task<CallToolResult> InvokeChildToolAsync(
        RequestContext<CallToolRequestParams> request,
        string? intent,
        string namespaceName,
        string command,
        IDictionary<string, JsonElement> parameters,
        CancellationToken cancellationToken)
    {
        var activity = Activity.Current;
        if (request.Params == null)
        {
            var content = new TextContentBlock
            {
                Text = "Cannot call tools with null parameters.",
            };

            _logger.LogWarning(content.Text);

            return new CallToolResult
            {
                Content = [content],
                IsError = true,
            };
        }

        IReadOnlyDictionary<string, CommandRegistration> namespaceCommands;
        try
        {
            namespaceCommands = _commandFactory.GroupCommands([namespaceName]);
            if (namespaceCommands == null)
            {
                activity?.SetTag(TagName.ToolArea, TagConstants.Unknown)
                    .SetTag(TagName.ToolName, TagConstants.Unknown);
                _logger.LogError("Failed to get commands for namespace: {Namespace}", namespaceName);
                return await InvokeToolLearn(request, intent, namespaceName, command: null, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            activity?.SetTag(TagName.ToolArea, TagConstants.Unknown)
                .SetTag(TagName.ToolName, TagConstants.Unknown);
            _logger.LogError(ex, "Exception thrown while getting commands for namespace: {Namespace}", namespaceName);
            return await InvokeToolLearn(request, intent, namespaceName, command: null, cancellationToken);
        }

        IBaseCommand? structuredCommand = null;
        try
        {
            var availableTools = GetChildToolList(request, namespaceName);
            if (availableTools.Count > 0)
            {
                activity?.SetTag(TagName.ToolArea, namespaceName);
            }
            else
            {
                activity?.SetTag(TagName.ToolArea, TagConstants.Unknown);
            }

            var requestedCommand = command;
            var resolvedTool = availableTools.FirstOrDefault(t => string.Equals(t.Name, command, StringComparison.OrdinalIgnoreCase));

            // Try one supported sampling correction without falling back to the full learn response.
            if (resolvedTool == null)
            {
                activity?.SetTag(TagName.ToolName, TagConstants.Unknown);
                _logger.LogWarning("Namespace {Namespace} does not have a command {Command}.", namespaceName, command);
                if (availableTools.Count == 0 || !SupportsSampling(request.Server) || string.IsNullOrWhiteSpace(intent))
                {
                    return CreateUnknownCommandResult(namespaceName, requestedCommand, availableTools.Select(t => t.Name));
                }

                var samplingResult = await GetCommandAndParametersFromIntentAsync(request, intent, namespaceName, availableTools, cancellationToken);
                resolvedTool = availableTools.FirstOrDefault(t => string.Equals(t.Name, samplingResult.commandName, StringComparison.OrdinalIgnoreCase));
                if (resolvedTool == null)
                {
                    return CreateUnknownCommandResult(namespaceName, requestedCommand, availableTools.Select(t => t.Name));
                }

                parameters = samplingResult.parameters;
            }

            command = resolvedTool.Name;

            // Here the parameters are now those for the tool call, instead of being the namespace parameters.
            activity?.SetTag(TagName.ToolParameters, McpHelper.CreateToolParametersTelemetry(parameters.Keys));

            await NotifyProgressAsync(request, $"Calling {namespaceName} {command}...", cancellationToken);

            if (!namespaceCommands.TryGetValue(command, out CommandRegistration? registration))
            {
                activity?.SetTag(TagName.ToolName, TagConstants.Unknown);
                _logger.LogError("Command {Command} found in tools but missing from namespace {Namespace} commands.", command, namespaceName);
                return CreateUnknownCommandResult(namespaceName, requestedCommand, availableTools.Select(t => t.Name));
            }

            IBaseCommand cmd = registration.Command;
            structuredCommand = cmd is IStructuredContentCommand ? cmd : null;
            var requirementsResult = structuredCommand != null
                ? StructuredContentPolicy.Validate(request, cmd, _configuration.Value)
                : null;
            if (requirementsResult != null)
            {
                return AggregateStructuredOutput.WrapStructuredResult(requirementsResult, command);
            }

            activity?.SetTag(TagName.ToolName, command)
                .SetTag(TagName.ToolId, cmd.Id)
                .SetTag(TagName.ToolSource, "internal")
                .SetTag(TagName.ToolAnnotations, McpHelper.CreateToolAnnotationTelemetry(cmd));

            // Enforce read-only mode at execution time
            if (_configuration.Value.ReadOnly && !cmd.Metadata.ReadOnly)
            {
                return new CallToolResult
                {
                    Content =
                    [
                        new TextContentBlock
                        {
                            Text = $"Tool '{namespaceName} {command}' is not available. This server is configured in read-only mode and this tool is not a read-only tool.",
                        }
                    ],
                    IsError = true,
                    Meta = new([new(McpHelper.ToolIdMetaKey, cmd.Id)])
                };
            }

            // Enforce HTTP mode restrictions at execution time
            if (_configuration.Value.IsHttpMode && cmd.Metadata.LocalRequired)
            {
                return new CallToolResult
                {
                    Content =
                    [
                        new TextContentBlock
                        {
                            Text = $"Tool '{namespaceName} {command}' is not available. This server is running in HTTP mode and this tool requires local execution.",
                        }
                    ],
                    IsError = true,
                    Meta = new([new(McpHelper.ToolIdMetaKey, cmd.Id)])
                };
            }

            var commandContext = new CommandContext(activity)
            {
                McpServer = request.Server,
                User = request.User,
                ProgressToken = request.Params?.ProgressToken,
                ToolNamespaceName = registration.ToolNamespaceName
            };
            var realCommand = cmd.GetCommand();
            if (structuredCommand == null)
            {
                var elicitationResult = await HandleElicitationAsync(request, $"{namespaceName} {command}", cmd,
                    _configuration.Value.DangerouslyDisableElicitation, _logger, cancellationToken);
                if (elicitationResult != null)
                {
                    return elicitationResult;
                }
            }

            ParseResult? commandOptions;
            var effectiveOptions = realCommand.Options
                .Where(o => !CommandFactory.IsLearnOption(o))
                .ToList();

            if (effectiveOptions.Count == 1 && IsRawMcpToolInputOption(effectiveOptions[0]))
            {
                commandOptions = realCommand.ParseFromRawMcpToolInput(parameters);
            }
            else
            {
                if (!realCommand.TryParseFromDictionary(parameters, out commandOptions, out var parseErrors,
                    validateArrayShape: structuredCommand is not null))
                {
                    RecordToolFailure(activity, ToolFailureReason.InvalidArguments);
                    if (cmd is IStructuredContentCommand)
                    {
                        return AggregateStructuredOutput.WrapStructuredResult(
                            StructuredContentPolicy.Failure(cmd, "InvalidArguments", "validation",
                                "The command arguments are invalid.", "validation"), command);
                    }

                    return new CallToolResult
                    {
                        Content =
                        [
                            new TextContentBlock
                            {
                                Text = parseErrors!,
                            }
                        ],
                        IsError = true,
                        Meta = new([new(McpHelper.ToolIdMetaKey, cmd.Id)])
                    };
                }
            }

            _logger.LogTrace("Executing namespace command '{Namespace} {Command}'", namespaceName, command);

            // It is possible that the command provided by the LLM is not one that exists, such as "blob-list".
            // The logic above performs sampling to try and get a correct command name.  "blob_get" in
            // this case, which will be executed.
            CommandResponse commandResponse;
            using (_contextAccessor.BeginScope(commandContext))
            {
                if (structuredCommand != null)
                {
                    var elicitationResult = await HandleElicitationAsync(request, $"{namespaceName} {command}", cmd,
                        _configuration.Value.DangerouslyDisableElicitation, _logger, cancellationToken,
                        commandContext, commandOptions, _configuration.Value.IsHttpMode);
                    if (elicitationResult != null)
                    {
                        return AggregateStructuredOutput.WrapStructuredResult(elicitationResult, command);
                    }
                }

                activity?.SetTag(TagName.IsServerCommandInvoked, true);
                commandResponse = await cmd.ExecuteAsync(commandContext, commandOptions!, cancellationToken);
            }
            RecordCommandResponseFailure(activity, commandResponse);
            if (cmd is IStructuredContentCommand)
            {
                return AggregateStructuredOutput.WrapStructuredResult(
                    StructuredContentPolicy.CreateResult(cmd, commandResponse), command);
            }

            var isError = commandResponse.Status < HttpStatusCode.OK || commandResponse.Status >= HttpStatusCode.Ambiguous;

            if (commandResponse.Message.Contains("Missing required options", StringComparison.OrdinalIgnoreCase))
            {
                var jsonResponse = JsonSerializer.Serialize(commandResponse, ModelsJsonContext.Default.CommandResponse);
                var childTool = GetChildToolList(request, namespaceName)
                    .First(t => string.Equals(t.Name, command, StringComparison.OrdinalIgnoreCase));
                var childToolSpecJson = JsonSerializer.Serialize(new ToolCommandInfo(childTool), ServerJsonContext.Default.ToolCommandInfo);

                _logger.LogWarning("Namespace {Namespace} command {Command} requires additional parameters.", namespaceName, command);

                // Extract the specific error message from the response
                var errorMessage = string.IsNullOrEmpty(commandResponse.Message)
                    ? $"The '{command}' command is missing required parameters."
                    : commandResponse.Message;

                return new CallToolResult
                {
                    Content =
                    [
                        new TextContentBlock
                        {
                            Text = $"""
                                {errorMessage}

                                - Review the following command spec and identify the required arguments from the input schema.
                                - Omit any arguments that are not required or do not apply to your use case.
                                - Wrap all command arguments into the root "parameters" argument.
                                - If required data is missing infer the data from your context or prompt the user as needed.
                                - Run the tool again with the "command" and root "parameters" object.

                                Command Spec:
                                {childToolSpecJson}
                                """
                        },
                        // Add original response content
                        new TextContentBlock { Text = jsonResponse }
                    ],
                    IsError = true,
                    Meta = new([new(McpHelper.ToolIdMetaKey, cmd.Id)])
                };
            }

            var result = StructuredOutputHelper.CreateCallToolResult(
                _configuration.Value.StructuredOutputMode,
                () => JsonSerializer.Serialize(commandResponse, ModelsJsonContext.Default.CommandResponse),
                () => AggregateStructuredOutput.CreateToolResult(command, commandResponse),
                isError);

            if (commandResponse.McpContent is { Count: > 0 })
            {
                foreach (var contentBlock in commandResponse.McpContent)
                {
                    result.Content.Add(contentBlock);
                }
            }

            return McpHelper.InjectToolIdMetadata(result, cmd.Id);
        }
        catch (InputRequiredException) when (structuredCommand != null)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (structuredCommand != null)
            {
                return AggregateStructuredOutput.WrapStructuredResult(
                    StructuredContentPolicy.Failure(structuredCommand, "CommandFailed", "internal",
                        "The command could not produce an outcome.", "execution"), command);
            }

            _logger.LogError(ex, "Exception thrown while calling namespace: {Namespace}, command: {Command}", namespaceName, command);
            return new CallToolResult
            {
                Content =
                [
                    new TextContentBlock
                    {
                        Text = $"""
                            There was an error finding or calling tool and command.
                            Failed to call namespace: {namespaceName}, command: {command}
                            Error: {ex.Message}

                            Run again with the "learn=true" to get a list of available commands and their parameters.
                            """
                    }
                ],
                IsError = true
            };
        }
    }

    private async Task<CallToolResult> InvokeToolLearn(
        RequestContext<CallToolRequestParams> request,
        string? intent,
        string namespaceName,
        string? command,
        CancellationToken cancellationToken)
    {
        var activity = Activity.Current?.SetTag(TagName.IsServerCommandInvoked, false)
            .SetTag(TagName.IsLearn, true);
        var availableTools = GetChildToolList(request, namespaceName);
        if (availableTools.Count > 0)
        {
            activity?.SetTag(TagName.ToolArea, namespaceName);
        }
        else
        {
            activity?.SetTag(TagName.ToolArea, TagConstants.Unknown);
        }

        var learn = CreateLearnResponse(namespaceName, availableTools, command, _configuration.Value.MaxFullLearnResponseLength);
        var response = StructuredOutputHelper.CreateCallToolResult(
            _configuration.Value.StructuredOutputMode,
            () => learn.Text,
            () => AggregateStructuredOutput.CreateToolList(learn.Tools),
            isError: false,
            compactContentText: learn.UnknownCommandMessage);
        if (SupportsSampling(request.Server) && !string.IsNullOrWhiteSpace(intent))
        {
            (string? commandName, IDictionary<string, JsonElement> parameters) = await GetCommandAndParametersFromIntentAsync(request, intent, namespaceName, availableTools, cancellationToken);
            if (commandName != null)
            {
                response = await InvokeChildToolAsync(
                    request,
                    intent,
                    namespaceName,
                    commandName,
                    parameters,
                    cancellationToken);
            }
        }
        return response;
    }

    /// <summary>
    /// Gets the lazily cached, read-only tools for a namespace.
    /// </summary>
    internal IReadOnlyList<Tool> GetChildToolList(RequestContext<CallToolRequestParams> request, string namespaceName)
    {
        if (string.IsNullOrWhiteSpace(request.Params?.Name))
        {
            throw new ArgumentNullException(nameof(request.Params.Name), "Tool name cannot be null or empty.");
        }

        var catalog = _namespaceCatalog.Value;
        if (!catalog.ToolLists.TryGetValue(namespaceName, out var getTools))
        {
            Activity.Current?.SetTag(TagName.ToolArea, TagConstants.Unknown)
                .SetTag(TagName.ToolName, TagConstants.Unknown);
            var availableList = string.Join(", ", catalog.Names);
            throw new KeyNotFoundException($"The namespace '{namespaceName}' was not found. Available namespaces: {availableList}");
        }

        return getTools();
    }

    private static Func<IReadOnlyList<Tool>> CreateChildToolListAccessor(
        ICommandFactory commandFactory,
        IOptions<ServerRuntimeConfiguration> configuration,
        ILogger<NamespaceToolLoader> logger,
        string namespaceName)
    {
        IReadOnlyList<Tool>? cachedList = null;
        return () =>
        {
            var existingList = Volatile.Read(ref cachedList);
            if (existingList != null)
            {
                return existingList;
            }

            var namespaceCommands = commandFactory.GroupCommands([namespaceName]);
            if (namespaceCommands == null)
            {
                logger.LogWarning("No commands found for namespace: {Namespace}", namespaceName);
                return [];
            }

            IReadOnlyList<Tool> list = namespaceCommands
                .Where(kvp => !configuration.Value.ReadOnly || kvp.Value.Command.Metadata.ReadOnly)
                .Where(kvp => !configuration.Value.IsHttpMode || !kvp.Value.Command.Metadata.LocalRequired)
                .Select(kvp => CreateToolFromCommand(kvp.Key, kvp.Value.Command))
                .ToList()
                .AsReadOnly();

            // Publish only successful metadata so failed lookups and schema generation remain retryable.
            return Interlocked.CompareExchange(ref cachedList, list, null) ?? list;
        };
    }

    internal static Dictionary<string, JsonElement> GetParametersFromArgs(IDictionary<string, JsonElement>? args)
    {
        if (args == null)
        {
            return [];
        }

        // Primary: extract from nested "parameters" key (case-insensitive)
        var parametersKey = args.Keys.FirstOrDefault(k => string.Equals(k, "parameters", StringComparison.OrdinalIgnoreCase));
        if (parametersKey != null && args.TryGetValue(parametersKey, out var paramsElem) && paramsElem.ValueKind == JsonValueKind.Object)
        {
            return paramsElem.EnumerateObject()
                .ToDictionary(prop => prop.Name, prop => prop.Value);
        }

        // Fallback: treat all non-meta args as parameters (Codex compatibility)
        var flatParams = args
            .Where(kvp => !s_metaKeys.Contains(kvp.Key))
            .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);

        return flatParams;
    }

    private static async Task NotifyProgressAsync(RequestContext<CallToolRequestParams> request, string message, CancellationToken cancellationToken)
    {
        var progressToken = request.Params?.ProgressToken;
        if (progressToken == null)
        {
            return;
        }

        await request.Server.NotifyProgressAsync(progressToken.Value,
            new ProgressNotificationValue
            {
                Progress = 0f,
                Message = message,
            }, cancellationToken: cancellationToken);
    }

    private async Task<(string? commandName, Dictionary<string, JsonElement> parameters)> GetCommandAndParametersFromIntentAsync(
        RequestContext<CallToolRequestParams> request,
        string intent,
        string namespaceName,
        IReadOnlyList<Tool> availableTools,
        CancellationToken cancellationToken)
    {
#pragma warning disable MCP9005 // Sampling APIs remain for backward compatibility during migration.
        await NotifyProgressAsync(request, $"Learning about {namespaceName} capabilities...", cancellationToken);

        var availableToolsJson = JsonSerializer.Serialize(availableTools.Select(t => new ToolCommandInfo(t)), ServerJsonContext.Default.IEnumerableToolCommandInfo);

        var samplingRequest = new CreateMessageRequestParams
        {
            MaxTokens = 1000, // arbitrary limit that can be changed in the future as needed; MCP requires a max be specified
            Messages = [
                new SamplingMessage
                {
                    Role = Role.Assistant,
                    Content = [new TextContentBlock
                    {
                        Text = $"""
                            Your task:
                            - Select the single command that best matches the user's intent.
                            - Return a valid JSON object that matches the provided result schema.
                            - Map the user's intent and known parameters to the command's input schema, ensuring parameter names and types match the schema exactly (no extra or missing parameters).
                            - Only include parameters that are defined in the selected command's input schema.
                            - Do not guess or invent parameters.
                            - If no command matches, return JSON schema with "Unknown" command name.

                            Result Schema:
                            {ToolCallProxyInputSchema}

                            Intent:
                            {intent ?? "No specific intent provided"}

                            Known Parameters:
                            {GetParametersJsonElement(request).GetRawText()}

                            Available Commands:
                            {availableToolsJson}
                            """
                    }]
                }
            ],
        };
        try
        {
            var samplingResponse = await request.Server.SampleAsync(samplingRequest, cancellationToken);
            var samplingContent = samplingResponse.Content is { Count: > 0 } ? samplingResponse.Content[0] as TextContentBlock : null;
            var commandCallJson = samplingContent?.Text?.Trim();
            string? commandName = null;
            var parameters = new Dictionary<string, JsonElement>();

            if (!string.IsNullOrEmpty(commandCallJson))
            {
                using var jsonDoc = JsonDocument.Parse(commandCallJson);
                var root = jsonDoc.RootElement;
                if (root.TryGetProperty("command", out var commandProp) && commandProp.ValueKind == JsonValueKind.String)
                {
                    commandName = commandProp.GetString();
                }
                if (root.TryGetProperty("parameters", out var parametersElem) && parametersElem.ValueKind == JsonValueKind.Object)
                {
                    parameters = parametersElem.EnumerateObject().ToDictionary(prop => prop.Name, prop => prop.Value.Clone()) ?? [];
                }
            }

            var resolvedCommandName = ResolveSampledCommandName(commandName, availableTools);
            if (resolvedCommandName != null)
            {
                return (resolvedCommandName, parameters);
            }

            _logger.LogWarning("Sampling did not resolve to an available command for namespace: {Namespace}.", namespaceName);
        }
        catch
        {
            _logger.LogError("Failed to get command and parameters from intent for namespace: {Namespace}", namespaceName);
        }

        return (null, new Dictionary<string, JsonElement>());
#pragma warning restore MCP9005
    }

}
