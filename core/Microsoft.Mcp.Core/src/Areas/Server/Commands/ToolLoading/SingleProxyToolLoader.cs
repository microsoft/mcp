// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Concurrent;
using System.CommandLine;
using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Mcp.Core.Areas.Server.Commands.Discovery;
using Microsoft.Mcp.Core.Areas.Server.Models;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Configuration;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Models;
using Microsoft.Mcp.Core.Models.Command;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;

/// <summary>
/// Exposes a single routing tool for local command execution and external tool forwarding.
/// </summary>
/// <param name="contextAccessor">The singleton accessor shared with services executing local command work.</param>
/// <param name="commandFactory">The factory supplying commands that can execute in process.</param>
/// <param name="logger">The logger for routing, discovery, sampling, and execution.</param>
/// <param name="configuration">The server's filtering, transport, consent, and output settings.</param>
/// <param name="serverConfiguration">The identity, description, and schema settings for the routing tool.</param>
/// <param name="discoveryStrategy">
/// The optional discovery strategy for external servers, or <see langword="null"/> for local commands only.
/// </param>
/// <remarks>
/// Only awaited local command execution establishes an ambient context. Sampling and external
/// forwarding do not open a scope. The context identifies the selected command's original
/// namespace, not the routing tool name or a caller-supplied group name.
/// </remarks>
public sealed class SingleProxyToolLoader(
    ICommandContextAccessor contextAccessor,
    ICommandFactory commandFactory,
    ILogger<SingleProxyToolLoader> logger,
    IOptions<ServerRuntimeConfiguration> configuration,
    IOptions<McpServerConfiguration> serverConfiguration,
    IMcpDiscoveryStrategy? discoveryStrategy = null) : BaseToolLoader(logger)
{
    private readonly ICommandContextAccessor _contextAccessor = contextAccessor ?? throw new ArgumentNullException(nameof(contextAccessor));
    private readonly ICommandFactory _commandFactory = commandFactory ?? throw new ArgumentNullException(nameof(commandFactory));
    private readonly IMcpDiscoveryStrategy? _discoveryStrategy = discoveryStrategy;
    private readonly IOptions<ServerRuntimeConfiguration> _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
    private readonly string _toolName = serverConfiguration?.Value.ShortName ?? throw new ArgumentNullException(nameof(serverConfiguration));
    private readonly string _toolDescription = serverConfiguration.Value.Description;
    private readonly string _displayName = serverConfiguration.Value.DisplayName;
    private readonly JsonElement _toolSchema = BuildToolSchema(serverConfiguration!.Value.ShortName);
    private bool StructuredOutputEnabled => _configuration.Value.StructuredOutputMode != null;

    private RootToolsSnapshot? _cachedTools;
    private readonly ConcurrentDictionary<string, (List<ToolCommandInfo> Commands, string Json)> _cachedToolCommands = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, IList<Tool>> _cachedCommandFactoryTools = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, (IList<Tool> Tools, long CachedAt, TimeSpan? TimeToLive)> _cachedDiscoveryTools = new(StringComparer.OrdinalIgnoreCase);

    private const string ToolCallProxySchema = """
        {
          "type": "object",
          "properties": {
            "command": {
              "type": "string",
              "description": "The name of the tool to call."
            },
            "parameters": {
              "type": "object",
              "description": "A key/value pair of parameters names and values to pass to the tool call command."
            }
          },
          "additionalProperties": false
        }
        """;

    private static JsonElement BuildToolSchema(string toolName)
    {
        var schemaJson = $$"""
            {
              "type": "object",
              "properties": {
                "intent": {
                  "type": "string",
                  "description": "The intent of the {{toolName}} operation to perform."
                },
                "tool": {
                  "type": "string",
                  "description": "The {{toolName}} tool to use to execute the operation."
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
                  "description": "To learn about the tool and its supported child tools and parameters.",
                  "default": false
                }
              },
              "required": ["intent"],
              "additionalProperties": false
            }
            """;

        return JsonSerializer.Deserialize(schemaJson, ServerJsonContext.Default.JsonElement);
    }

    public override ValueTask<ListToolsResult> ListToolsHandler(RequestContext<ListToolsRequestParams> request, CancellationToken cancellationToken)
    {
        var toolsResult = new ListToolsResult
        {
            Tools =
            [
                new()
                {
                    Name = _toolName,
                    Description = _toolDescription,
                    Annotations = new ToolAnnotations(),
                    InputSchema = _toolSchema,
                    OutputSchema = StructuredOutputEnabled ? AggregateStructuredOutput.SingleOutputSchema : null,
                }
            ],
        };

        return ValueTask.FromResult(toolsResult);
    }

    /// <summary>
    /// Handles invocation of the proxy tool, routing requests to the correct tool or command.
    /// </summary>
    /// <param name="request">The request context containing parameters and metadata.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>A <see cref="CallToolResult"/> representing the result of the operation.</returns>
    public override async ValueTask<CallToolResult> CallToolHandler(RequestContext<CallToolRequestParams> request, CancellationToken cancellationToken = default)
    {
        var activity = Activity.Current?.SetTag(TagName.IsServerCommandInvoked, false)
            // At this point the tool parameters is the single tool schema
            .SetTag(TagName.ToolParameters, McpHelper.CreateToolParametersTelemetry(request.Params?.Arguments?.Keys));

        var args = request.Params?.Arguments;
        string? intent = null;
        bool learn = false;
        string? tool = null;
        string? command = null;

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
            if (args.TryGetValue("tool", out var toolElem) && toolElem.ValueKind == JsonValueKind.String)
            {
                tool = toolElem.GetString();
            }
            if (args.TryGetValue("command", out var commandElem) && commandElem.ValueKind == JsonValueKind.String)
            {
                command = commandElem.GetString();
            }
        }

        if (!string.IsNullOrEmpty(intent) && string.IsNullOrEmpty(tool) && string.IsNullOrEmpty(command) && !learn)
        {
            learn = true;
        }

        if (learn && string.IsNullOrEmpty(tool))
        {
            return await RootLearnModeAsync(request, intent ?? "", activity, cancellationToken);
        }
        else if (learn && !string.IsNullOrEmpty(tool))
        {
            return await ToolLearnModeAsync(request, intent ?? "", tool, activity, cancellationToken);
        }
        else if (!learn && !string.IsNullOrEmpty(tool) && !string.IsNullOrEmpty(command))
        {
            var toolParams = GetParametersDictionary(request);
            return await CommandModeAsync(request, intent ?? "", tool, command, toolParams, activity, cancellationToken);
        }

        const string helpMessage = """
            The "tool" and "command" parameters are required when not learning
            Run again with the "learn" argument to get a list of available tools and their parameters.
            To learn about a specific tool, use the "tool" argument with the name of the tool.
            """;
        return StructuredOutputHelper.CreateCallToolResult(
            _configuration.Value.StructuredOutputMode,
            () => helpMessage,
            () => AggregateStructuredOutput.CreateMessage(helpMessage));
    }

    /// <summary>
    /// Gets and caches all of the <see cref="IAreaSetup"/>'s available in the server.
    /// </summary>
    /// <param name="cancellationToken">A cancellation token.</param>
    private async Task<RootToolsSnapshot> GetRootToolsSnapshotAsync(CancellationToken cancellationToken)
    {
        var existing = Volatile.Read(ref _cachedTools);
        if (existing != null)
        {
            return existing;
        }

        var tools = new List<Tool>();
        if (_discoveryStrategy != null)
        {
            var serverList = await _discoveryStrategy.DiscoverServersAsync(cancellationToken);
            foreach (var server in serverList)
            {
                var serverMetadata = server.CreateMetadata();
                if (!IsNamespaceAllowed(serverMetadata.Id))
                {
                    continue;
                }

                tools.Add(new Tool
                {
                    Name = serverMetadata.Id,
                    Description = serverMetadata.Description,
                });
            }
        }

        foreach (var group in _commandFactory.RootGroup.SubGroup)
        {
            if (DiscoveryConstants.IgnoredCommandGroups.Contains(group.Name, StringComparer.OrdinalIgnoreCase) ||
                !IsNamespaceAllowed(group.Name))
            {
                continue;
            }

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

            tools.Add(new Tool
            {
                Name = group.Name,
                Description = group.Description,
            });
        }

        var json = JsonSerializer.Serialize(tools.Select(t => new ToolCommandInfo(t, false)), ServerJsonContext.Default.IEnumerableToolCommandInfo);
        var snapshot = new RootToolsSnapshot(tools.AsReadOnly(), json);
        return Interlocked.CompareExchange(ref _cachedTools, snapshot, null) ?? snapshot;
    }

    /// <summary>
    /// A namespace is allowed if we don't have any namespace filters applied or the passed tool matches one of the
    /// allowed namespaces configured.
    /// </summary>
    /// <param name="namespace">The namespace, also known as the tool as we're in a hierarchical tool loader.</param>
    /// <returns>Whether the namespace is allowed.</returns>
    private bool IsNamespaceAllowed(string @namespace) =>
        _configuration.Value.Namespace is not { Length: > 0 } namespaces ||
            namespaces.Contains(@namespace, StringComparer.OrdinalIgnoreCase);

    private async Task<string> GetCanonicalToolAreaAsync(string tool, CancellationToken cancellationToken)
    {
        var group = _commandFactory.RootGroup.SubGroup
            .FirstOrDefault(group => string.Equals(group.Name, tool, StringComparison.OrdinalIgnoreCase));
        if (group != null)
        {
            return group.Name;
        }

        if (_discoveryStrategy != null)
        {
            var provider = await _discoveryStrategy.FindServerProviderAsync(tool, cancellationToken);
            return provider.CreateMetadata().Id;
        }

        return TagConstants.Unknown;
    }

    /// <summary>
    /// Gets the set of <see cref="IBaseCommand"/> within an <see cref="IAreaSetup"/>.
    /// </summary>
    /// <param name="request">Calling request</param>
    /// <param name="tool">Name of the <see cref="IAreaSetup"/> to get commands for.</param>
    /// <returns>JSON serialized string representing the list of commands available in the tool's area.</returns>
    private async Task<(List<ToolCommandInfo> Commands, string Json)> GetToolCommandsAsync(RequestContext<CallToolRequestParams> request, string tool, CancellationToken cancellationToken)
    {
        var listTools = await GetToolsInGroupAsync(request, tool, cancellationToken);
        if (listTools.Count == 0)
        {
            return ([], "[]");
        }

        if (_cachedToolCommands.TryGetValue(tool, out var cached))
        {
            return cached;
        }

        var commands = listTools.Select(t => new ToolCommandInfo(t, true)).ToList();
        var json = JsonSerializer.Serialize(commands, ServerJsonContext.Default.IEnumerableToolCommandInfo);
        _cachedToolCommands[tool] = (commands, json);

        return (commands, json);
    }

    internal async Task<IList<Tool>> GetToolsInGroupAsync(RequestContext<CallToolRequestParams> request, string tool, CancellationToken cancellationToken)
    {
        if (!IsNamespaceAllowed(tool))
        {
            return [];
        }

        if (_cachedCommandFactoryTools.TryGetValue(tool, out var cachedCommandFactoryTools))
        {
            return cachedCommandFactoryTools;
        }
        if (_cachedDiscoveryTools.TryGetValue(tool, out var cachedDiscoveryTools) &&
            ToolListCache.IsFresh(cachedDiscoveryTools.CachedAt, cachedDiscoveryTools.TimeToLive))
        {
            return cachedDiscoveryTools.Tools;
        }

        // Check ICommandFactory first, then call the external discovery strategy if the tool is not found in the local command factory.
        var group = _commandFactory.RootGroup.SubGroup
            .FirstOrDefault(g => !DiscoveryConstants.IgnoredCommandGroups.Contains(g.Name, StringComparer.OrdinalIgnoreCase) &&
                string.Equals(g.Name, tool, StringComparison.OrdinalIgnoreCase));
        if (group != null)
        {
            var groupTools = CommandFactory.GetVisibleCommands(_commandFactory.GroupCommands([group.Name]))
                .Where(command => ShouldKeepBaseCommand(command.Value.Command, _configuration.Value))
                .Select(kvp => CreateToolFromCommand(kvp.Key, kvp.Value.Command))
                .ToList();
            _cachedCommandFactoryTools[tool] = groupTools;
            return groupTools;
        }

        if (_discoveryStrategy != null)
        {
            var clientOptions = CreateClientOptions(request.Server);
            McpClient client;
            try
            {
                client = await _discoveryStrategy.GetOrCreateClientAsync(tool, clientOptions, cancellationToken);
            }
            catch (KeyNotFoundException)
            {
                Activity.Current?.SetTag(TagName.ToolArea, TagConstants.Unknown)
                    .SetTag(TagName.ToolName, TagConstants.Unknown);
                throw;
            }

            var toolsResponse = await ToolListCache.ListRemoteToolsAsync(client, cancellationToken);
            var cachedAt = Stopwatch.GetTimestamp();
            var remoteTools = toolsResponse.Tools
                .Where(tool => ShouldKeepTool(tool, _configuration.Value))
                .ToArray();

            _cachedDiscoveryTools[tool] = (remoteTools, cachedAt, toolsResponse.TimeToLive);
            _cachedToolCommands.TryRemove(tool, out _);
            return remoteTools;
        }

        Activity.Current?.SetTag(TagName.ToolArea, TagConstants.Unknown)
            .SetTag(TagName.ToolName, TagConstants.Unknown);
        throw new KeyNotFoundException("No tool found with the specified name.");
    }

    private async Task<CallToolResult> RootLearnModeAsync(
        RequestContext<CallToolRequestParams> request,
        string intent,
        Activity? activity,
        CancellationToken cancellationToken)
    {
        activity?.SetTag(TagName.IsServerCommandInvoked, false)
            .SetTag(TagName.IsLearn, true);
        var rootTools = await GetRootToolsSnapshotAsync(cancellationToken);
        var contentText = $"""
            Here are the available tools.
            Next, identify the tool you want to learn about and run again with the "learn" argument and the "tool" name to get a list of available commands and their parameters.

            {rootTools.Json}
            """;
        var learnResponse = StructuredOutputHelper.CreateCallToolResult(
            _configuration.Value.StructuredOutputMode,
            () => contentText,
            () => AggregateStructuredOutput.CreateToolList(rootTools.Json));
        var response = learnResponse;
        if (SupportsSampling(request.Server) && !string.IsNullOrWhiteSpace(intent))
        {
            var toolName = await GetToolNameFromIntentAsync(request, intent, rootTools.Json, cancellationToken);
            var availableTool = rootTools.Tools.FirstOrDefault(candidate =>
                string.Equals(candidate.Name, toolName, StringComparison.OrdinalIgnoreCase));
            if (availableTool != null)
            {
                response = await ToolLearnModeAsync(request, intent, availableTool.Name, activity, cancellationToken);
            }
        }

        return response;
    }

    private async Task<CallToolResult> ToolLearnModeAsync(
        RequestContext<CallToolRequestParams> request,
        string intent,
        string tool,
        Activity? activity,
        CancellationToken cancellationToken)
    {
        activity?.SetTag(TagName.IsServerCommandInvoked, false)
            .SetTag(TagName.IsLearn, true);

        var result = await GetToolCommandsAsync(request, tool, cancellationToken);
        if (result.Commands == null || result.Commands.Count == 0)
        {
            activity?.SetTag(TagName.ToolArea, TagConstants.Unknown)
                .SetTag(TagName.ToolName, TagConstants.Unknown);
            return await RootLearnModeAsync(request, intent, activity, cancellationToken);
        }

        activity?.SetTag(TagName.ToolArea, await GetCanonicalToolAreaAsync(tool, cancellationToken));

        var contentText = $"""
            Here are the available commands and their input schema for '{tool}' tool.
            If you do not find a suitable command, run again with the "learn" argument and empty "command" to get a list of available commands and their input schema.
            Next, identify the command you want to execute and run again with the "tool", "command", and "parameters" arguments.

            {result.Json}
            """;
        var learnResponse = StructuredOutputHelper.CreateCallToolResult(
            _configuration.Value.StructuredOutputMode,
            () => contentText,
            () => AggregateStructuredOutput.CreateToolList(result.Json));

        var response = learnResponse;
        if (SupportsSampling(request.Server) && !string.IsNullOrWhiteSpace(intent))
        {
            var (commandName, parameters) = await GetCommandAndParametersFromIntentAsync(request, intent, tool, result.Json, cancellationToken);
            if (commandName != null)
            {
                response = await CommandModeAsync(request, intent, tool, commandName, parameters, activity, cancellationToken);
            }
        }
        return response;
    }

    private async Task<CallToolResult> CommandModeAsync(
        RequestContext<CallToolRequestParams> request,
        string intent,
        string tool,
        string command,
        Dictionary<string, object?> parameters,
        Activity? activity,
        CancellationToken cancellationToken)
    {
        // Here the parameters are now those for the tool call, instead of being the single parameters.
        activity?.SetTag(TagName.ToolParameters, McpHelper.CreateToolParametersTelemetry(parameters.Keys));

        var tools = await GetToolsInGroupAsync(request, tool, cancellationToken);
        if (tools == null || tools.Count == 0)
        {
            activity?.SetTag(TagName.ToolArea, TagConstants.Unknown)
                .SetTag(TagName.ToolName, TagConstants.Unknown);
            return await RootLearnModeAsync(request, intent, activity, cancellationToken);
        }

        activity?.SetTag(TagName.ToolArea, await GetCanonicalToolAreaAsync(tool, cancellationToken));

        var resolvedTool = tools.FirstOrDefault(tool => tool.Name.Equals(command, StringComparison.OrdinalIgnoreCase));
        if (resolvedTool == null)
        {
            activity?.SetTag(TagName.ToolName, TagConstants.Unknown);
            return await ToolLearnModeAsync(request, intent, tool, activity, cancellationToken);
        }

        command = resolvedTool.Name;

        if (_commandFactory.AllCommands.TryGetValue(command, out CommandRegistration? registration))
        {
            return await LocalCommandModeAsync(request, registration, tool, command, parameters, activity, cancellationToken);
        }
        else if (_discoveryStrategy != null)
        {
            return await RemoteCommandModeAsync(request, intent, tool, command, parameters, activity, cancellationToken);
        }
        else
        {
            activity?.SetTag(TagName.ToolName, TagConstants.Unknown);
            var isKnownGroup = _commandFactory.RootGroup.SubGroup
                .Any(g => string.Equals(g.Name, tool, StringComparison.OrdinalIgnoreCase));
            return isKnownGroup
                ? await ToolLearnModeAsync(request, intent, tool, activity, cancellationToken)
                : await RootLearnModeAsync(request, intent, activity, cancellationToken);
        }
    }

    private async Task<CallToolResult> LocalCommandModeAsync(
        RequestContext<CallToolRequestParams> request,
        CommandRegistration registration,
        string tool,
        string command,
        IDictionary<string, object?> parameters,
        Activity? activity,
        CancellationToken cancellationToken)
    {
        IBaseCommand baseCommand = registration.Command;
        try
        {
            var requirementsResult = baseCommand is IStructuredContentCommand
                ? StructuredContentPolicy.Validate(request, baseCommand, _configuration.Value)
                : null;
            if (requirementsResult != null)
            {
                return AggregateStructuredOutput.WrapStructuredResult(requirementsResult, command, tool);
            }

            activity?.SetTag(TagName.ToolName, command)
                .SetTag(TagName.ToolId, baseCommand.Id)
                .SetTag(TagName.ToolAnnotations, McpHelper.CreateToolAnnotationTelemetry(baseCommand))
                .SetTag(TagName.ToolSource, "internal");

            // Enforce read-only mode at execution time
            if (_configuration.Value.ReadOnly && !baseCommand.Metadata.ReadOnly)
            {
                return new CallToolResult
                {
                    Content =
                    [
                        new TextContentBlock
                        {
                            Text = $"Tool '{tool} {command}' is not available. This server is configured in read-only mode and this tool is not a read-only tool.",
                        }
                    ],
                    IsError = true,
                    Meta = new([new(McpHelper.ToolIdMetaKey, baseCommand.Id)])
                };
            }

            // Enforce HTTP mode restrictions at execution time
            if (_configuration.Value.IsHttpMode && baseCommand.Metadata.LocalRequired)
            {
                return new CallToolResult
                {
                    Content =
                    [
                        new TextContentBlock
                        {
                            Text = $"Tool '{tool} {command}' is not available. This server is running in HTTP mode and this tool requires local execution.",
                        }
                    ],
                    IsError = true,
                    Meta = new([new(McpHelper.ToolIdMetaKey, baseCommand.Id)])
                };
            }

            var commandContext = new CommandContext(activity)
            {
                McpServer = request.Server,
                User = request.User,
                ProgressToken = request.Params?.ProgressToken,
                ToolNamespaceName = registration.ToolNamespaceName
            };
            var realCommand = baseCommand.GetCommand();
            if (baseCommand is not IStructuredContentCommand)
            {
                var elicitationResult = await HandleElicitationAsync(request, $"{tool} {command}", baseCommand,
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

            var jsonElementParameters = parameters.ToDictionary(kvp => kvp.Key, kvp => JsonSerializer.SerializeToElement(kvp.Value, ServerJsonContext.Default.Object));
            if (effectiveOptions.Count == 1 && IsRawMcpToolInputOption(effectiveOptions[0]))
            {
                commandOptions = realCommand.ParseFromRawMcpToolInput(jsonElementParameters);
            }
            else
            {
                if (!realCommand.TryParseFromDictionary(jsonElementParameters, out commandOptions, out var parseErrors,
                    validateArrayShape: baseCommand is IStructuredContentCommand))
                {
                    RecordToolFailure(activity, ToolFailureReason.InvalidArguments);
                    if (baseCommand is IStructuredContentCommand)
                    {
                        return AggregateStructuredOutput.WrapStructuredResult(
                            StructuredContentPolicy.Failure(baseCommand, "InvalidArguments", "validation",
                                "The command arguments are invalid.", "validation"), command, tool);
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
                        Meta = new([new(McpHelper.ToolIdMetaKey, baseCommand.Id)])
                    };
                }
            }

            _logger.LogTrace("Executing tool command '{Tool} {Command}'", tool, command);

            // It is possible that the command provided by the LLM is not one that exists, such as "blob-list".
            // The logic above performs sampling to try and get a correct command name.  "blob_get" in
            // this case, which will be executed.
            CommandResponse commandResponse;
            using (_contextAccessor.BeginScope(commandContext))
            {
                if (baseCommand is IStructuredContentCommand)
                {
                    var elicitationResult = await HandleElicitationAsync(request, $"{tool} {command}", baseCommand,
                        _configuration.Value.DangerouslyDisableElicitation, _logger, cancellationToken,
                        commandContext, commandOptions, _configuration.Value.IsHttpMode);
                    if (elicitationResult != null)
                    {
                        return AggregateStructuredOutput.WrapStructuredResult(elicitationResult, command, tool);
                    }
                }

                activity?.SetTag(TagName.IsServerCommandInvoked, true);
                commandResponse = await baseCommand.ExecuteAsync(commandContext, commandOptions!, cancellationToken);
            }
            RecordCommandResponseFailure(activity, commandResponse);
            if (baseCommand is IStructuredContentCommand)
            {
                return AggregateStructuredOutput.WrapStructuredResult(
                    StructuredContentPolicy.CreateResult(baseCommand, commandResponse), command, tool);
            }

            var jsonResponse = JsonSerializer.Serialize(commandResponse, ModelsJsonContext.Default.CommandResponse);
            var isError = commandResponse.Status < HttpStatusCode.OK || commandResponse.Status >= HttpStatusCode.Ambiguous;

            if (jsonResponse.Contains("Missing required options", StringComparison.OrdinalIgnoreCase))
            {
                var childToolSpecJson = JsonSerializer.Serialize(
                    new ToolCommandInfo(CreateToolFromCommand(command, baseCommand)),
                    ServerJsonContext.Default.ToolCommandInfo);

                _logger.LogWarning("Tool {Tool} command {Command} requires additional parameters.", tool, command);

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
                    Meta = new([new(McpHelper.ToolIdMetaKey, baseCommand.Id)])
                };
            }

            var result = new CallToolResult
            {
                Content = [new TextContentBlock { Text = jsonResponse }],
                IsError = isError,
                Meta = new([new(McpHelper.ToolIdMetaKey, baseCommand.Id)])
            };

            if (commandResponse.McpContent is { Count: > 0 })
            {
                foreach (var contentBlock in commandResponse.McpContent)
                {
                    result.Content.Add(contentBlock);
                }
            }

            return result;
        }
        catch (InputRequiredException) when (baseCommand is IStructuredContentCommand)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (baseCommand is IStructuredContentCommand)
            {
                return AggregateStructuredOutput.WrapStructuredResult(
                    StructuredContentPolicy.Failure(baseCommand, "CommandFailed", "internal",
                        "The command could not produce an outcome.", "execution"), command, tool);
            }

            _logger.LogError(ex, "Exception thrown while calling tool: {Tool}, command: {Command}", tool, command);
            return new CallToolResult
            {
                Content =
                [
                    new TextContentBlock
                    {
                        Text = $"""
                            There was an error finding or calling tool and command.
                            Failed to call tool: {tool}, command: {command}
                            Error: {ex.Message}

                            Run again with the "learn=true" to get a list of available commands and their parameters.
                            """
                    }
                ],
                IsError = true,
                Meta = new([new(McpHelper.ToolIdMetaKey, baseCommand.Id)])
            };
        }
    }

    private async Task<CallToolResult> RemoteCommandModeAsync(
        RequestContext<CallToolRequestParams> request,
        string intent,
        string tool,
        string command,
        Dictionary<string, object?> parameters,
        Activity? activity,
        CancellationToken cancellationToken)
    {
        McpClient? client;

        try
        {
            var clientOptions = CreateClientOptions(request.Server);
            // DiscoveryStrategy is non-null when this point is reached.
            client = await _discoveryStrategy!.GetOrCreateClientAsync(tool, clientOptions, cancellationToken);
            if (client == null)
            {
                activity?.SetTag(TagName.ToolName, TagConstants.Unknown);
                _logger.LogError("Failed to get provider client for tool: {Tool}", tool);
                return await RootLearnModeAsync(request, intent, activity, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            activity?.SetTag(TagName.ToolName, TagConstants.Unknown);
            _logger.LogError(ex, "Exception thrown while getting provider client for tool: {Tool}", tool);
            return await RootLearnModeAsync(request, intent, activity, cancellationToken);
        }

        var allTools = await GetToolsInGroupAsync(request, tool, cancellationToken);
        var resolvedTool = allTools.FirstOrDefault(t => string.Equals(t.Name, command, StringComparison.OrdinalIgnoreCase));

        if (resolvedTool == null)
        {
            activity?.SetTag(TagName.ToolName, TagConstants.Unknown);
            _logger.LogError("Failed to resolve tool: {Tool}, command: {Command}", tool, command);
            return await ToolLearnModeAsync(request, intent, tool, activity, cancellationToken);
        }

        command = resolvedTool.Name;

        activity?.SetTag(TagName.ToolName, command);

        // Enforce mode restrictions at execution time: look up the actual tool and check its properties.
        if (_configuration.Value.ReadOnly || _configuration.Value.IsHttpMode)
        {
            var toolId = McpHelper.GetToolIdFromMeta(resolvedTool.Meta);
            activity?.SetTag(TagName.ToolId, toolId)
                .SetTag(TagName.ToolAnnotations, McpHelper.CreateToolAnnotationTelemetry(resolvedTool));

            if (_configuration.Value.ReadOnly && resolvedTool.Annotations?.ReadOnlyHint != true)
            {
                return McpHelper.InjectToolIdMetadata(new CallToolResult
                {
                    Content =
                    [
                        new TextContentBlock
                        {
                            Text = $"Tool '{tool} {command}' is not available. This server is configured in read-only mode and this tool is not a read-only tool.",
                        }
                    ],
                    IsError = true,
                }, toolId);
            }

            if (_configuration.Value.IsHttpMode && McpHelper.HasHint(resolvedTool, McpHelper.LocalRequiredHintMetaKey))
            {
                return McpHelper.InjectToolIdMetadata(new CallToolResult
                {
                    Content =
                    [
                        new TextContentBlock
                        {
                            Text = $"Tool '{tool} {command}' is not available. This server is running in HTTP mode and this tool requires local execution.",
                        }
                    ],
                    IsError = true,
                }, toolId);
            }
        }

        activity?.SetTag(TagName.IsServerCommandInvoked, true);

        try
        {
            await NotifyProgressAsync(request, $"Calling {tool} {command}...", cancellationToken);

            // Return without injecting tool metadata since this is a proxy and the actual tool execution happens in another server.
            // Leave the other server responsible for injecting the correct tool metadata for observability and telemetry purposes.
            var result = await client.CallToolAsync(command, parameters, cancellationToken: cancellationToken);

            if (StructuredOutputEnabled && result.IsError != true)
            {
                var proxiedResult = JsonSerializer.SerializeToNode(result, ServerJsonContext.Default.CallToolResult);

                result.StructuredContent = AggregateStructuredOutput.CreateToolResult(tool, command, proxiedResult);

                if (_configuration.Value.StructuredOutputMode == StructuredOutputMode.Compact)
                {
                    result.Content = [new TextContentBlock { Text = StructuredOutputHelper.CompactContentMessage }];
                }
            }

            return result;
        }

        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception thrown while calling tool: {Tool}, command: {Command}", tool, command);
            return new CallToolResult
            {
                Content =
                [
                    new TextContentBlock {
                        Text = $"""
                            There was an error finding or calling tool and command.
                            Failed to call tool: {tool}, command: {command}
                            Error: {ex.Message}

                            Run again with the "learn" argument and the "tool" name to get a list of available tools and their parameters.
                            """
                    }
                ],
                IsError = true
            };
        }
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

    private async Task<string?> GetToolNameFromIntentAsync(
        RequestContext<CallToolRequestParams> request, string intent, string availableToolsJson, CancellationToken cancellationToken)
    {
#pragma warning disable MCP9005 // Sampling APIs remain for backward compatibility during migration.
        await NotifyProgressAsync(request, $"Learning about {_displayName} capabilities...", cancellationToken);

        var samplingRequest = new CreateMessageRequestParams
        {
            MaxTokens = 1000,
            Messages = [
                new SamplingMessage
                {
                    Role = Role.Assistant,
                    Content = [new TextContentBlock {
                        Text = $"""
                            Your task:
                            - Select a single tool that best matches the user's intent and return the name of the tool.
                            - Only return tool names that are defined in the provided list.
                            - If no tool matches, return "Unknown".

                            Intent:
                            {intent}

                            Available Tools:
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
            var toolName = samplingContent?.Text?.Trim();
            if (!string.IsNullOrEmpty(toolName) && toolName != "Unknown")
            {
                return toolName;
            }
        }
        catch
        {
            _logger.LogError("Failed to get tool name from intent.");
        }

        return null;
#pragma warning restore MCP9005
    }

    private async Task<(string? commandName, Dictionary<string, object?> parameters)> GetCommandAndParametersFromIntentAsync(
        RequestContext<CallToolRequestParams> request,
        string intent,
        string tool,
        string toolsJson,
        CancellationToken cancellationToken)
    {
#pragma warning disable MCP9005 // Sampling APIs remain for backward compatibility during migration.
        await NotifyProgressAsync(request, $"Learning about {tool} capabilities...", cancellationToken);

        JsonElement toolParams = GetParametersJsonElement(request);
        var toolParamsJson = toolParams.GetRawText();

        var samplingRequest = new CreateMessageRequestParams
        {
            MaxTokens = 1000,
            Messages = [
                new SamplingMessage
                {
                    Role = Role.Assistant,
                    Content = [new TextContentBlock {
                        Text = $"""
                            Your task:
                            - Select the single command that best matches the user's intent.
                            - Return a valid JSON object that matches the provided result schema.
                            - Map the user's intent and known parameters to the command's input schema, ensuring parameter names and types match the schema exactly (no extra or missing parameters).
                            - Only include parameters that are defined in the selected command's input schema.
                            - Do not guess or invent parameters.
                            - If no command matches, return JSON schema with "Unknown" tool name.

                            Result Schema:
                            {ToolCallProxySchema}

                            Intent:
                            {intent}

                            Known Parameters:
                            {toolParamsJson}

                            Available Commands:
                            {toolsJson}
                            """
                    }]
                }
            ],
        };
        try
        {
            var samplingResponse = await request.Server.SampleAsync(samplingRequest, cancellationToken);
            var samplingContent = samplingResponse.Content is { Count: > 0 } ? samplingResponse.Content[0] as TextContentBlock : null;
            var toolCallJson = samplingContent?.Text?.Trim();
            string? commandName = null;
            Dictionary<string, object?> parameters = [];
            if (!string.IsNullOrEmpty(toolCallJson))
            {
                using var jsonDoc = JsonDocument.Parse(toolCallJson);
                var root = jsonDoc.RootElement;
                if (root.TryGetProperty("command", out var toolProp) && toolProp.ValueKind == JsonValueKind.String)
                {
                    commandName = toolProp.GetString();
                }
                if (root.TryGetProperty("parameters", out var paramsProp) && paramsProp.ValueKind == JsonValueKind.Object)
                {
                    parameters = paramsProp.EnumerateObject().ToDictionary(prop => prop.Name, prop => (object?)prop.Value.Clone());
                }
            }
            if (commandName != null && commandName != "Unknown")
            {
                return (commandName, parameters);
            }
        }
        catch
        {
            _logger.LogError("Failed to get command and parameters from intent for tool: {Tool}", tool);
        }

        return (null, new Dictionary<string, object?>());
#pragma warning restore MCP9005
    }

    /// <summary>
    /// Disposes resources owned by this tool loader.
    /// Clears the cached tool lists and root tools dictionaries.
    /// Note: MCP clients are owned by the discovery strategy, not disposed here.
    /// </summary>
    protected override async ValueTask DisposeAsyncCore()
    {
        // Clear caching collections
        _cachedCommandFactoryTools.Clear();
        _cachedDiscoveryTools.Clear();
        _cachedToolCommands.Clear();
        Interlocked.Exchange(ref _cachedTools, null);

        await ValueTask.CompletedTask;
    }
}
