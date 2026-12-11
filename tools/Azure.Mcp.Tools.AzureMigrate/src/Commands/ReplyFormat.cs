// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.AzureMigrate.Commands;

/// <summary>
/// The fixed reply format every Azure Catalyst tool result asks the agent to use, so replies are short and look the same across
/// tools: a hard limit of 3 short lines (a headline, one details line with exact figures or the issue found, and one 'Next step:'
/// line that moves the user along the migration journey or tells them how to fix an error). Progress messages while an operation
/// runs are not replies and keep their own one-line rule.
/// </summary>
internal static class ReplyFormat
{
    internal const string Rules =
        "HARD LIMIT: reply to the user in at most 3 short lines of text in total, and nothing else: " +
        "line 1 a headline in bold; " +
        "line 2 (only if needed) one sentence of at most 25 words with the key exact figures or the issue found, taken from this " +
        "result without inventing details (leave out a figure the result does not give, never say it is missing); " +
        "line 3 starting with '**Next step:**' in bold. Put each line in its own paragraph, separated by a blank line, so the " +
        "'**Next step:**' line always starts on a new line. " +
        "Never use tables, bullet lists, headings or extra paragraphs, and never repeat or re-list what a card above already " +
        "shows (servers, VMs, costs or report sections). A link asked for below goes inside line 2, together with any note asked for with it (these do not count toward the 25 words); only a code block explicitly " +
        "asked for below may follow the 3 lines. No greeting, preamble, recap of earlier messages, closing questions or extra " +
        "offers, and no tool or parameter names. Use plain, top-level words: never say 'assessment', 'HA', 'heterogeneous', 'TCO' or 'evaluation' to the user; call it the 'Azure cost estimate' (the only exception is the '**Next step:**' line, which may use the words of the example a tool gives for it). Check the reply before sending: if it is longer than 3 lines, shorten it.";

    /// <summary>Reply-length rule added to every Azure Catalyst tool description, so it also covers replies Copilot writes on its
    /// own (for example after a wait gives up or a tool fails), not only replies that follow a tool result.</summary>
    internal const string ToolRule =
        "HARD LIMIT for every reply to the user about Azure Catalyst, including after a timeout or error: at most 3 short lines " +
        "(a bold headline, one short sentence of key facts, and a '**Next step:**' line in bold on its own new line, each separated " +
        "by a blank line). No tables, bullet lists, headings or extra " +
        "paragraphs, and never re-list servers, files or report content. Never say 'assessment', 'HA', 'heterogeneous' or 'TCO' to the user; say 'Azure cost estimate' (except in a '**Next step:**' line using the words of the example a tool gives for it).";

    /// <summary>
    /// Returns the instruction for a '**Next step:**' that guides the user to the next stage of the migration journey
    /// (inventory, Azure cost estimate, ROI summary, migration plan): the agent words the offer itself to fit the conversation
    /// instead of copying a fixed sentence, and waits for the user to accept before starting that stage.
    /// </summary>
    internal static string NextStage(string offer, string example) =>
        $"in your own words, one short question of at most 90 characters, in the same plain, friendly style and length as " +
        $"'{example}', that guides the user to the next stage of their migration journey: {offer}. Word it to fit the " +
        "conversation rather than copying the example, then stop and wait for the user's reply; do not start that stage, or ask " +
        "for any of its inputs, in this turn.";

    /// <summary>Journey step after an inventory is ready: the Azure cost estimate.</summary>
    internal static readonly string AfterInventory =
        NextStage("offer to create an assessment for this inventory",
            "Want me to create an assessment for this inventory?") +
        " In this '**Next step:**' line call it an 'assessment', never an 'Azure cost estimate' or 'cost estimate'." +
        " Do this even if the user asked earlier for a business case, business proposal or ROI summary: that is only offered " +
        "after the Azure cost estimate is ready.";

    /// <summary>Journey step after the Azure cost estimate is ready: confirm the recommendations, then the ROI summary.</summary>
    internal static readonly string AfterAssessment =
        NextStage("ask whether the recommendations above look right and, if so, offer to build the ROI summary",
            "Review the recommendations above. Do they look right? If yes, I'll build the ROI summary.");

