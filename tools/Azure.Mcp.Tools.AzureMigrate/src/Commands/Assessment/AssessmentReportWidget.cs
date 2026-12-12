// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.AzureMigrate.Commands.BusinessCase;
using Microsoft.Mcp.Core.Areas.Server.McpApps;

namespace Azure.Mcp.Tools.AzureMigrate.Commands.Assessment;

/// <summary>
/// POC: MCP Apps card for the assessment status tool. It renders the assessment report ('report', Markdown) of the status result it
/// is shown with, using the business case report card in assessment mode, with download buttons for the documents and Excel
/// workbooks. Like that card it does not track anything itself: the agent waits with the assessment wait tool and then calls the
/// status tool once, so the card appears together with the agent's reply. Turned off with the same setting as the business case card.
/// </summary>
internal static class AssessmentReportWidget
{
    internal const string ResourceUri = "ui://azurecatalyst/assessment-report-v3.html";

    internal const string Title = "Azure Catalyst · Azure cost estimate";

    internal static bool IsEnabled => BusinessCaseReportWidget.IsEnabled;

    /// <summary>Registers the card for the assessment status command when enabled.</summary>
    internal static void Register(string commandId)
    {
        if (IsEnabled)
        {
            McpAppRegistry.Register(commandId, new McpAppWidget(ResourceUri, "Azure Catalyst Azure cost estimate report", Html, [], Title));
        }
    }

    internal static readonly string Html = BusinessCaseReportWidget.Html
        .Replace("var MODE = 'businesscase';", "var MODE = 'assessment';", StringComparison.Ordinal)
        .Replace($"<title>{BusinessCaseReportWidget.Title}</title>", $"<title>{Title}</title>", StringComparison.Ordinal)
        .Replace($"name: '{BusinessCaseReportWidget.Title}'", $"name: '{Title}'", StringComparison.Ordinal)
        .Replace("id=\"title\">Business case<", "id=\"title\">Azure cost estimate<", StringComparison.Ordinal)
        .Replace("&#10530; View full ROI report</button>", "&#10530; View full report</button>", StringComparison.Ordinal)
        .Replace("Download ROI.md</button>", "&#11015; Documents</button>", StringComparison.Ordinal)
        .Replace("&#11015; Download artifacts</button>", "&#11015; Excel workbooks</button>", StringComparison.Ordinal)
        .Replace("Waiting for the business case...", "Waiting for the Azure cost estimate...", StringComparison.Ordinal);
}
