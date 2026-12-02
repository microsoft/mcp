// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Azure.Mcp.Tools.AzureMigrate.Helpers;
using Azure.Mcp.Tools.AzureMigrate.Options.Assessment;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.AzureMigrate.Commands.Assessment;

/// <summary>
/// POC: shows the Azure cost estimate settings card (<see cref="AssessmentSettingsWidget"/>) before an assessment is created. It calls
/// no service: the card posts the chosen settings to the chat, and the agent then creates the assessment with them. When the card is
/// turned off, the result asks the agent to ask for the target region and the main settings with its question tool instead.
/// </summary>
[CommandMetadata(
    Id = CommandId,
    Name = "settings",
    Title = "Show Azure Catalyst Assessment Settings",
    Description = "Shows the Azure cost estimate settings card, where the user picks the target location and the general and " +
        "advanced (server and SQL Server) settings before an assessment is created. " +
        "When: the user has accepted the offer to create an assessment (Azure cost estimate) for their inventory, or asked for " +
        "one, and the inventory is ready, but the settings card has not been shown for it yet. Call it instead of asking for the " +
        "target region or settings in text. " +
        "How: pass 'target-region' only if the user already gave one. " +
        "Returns: 'targetRegion' and 'instructions'. " +
        "Next: follow 'instructions'. Do not mention tool or parameter names to the user. " + ReplyFormat.ToolRule,
    OperationPlane = ToolOperationPlane.NotApplicable,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false,
    LocalRequired = false)]
public sealed class ShowAssessmentSettingsCommand : BaseCommand<ShowAssessmentSettingsOptions, ShowAssessmentSettingsCommand.AssessmentSettingsResult>
{
    internal const string CommandId = "e3a7c1d9-5b2f-4f8e-a6d4-2c9b8e1f7a35";

    /// <summary>The settings card result: the region to prefill and the reply instructions.</summary>
    public sealed record AssessmentSettingsResult(string? TargetRegion, string Instructions);

    /// <inheritdoc/>
    public override Task<CommandResponse> ExecuteAsync(CommandContext context, ShowAssessmentSettingsOptions options, CancellationToken cancellationToken)
    {
        AssessmentSettingsResult result = Run(options);
        context.Response.Status = HttpStatusCode.OK;
        context.Response.Results = ResponseResult.Create(result, AzureMigrateJsonContext.Default.AssessmentSettingsResult);
        context.Response.Message = string.Empty;
        return Task.FromResult(context.Response);
    }

    internal static AssessmentSettingsResult Run(ShowAssessmentSettingsOptions options)
    {
        string? region = AssessmentValidation.NormalizeRegion(options.TargetRegion);
        string instructions = AssessmentSettingsWidget.IsEnabled
            ? ReplyFormat.Reply(
                "'Azure cost estimate settings'.",
                "that the defaults are filled in and they can change the target location and settings in the card above; do not " +
                "list the settings.",
                "exactly 'Pick your settings in the card above and select Create.'") +
              " Then stop and wait. Do not create the assessment until the user's message starts with '" +
              AssessmentSettingsWidget.MessagePrefix + "', or the user says to go ahead with the defaults and has given a target " +
              "region; then create it with exactly those settings."
            : "Do not reply with the settings. " + ReplyFormat.AskRegion +
              "Then create the assessment with the answers.";
        return new AssessmentSettingsResult(region, instructions);
    }
}