    /// <summary>
    /// How to look for the customer's target region in the user's Microsoft 365 content (email, Teams, meetings) before asking,
    /// so a region the customer already stated is suggested with its source instead of asked again.
    /// </summary>
    internal const string RegionFromEmail =
        "Before calling, when the user has not given a target region in this conversation, search their recent email, Teams " +
        "chats and meetings, including sent mail, for the Azure region this customer wants. Run short separate searches, not " +
        "one long query: first the customer or company name from this conversation on its own (for example 'Coca-Cola'), then " +
        "'region', then 'Azure region'. Do not add workload words such as VMware, SQL, migration or assessment to the queries. " +
        "Open the most recent matches and read the text: the region can be written naturally (for example 'keep everything in " +
        "West US 2'), so map any Azure region name you see to the region. Ignore matches that are not about this customer. " +
        "If you find one, first tell the user where you found it and ask with your question tool, for example: 'I see the " +
        "assessment region as West US 2 in your email to Pavan on 11 Dec. Do you want to continue creating the assessment in " +
        "the same region or choose a different region?', with the choices 'Continue in West US 2' and 'Choose a different " +
        "region', and wait for the answer. If they continue, create the assessment right away in that region with the " +
        "defaults, without the settings card. If they choose a different region, show the settings card without " +
        "'target-region'. If you find more than one region, ask about the most recent and mention the others. If you find " +
        "none, show the settings card without 'target-region'. ";

    /// <summary>How to ask the user for a missing target region.</summary>
    internal const string AskRegion =
        "Ask for a missing target region with your question tool that shows choices (a dropdown), offering common regions such as " +
        "Central India, East US, West Europe, UK South, Southeast Asia and Australia East, not in text. If you found a target " +
        "region in the user's email, Teams chats or meetings, offer it as the first choice and default, and name its source in " +
        "the question (for example 'West US 2 (from your email to Pavan on 11 Dec)'). In the same question, " +
        "unless the user already gave it, also ask for the program/offer as a dropdown with these choices, defaulting to the " +
        "first: 'Pay-As-You-Go' (Retail), 'Enterprise Agreement Support' (EA) and 'Microsoft Customer Agreement' (MCA); pass " +
        "the value in brackets as the licensing program. If they pick EA or MCA, then ask for the subscription ID to use for " +
        "their negotiated pricing and pass it as the billing subscription ID. " +
        "In the same question, unless the user already gave it, also ask for the default savings option as a dropdown with these choices, " +
        "defaulting to the third: 'None' (None), '1 year reserved as applicable' (RI1Year), '3 years reserved as applicable' " +
        "(RI3Year), '1 year savings plan or 1 year reservation (as applicable)' (SavingsPlan1Year) and '3 year savings plan or " +
        "3 year reservation (as applicable)' (SavingsPlan3Year); pass the value in brackets as the savings option. ";

    /// <summary>Journey step after a business case is ready.</summary>
    internal static readonly string AfterBusinessCase =
        NextStage("offer to plan the migration waves, starting with the servers that save the most",
            "Want me to plan the migration waves, starting with the servers that save the most?");

    /// <summary>Returns the reply instructions with the content of the headline, the details line and the next step.</summary>
    internal static string Reply(string headline, string details, string nextStep) =>
        $"{Rules} Headline: {headline} Details line (pick only what fits in one short sentence): {details} Next step: {nextStep}";

    /// <summary>Returns the reply instructions when a card already shows the result: only the next step line.</summary>
    internal static string NextStepOnly(string nextStep) =>
        "The card above already shows the full result. Reply with ONLY one line in bold, '**Next step:** ' followed by " +
        $"{nextStep} This overrides the 3-line rule: no headline line and no details line. Do not add a headline, summary, " +
        "figures, recap, links, tables or any other text before or after it, and do not mention any caveat, warning, data gap, " +
        "held-back or unknown figure, licence or Azure Hybrid Benefit note found in 'report' or any other field: the card " +
        "already shows them.";

    /// <summary>Returns the reply instructions for an error: the cause from the result, then how to fix it and carry on.</summary>
    internal static string Failure(string headline, string nextStep) =>
        Reply(headline, "the cause from 'errorMessage' or 'error' in plain language, quoting any figures or names exactly, and what " +
            "in the user's input or file causes it when the result says so.", nextStep);
}
