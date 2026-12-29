// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.CommandLine;
using System.Diagnostics;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Mcp.Core.Areas.Server.Options;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Models;
using Microsoft.Mcp.Core.Models.Command;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Microsoft.Mcp.Core.Areas.Server.Commands.ToolLoading;

/// <summary>
/// A tool loader that creates MCP tools from the registered command factory.
/// Exposes MCP commands as MCP tools that can be invoked through the MCP protocol.
/// </summary>
/// <param name="contextAccessor">The singleton accessor shared with services executing command work.</param>
/// <param name="commandFactory">The factory containing the commands exposed as individual tools.</param>
/// <param name="configuration">The server's filtering, transport, consent, and output settings.</param>
/// <param name="logger">The logger for discovery and command execution.</param>
/// <remarks>
/// Reads the selected registration's original namespace and enters an ambient scope only around
/// its awaited execution. Discovery, elicitation, and rejected arguments do not establish a scope.
/// Use the host's shared accessor rather than constructing a separate accessor for the loader.
/// </remarks>
public sealed class CommandFactoryToolLoader(
    ICommandContextAccessor contextAccessor,
    ICommandFactory commandFactory,
    IOptions<ServerRuntimeConfiguration> configuration,
    ILogger<CommandFactoryToolLoader> logger) : BaseToolLoader(logger)
{
    private readonly ICommandContextAccessor _contextAccessor = contextAccessor ?? throw new ArgumentNullException(nameof(contextAccessor));
    private readonly ICommandFactory _commandFactory = commandFactory;
    private readonly IOptions<ServerRuntimeConfiguration> _configuration = configuration;
    private bool StructuredOutputEnabled => _configuration.Value.StructuredOutputMode != null;
    private IReadOnlyDictionary<string, CommandRegistration> _toolCommands =
        (configuration.Value.Namespace == null || configuration.Value.Namespace.Length == 0)
            ? commandFactory.AllCommands
            : commandFactory.GroupCommands(configuration.Value.Namespace);

    /// <summary>
    /// Lists all tools available from the command factory.
    /// </summary>
    /// <param name="request">The request context containing parameters and metadata.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>A result containing the list of available tools.</returns>
    public override ValueTask<ListToolsResult> ListToolsHandler(RequestContext<ListToolsRequestParams> request, CancellationToken cancellationToken)
    {
        var visibleCommands = CommandFactory.GetVisibleCommands(_toolCommands);

        // Filter by specific tools if provided
        if (_configuration.Value.Tool != null && _configuration.Value.Tool.Length > 0)
        {
            visibleCommands = visibleCommands.Where(kvp =>
            {
                var toolKey = kvp.Key;
                return _configuration.Value.Tool.Any(tool => string.Equals(tool, toolKey, StringComparison.OrdinalIgnoreCase));
            });
        }

        var tools = visibleCommands
            .Where(kvp => !_configuration.Value.ReadOnly || kvp.Value.Command.Metadata.ReadOnly)
            .Where(kvp => !_configuration.Value.IsHttpMode || !kvp.Value.Command.Metadata.LocalRequired)
            .Select(kvp => GetTool(kvp.Key, kvp.Value.Command, StructuredOutputEnabled))
            .ToList();

        var listToolsResult = new ListToolsResult { Tools = tools };

        _logger.LogInformation("Listing {NumberOfTools} tools.", tools.Count);

        return ValueTask.FromResult(listToolsResult);
    }

    /// <summary>
    /// Handles tool calls by executing the corresponding command from the command factory.
    /// </summary>
    /// <param name="request">The request context containing parameters and metadata.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The result of the tool call operation.</returns>
    public override async ValueTask<CallToolResult> CallToolHandler(RequestContext<CallToolRequestParams> request, CancellationToken cancellationToken)
    {
        if (request.Params == null)
        {
            var content = new TextContentBlock
            {
                Text = "Cannot call tools with null parameters.",
            };

            return new CallToolResult
            {
                Content = [content],
                IsError = true,
            };
        }

        var activity = Activity.Current?.SetTag(TagName.IsServerCommandInvoked, false)
            .SetTag(TagName.ToolParameters, McpHelper.CreateToolParametersTelemetry(request.Params.Arguments?.Keys));

        var toolName = request.Params.Name;

        // Check if tool filtering is enabled and validate the requested tool
        if (_configuration.Value.Tool != null && _configuration.Value.Tool.Length > 0)
        {
            if (!_configuration.Value.Tool.Any(tool => string.Equals(tool, toolName, StringComparison.OrdinalIgnoreCase)))
            {
                activity?.SetTag(TagName.ToolArea, TagConstants.Unknown)
                    .SetTag(TagName.ToolName, TagConstants.Unknown);
                RecordToolFailure(activity, ToolFailureReason.ToolNotEnabled);
                var content = new TextContentBlock
                {
                    Text = $"Tool '{toolName}' is not available. This server is configured to only expose the tools: {string.Join(", ", _configuration.Value.Tool.Select(t => $"'{t}'"))}",
                };

                return new CallToolResult
                {
                    Content = [content],
                    IsError = true,
                };
            }
        }

        CommandRegistration? registration = _toolCommands.GetValueOrDefault(toolName);
        if (registration == null)
        {
            activity?.SetTag(TagName.ToolArea, TagConstants.Unknown)
                .SetTag(TagName.ToolName, TagConstants.Unknown);
            RecordToolFailure(activity, ToolFailureReason.ToolNotFound);
            var content = new TextContentBlock
            {
                Text = $"Could not find command: {toolName}",
            };

            return new CallToolResult
            {
                Content = [content],
                IsError = true,
            };
        }

        IBaseCommand command = registration.Command;
        var serviceArea = _commandFactory.GetServiceArea(toolName);
        var requirementsResult = command is IStructuredContentCommand
            ? StructuredContentPolicy.Validate(request, command, _configuration.Value)
            : null;
        if (requirementsResult != null)
        {
            return requirementsResult;
        }

        // serviceArea shouldn't be null here, but safe guard just in case.
        activity?.SetTag(TagName.ToolArea, serviceArea ?? TagConstants.Unknown)
            .SetTag(TagName.ToolName, toolName)
            .SetTag(TagName.ToolId, command.Id)
            .SetTag(TagName.ToolSource, "internal")
            .SetTag(TagName.ToolAnnotations, McpHelper.CreateToolAnnotationTelemetry(command));

        // Enforce read-only mode at execution time
        if (_configuration.Value.ReadOnly && !command.Metadata.ReadOnly)
        {
            RecordToolFailure(activity, ToolFailureReason.ReadOnlyMode);
            var content = new TextContentBlock
            {
                Text = $"Tool '{toolName}' is not available. This server is configured in read-only mode and this tool is not a read-only tool.",
            };

            return new CallToolResult
            {
                Content = [content],
                IsError = true,
                Meta = new([new(McpHelper.ToolIdMetaKey, command.Id)])
            };
        }

        // Enforce HTTP mode restrictions at execution time
        if (_configuration.Value.IsHttpMode && command.Metadata.LocalRequired)
        {
            RecordToolFailure(activity, ToolFailureReason.LocalRequiredInHttpMode);
            var content = new TextContentBlock
            {
                Text = $"Tool '{toolName}' is not available. This server is running in HTTP mode and this tool requires local execution.",
            };

            return new CallToolResult
            {
                Content = [content],
                IsError = true,
                Meta = new([new(McpHelper.ToolIdMetaKey, command.Id)])
            };
        }

        var commandContext = new CommandContext(activity)
        {
            McpServer = request.Server,
            User = request.User,
            ProgressToken = request.Params.ProgressToken,
            ToolNamespaceName = registration.ToolNamespaceName
        };

        var realCommand = command.GetCommand();
        if (command is not IStructuredContentCommand)
        {
            var elicitationResult = await HandleElicitationAsync(request, toolName, command,
                _configuration.Value.DangerouslyDisableElicitation, _logger, cancellationToken);
            if (elicitationResult != null)
            {
                return elicitationResult;
            }
        }

        ParseResult? commandOptions = null;

        var effectiveOptions = realCommand.Options
            .Where(o => !CommandFactory.IsLearnOption(o))
            .ToList();

        if (effectiveOptions.Count == 1 && IsRawMcpToolInputOption(effectiveOptions[0]))
        {
            commandOptions = realCommand.ParseFromRawMcpToolInput(request.Params.Arguments);
        }
        else
        {
            if (!realCommand.TryParseFromDictionary(request.Params.Arguments, out commandOptions, out var parseErrors,
                validateArrayShape: command is IStructuredContentCommand))
            {
                RecordToolFailure(activity, ToolFailureReason.InvalidArguments);
                if (command is IStructuredContentCommand)
                {
                    return StructuredContentPolicy.Failure(command, "InvalidArguments", "validation",
                        "The command arguments are invalid.", "validation");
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
                    Meta = new([new(McpHelper.ToolIdMetaKey, command.Id)])
                };
            }
        }

        _logger.LogTrace("Invoking '{Tool}'.", realCommand.Name);

        try
        {
            CommandResponse commandResponse;
            using (_contextAccessor.BeginScope(commandContext))
            {
                if (command is IStructuredContentCommand)
                {
                    var elicitationResult = await HandleElicitationAsync(request, toolName, command,
                        _configuration.Value.DangerouslyDisableElicitation, _logger, cancellationToken,
                        commandContext, commandOptions, _configuration.Value.IsHttpMode);
                    if (elicitationResult != null)
                    {
                        return elicitationResult;
                    }
                }

                activity?.SetTag(TagName.IsServerCommandInvoked, true);
                commandResponse = await command.ExecuteAsync(commandContext, commandOptions!, cancellationToken);
            }
            RecordCommandResponseFailure(activity, commandResponse);
            if (command is IStructuredContentCommand)
            {
                return StructuredContentPolicy.CreateResult(command, commandResponse);
            }

            var isError = commandResponse.Status < HttpStatusCode.OK || commandResponse.Status >= HttpStatusCode.Ambiguous;

            var callToolResult = StructuredOutputHelper.CreateCallToolResult(
                _configuration.Value.StructuredOutputMode,
                () => JsonSerializer.Serialize(commandResponse, ModelsJsonContext.Default.CommandResponse),
                command.ResultTypeInfo is null
                    ? null
                    : () => StructuredOutputHelper.TryBuildStructuredContent(commandResponse.Results),
                isError);

            if (commandResponse.McpContent is { Count: > 0 })
            {
                foreach (var contentBlock in commandResponse.McpContent)
                {
                    callToolResult.Content.Add(contentBlock);
                }
            }

            return McpHelper.InjectToolIdMetadata(callToolResult, command.Id);
        }
        catch (InputRequiredException) when (command is IStructuredContentCommand)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (command is IStructuredContentCommand)
            {
                return StructuredContentPolicy.Failure(command, "CommandFailed", "internal",
                    "The command could not produce an outcome.", "execution");
            }

            _logger.LogError(ex, "An exception occurred running '{Tool}'. ", realCommand.Name);
            throw;
        }
        finally
        {
            _logger.LogTrace("Finished executing '{Tool}'.", realCommand.Name);
        }
    }

    /// <summary>
    /// Converts a command to an MCP tool definition.
    /// </summary>
    /// <param name="fullName">The full name of the command.</param>
    /// <param name="command">The command to convert.</param>
    /// <returns>An MCP tool definition.</returns>
    private static Tool GetTool(
        string fullName,
        IBaseCommand command,
        bool structuredOutputEnabled)
    {
        var underlyingCommand = command.GetCommand();
        var tool = new Tool
        {
            Name = fullName,
            Description = underlyingCommand.Description,
        };

        // Get tool metadata from the command's Metadata property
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

        var resultTypeInfo = structuredOutputEnabled
            ? command.ResultTypeInfo
            : null;
        if (resultTypeInfo != null)
        {
            var outputSchema = command is IStructuredContentCommand
                ? StructuredContentPolicy.IncludeErrorSchema(resultTypeInfo)
                : OptionSchemaGenerator.CreateOutputSchema(resultTypeInfo);

            tool.OutputSchema = JsonSerializer.SerializeToElement(outputSchema, ServerJsonContext.Default.JsonObject);
        }

        var options = command.GetCommand().Options
            .Where(o => !CommandFactory.IsLearnOption(o))
            .ToList();

        var inputSchema = options.Count == 1 && IsRawMcpToolInputOption(options[0])
            ? JsonNode.Parse(options[0].Description ?? "{}") as JsonObject ?? []
            : OptionSchemaGenerator.CreateInputSchema(options);

        tool.InputSchema = JsonSerializer.SerializeToElement(inputSchema, ServerJsonContext.Default.JsonObject);

        return tool;
    }

    /// <summary>
    /// Disposes resources owned by this tool loader.
    /// CommandFactoryToolLoader doesn't own external resources that need disposal.
    /// </summary>
    protected override ValueTask DisposeAsyncCore()
    {
        // CommandFactoryToolLoader doesn't create or manage disposable resources
        return ValueTask.CompletedTask;
    }
}
