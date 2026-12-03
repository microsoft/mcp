// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization.Metadata;
using Azure.Mcp.Tools.AppService.Commands;
using Azure.Mcp.Tools.AppService.Commands.Database;
using Azure.Mcp.Tools.AppService.Commands.Webapp;
using Azure.Mcp.Tools.AppService.Commands.Webapp.Deployment;
using Azure.Mcp.Tools.AppService.Commands.Webapp.Diagnostic;
using Azure.Mcp.Tools.AppService.Commands.Webapp.Settings;
using Azure.Mcp.Tools.AppService.Models;
using Azure.ResourceManager.AppService.Models;

namespace Azure.Mcp.Tools.AppService.Tests.Commands;

internal static class AppServiceJsonResultFixtures
{
    private static readonly DateTime ConfiguredAt = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
    private static readonly DateTimeOffset Timestamp = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    public static IEnumerable<(string Name, JsonTypeInfo TypeInfo, object Result)> All()
    {
        yield return ("AppSettingsGet", AppServiceJsonContext.Default.AppSettingsGetResult,
            new AppSettingsGetCommand.AppSettingsGetResult(new Dictionary<string, string> { ["CUSTOM_SETTING"] = "", ["camelSetting"] = "value", ["NULL_SETTING"] = null! }));
        yield return ("AppSettingsGetNull", AppServiceJsonContext.Default.AppSettingsGetResult,
            new AppSettingsGetCommand.AppSettingsGetResult(null!));
        yield return ("AppSettingsUpdate", AppServiceJsonContext.Default.AppSettingsUpdateResult,
            new AppSettingsUpdateCommand.AppSettingsUpdateResult("Updated"));
        yield return ("AppSettingsUpdateNull", AppServiceJsonContext.Default.AppSettingsUpdateResult,
            new AppSettingsUpdateCommand.AppSettingsUpdateResult(null!));
        yield return ("DatabaseAdd", AppServiceJsonContext.Default.DatabaseAddResult,
            new DatabaseAddCommand.DatabaseAddResult(new DatabaseConnectionInfo { DatabaseType = null!, DatabaseServer = "", ConfiguredAt = ConfiguredAt }));
        yield return ("DatabaseAddNull", AppServiceJsonContext.Default.DatabaseAddResult,
            new DatabaseAddCommand.DatabaseAddResult(null!));
        yield return ("DeploymentGet", AppServiceJsonContext.Default.DeploymentGetResult,
            new DeploymentGetCommand.DeploymentGetResult(
            [
                new("id", null!, "", false, 0, null!, "deployer", null, null),
                new(null!, "type", "kind", true, 4, "author", null!, Timestamp, Timestamp)
            ]));
        yield return ("DeploymentGetNull", AppServiceJsonContext.Default.DeploymentGetResult,
            new DeploymentGetCommand.DeploymentGetResult(null!));
        yield return ("DetectorList", AppServiceJsonContext.Default.DetectorListResult,
            new DetectorListCommand.DetectorListResult([new("id", "name", "type", null, "", []), new(null!, null!, null!, "description", null, ["availability", null!])]));
        yield return ("DetectorListNull", AppServiceJsonContext.Default.DetectorListResult,
            new DetectorListCommand.DetectorListResult(null!));
        yield return ("DetectorDiagnose", AppServiceJsonContext.Default.DetectorDiagnoseResult,
            new DetectorDiagnoseCommand.DetectorDiagnoseResult(new(CreateDatasets(), new("id", "name", "type", null, null, null))));
        yield return ("DetectorDiagnoseEmptyDatasets", AppServiceJsonContext.Default.DetectorDiagnoseResult,
            new DetectorDiagnoseCommand.DetectorDiagnoseResult(new([], null!)));
        yield return ("DetectorDiagnoseNullDatasets", AppServiceJsonContext.Default.DetectorDiagnoseResult,
            new DetectorDiagnoseCommand.DetectorDiagnoseResult(new(null!, new("id", "name", "type", null, null, null))));
        yield return ("DetectorDiagnoseNull", AppServiceJsonContext.Default.DetectorDiagnoseResult,
            new DetectorDiagnoseCommand.DetectorDiagnoseResult(null!));
        yield return ("WebappChangeState", AppServiceJsonContext.Default.WebappChangeStateResult,
            new WebappChangeStateCommand.WebappChangeStateResult("Started"));
        yield return ("WebappChangeStateNull", AppServiceJsonContext.Default.WebappChangeStateResult,
            new WebappChangeStateCommand.WebappChangeStateResult(null!));
        yield return ("WebappGet", AppServiceJsonContext.Default.WebappGetResult,
            new WebappGetCommand.WebappGetResult(
            [
                new("name", null!, "", "kind", false, "Stopped", "rg", [], null, null!),
                new(null!, "type", "location", null!, null, null!, null!, null!, Timestamp, "")
            ]));
        yield return ("WebappGetNull", AppServiceJsonContext.Default.WebappGetResult,
            new WebappGetCommand.WebappGetResult(null!));
    }

    private static IList<DiagnosticDataset> CreateDatasets()
    {
        var populatedTable = new DataTableResponseObject { TableName = "" };
        populatedTable.Columns.Add(new DataTableResponseColumn { ColumnName = "column", DataType = null, ColumnType = "" });
        populatedTable.Columns.Add(new DataTableResponseColumn());
        populatedTable.Rows.Add(new List<string> { "value", null!, "" });
        populatedTable.Rows.Add(new List<string>());

        return
        [
            new DiagnosticDataset
            {
                Table = populatedTable,
                RenderingProperties = new DiagnosticDataRendering { RenderingType = (DiagnosticDataRenderingType)0, Title = null, Description = "" }
            },
            new DiagnosticDataset
            {
                Table = new DataTableResponseObject { TableName = null },
                RenderingProperties = new DiagnosticDataRendering { RenderingType = null, Title = "title" }
            },
            new DiagnosticDataset()
        ];
    }
}
