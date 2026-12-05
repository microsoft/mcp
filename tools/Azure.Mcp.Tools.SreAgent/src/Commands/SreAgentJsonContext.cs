// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.SreAgent.Commands.Agents;
using Azure.Mcp.Tools.SreAgent.Commands.Connectors;
using Azure.Mcp.Tools.SreAgent.Commands.Hooks;
using Azure.Mcp.Tools.SreAgent.Commands.ScheduledTasks;
using Azure.Mcp.Tools.SreAgent.Commands.Skills;
using Azure.Mcp.Tools.SreAgent.Commands.Threads;
using Azure.Mcp.Tools.SreAgent.Models;
namespace Azure.Mcp.Tools.SreAgent.Commands;

[JsonSerializable(typeof(AgentConnector))]
[JsonSerializable(typeof(AgentConnectorEnvelope))]
[JsonSerializable(typeof(AgentsCreateCommand.AgentsCreateCommandResult))]
// Agents + Skills (sub-agent A)
[JsonSerializable(typeof(AgentsDeleteCommand.AgentsDeleteCommandResult))]
[JsonSerializable(typeof(AgentsGetCommand.AgentsGetCommandResult))]
[JsonSerializable(typeof(AgentsListCommand.AgentsListCommandResult))]
[JsonSerializable(typeof(AgentsToolsCreateCommand.AgentsToolsCreateCommandResult))]
[JsonSerializable(typeof(AgentsToolsGetCommand.AgentsToolsGetCommandResult))]
[JsonSerializable(typeof(AgentsToolsListCommand.AgentsToolsListCommandResult))]
[JsonSerializable(typeof(CommonPromptEnvelope))]
[JsonSerializable(typeof(CommonPromptProperties))]
[JsonSerializable(typeof(ConnectorTestResult))]
[JsonSerializable(typeof(ConnectorToolInfo))]
[JsonSerializable(typeof(ConnectorsCreateKustoCommand.ConnectorsCreateKustoCommandResult))]
[JsonSerializable(typeof(ConnectorsCreateMcpCommand.ConnectorsCreateMcpCommandResult))]
[JsonSerializable(typeof(ConnectorsDeleteCommand.ConnectorsDeleteCommandResult))]
[JsonSerializable(typeof(ConnectorsGetCommand.ConnectorsGetCommandResult))]
[JsonSerializable(typeof(ConnectorsListCommand.ConnectorsListCommandResult))]
[JsonSerializable(typeof(ConnectorsTestCommand.ConnectorsTestCommandResult))]
[JsonSerializable(typeof(Dictionary<string, object>))]
[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSerializable(typeof(DocumentInfo))]
[JsonSerializable(typeof(ExtendedAgentResourceEnvelope))]
[JsonSerializable(typeof(HookDefinition))]
[JsonSerializable(typeof(HookEnvelope))]
[JsonSerializable(typeof(HookSpec))]
[JsonSerializable(typeof(HooksDeleteCommand.HooksDeleteCommandResult))]
// Connectors + Hooks (sub-agent B)
[JsonSerializable(typeof(HooksGetCommand.HooksGetCommandResult))]
[JsonSerializable(typeof(HooksListCommand.HooksListCommandResult))]
[JsonSerializable(typeof(HooksThreadActivateCommand.HooksThreadActivateCommandResult))]
[JsonSerializable(typeof(HooksThreadDeactivateCommand.HooksThreadDeactivateCommandResult))]
[JsonSerializable(typeof(HooksThreadListCommand.HooksThreadListCommandResult))]
[JsonSerializable(typeof(IncidentFilter))]
[JsonSerializable(typeof(IncidentFilterPayload))]
[JsonSerializable(typeof(IncidentHandler))]
[JsonSerializable(typeof(IncidentThreadCreateRequest))]
[JsonSerializable(typeof(IncidentThreadResponse))]
[JsonSerializable(typeof(List<AgentConnector>))]
[JsonSerializable(typeof(List<AgentConnectorEnvelope>))]
[JsonSerializable(typeof(List<CommonPromptEnvelope>))]
[JsonSerializable(typeof(List<ConnectorToolInfo>))]
[JsonSerializable(typeof(List<DocumentInfo>))]
[JsonSerializable(typeof(List<HookEnvelope>))]
[JsonSerializable(typeof(List<IncidentFilter>))]
[JsonSerializable(typeof(List<IncidentHandler>))]
[JsonSerializable(typeof(List<MemorySearchResult>))]
[JsonSerializable(typeof(List<SreAgentResource>))]
[JsonSerializable(typeof(List<SreAgentScheduledTask>))]
[JsonSerializable(typeof(List<SreAgentThread>))]
[JsonSerializable(typeof(List<SreAgentThreadMessage>))]
[JsonSerializable(typeof(List<SreAgentTool>))]
[JsonSerializable(typeof(List<SreAgentToolParameter>))]
[JsonSerializable(typeof(List<SreSkill>))]
[JsonSerializable(typeof(List<SreSubAgent>))]
[JsonSerializable(typeof(List<ThreadHookInfo>))]
[JsonSerializable(typeof(List<ThreadListItem>))]
[JsonSerializable(typeof(List<object>))]

