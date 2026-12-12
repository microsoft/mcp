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
/// no service: it hands the card the inventory session and operation. The agent then waits with the wait tool (session only) while
/// the card's Create starts the assessment itself, and the wait tool picks it up from <see cref="AssessmentStartRegistry"/> and tracks
/// it to the report. When the
/// card is turned off, the result asks the agent to ask for the target region and the main settings with its question tool instead.
/// </summary>
[CommandMetadata(
    Id = CommandId,
    Name = "settings",
    Title = "Opening estimate settings",
    Description = "Shows the Azure cost estimate settings card, where the user picks the target location and the " +
        "general settings (pricing and licensing) before an assessment is created. " +
        "Prerequisite: a completed inventory in this conversation (inventory create, upload and wait until complete); without " +
        "one, call the inventory create tool instead. " +
        "When: the user has accepted the offer to create an assessment (Azure cost estimate) for their inventory, or asked for " +
        "one, and the inventory is ready, but the settings card has not been shown for it yet. Call it instead of asking for the " +
        "target region or settings in text. Do not call it when the user has already given a target region in this conversation " +
                "(for example they named one earlier, or said yes to an offer that named one): call the assessment create tool directly " +
                "with that region and the defaults instead. " +
        "How: pass 'session-id' (the 'sessionId' of the user's inventory) and 'inventory-operation-id' (the 'operationId' of its " +
        "latest inventory operation), so the card can pass them back with the picked settings. " +
        ReplyFormat.RegionFromEmail +
        "Returns: 'targetRegion', 'sessionId', 'inventoryOperationId' and 'instructions'. " +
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

    /// <summary>The settings card result: the region to prefill, the inventory the card assesses and the reply instructions.</summary>
    public sealed record AssessmentSettingsResult(string? TargetRegion, string? SessionId, string? InventoryOperationId, string Instructions);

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
              " " + AssessmentStages.WaitForCardInstructions +
              " If a later user message starts with '" + AssessmentSettingsWidget.MessagePrefix + "' instead, create the " +
              "assessment with exactly those settings and this inventory. If the user says to go ahead with the defaults and has " +
              "given a target region, create it with the defaults."
            : "Do not reply with the settings. " + ReplyFormat.AskRegion +
              "Then create the assessment with the answers.";
        if (AssessmentSettingsWidget.IsEnabled)
        {
            AssessmentStartRegistry.Reset(options.SessionId);
        }

        return new AssessmentSettingsResult(region, Blank(options.SessionId), Blank(options.InventoryOperationId), instructions);
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