// Threads + ScheduledTasks (sub-agent C)
[JsonSerializable(typeof(MemorySearchResult))]
[JsonSerializable(typeof(ScheduledTasksDeleteCommand.ScheduledTaskOperationResult))]
[JsonSerializable(typeof(ScheduledTasksGetCommand.ScheduledTasksGetCommandResult))]
[JsonSerializable(typeof(ScheduledTasksListCommand.ScheduledTasksListCommandResult))]
[JsonSerializable(typeof(SkillsCreateCommand.SkillsCreateCommandResult))]
[JsonSerializable(typeof(SkillsDeleteCommand.SkillsDeleteCommandResult))]
[JsonSerializable(typeof(SkillsListCommand.SkillsListCommandResult))]
[JsonSerializable(typeof(SreAgentApprovalRequest))]
[JsonSerializable(typeof(SreAgentDeleteResult))]
[JsonSerializable(typeof(SreAgentInvestigationResult))]
[JsonSerializable(typeof(SreAgentPagedResponse<SreAgentScheduledTask>))]
[JsonSerializable(typeof(SreAgentPagedResponse<SreAgentThread>))]
[JsonSerializable(typeof(SreAgentPagedResponse<SreAgentThreadMessage>))]
[JsonSerializable(typeof(SreAgentResource))]
[JsonSerializable(typeof(SreAgentScheduledTask))]
[JsonSerializable(typeof(SreAgentScheduledTaskCreateRequest))]
[JsonSerializable(typeof(SreAgentTextResult))]
[JsonSerializable(typeof(SreAgentThread))]
[JsonSerializable(typeof(SreAgentThreadActionsStatus))]
[JsonSerializable(typeof(SreAgentThreadCreateRequest))]
[JsonSerializable(typeof(SreAgentThreadIncidentStatus))]
[JsonSerializable(typeof(SreAgentThreadMessage))]
[JsonSerializable(typeof(SreAgentThreadMessageRequest))]

// Incidents + Workflows + Docs + Architecture (sub-agent D)
[JsonSerializable(typeof(SreAgentThreadOperationResult))]
[JsonSerializable(typeof(SreAgentThreadStatus))]
[JsonSerializable(typeof(SreAgentTool))]
[JsonSerializable(typeof(SreAgentToolCreateRequest))]
[JsonSerializable(typeof(SreAgentToolParameter))]
[JsonSerializable(typeof(SreAgentToolProperties))]
[JsonSerializable(typeof(SreSkill))]
[JsonSerializable(typeof(SreSkillCreateRequest))]
[JsonSerializable(typeof(SreSkillProperties))]
[JsonSerializable(typeof(SreSubAgent))]
[JsonSerializable(typeof(SreSubAgentCreateRequest))]
[JsonSerializable(typeof(SreSubAgentProperties))]
[JsonSerializable(typeof(ThreadHookInfo))]
[JsonSerializable(typeof(ThreadHooksResponse))]
[JsonSerializable(typeof(ThreadListItem))]
[JsonSerializable(typeof(ThreadsGetCommand.ThreadsGetCommandResult))]
[JsonSerializable(typeof(ThreadsListCommand.ThreadsListCommandResult))]
[JsonSerializable(typeof(string[]))]

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class SreAgentJsonContext : JsonSerializerContext
{
}
