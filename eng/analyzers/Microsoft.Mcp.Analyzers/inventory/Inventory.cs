// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Concurrent;
using System.Text;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.MSBuild;
using Microsoft.Mcp.Analyzers;

internal static class Inventory
{
    internal static async Task<int> RunAsync(string root, string reportPath, string? operation)
    {
        using var workspace = MSBuildWorkspace.Create(new Dictionary<string, string>
        {
            ["EnableJsonContextAnalyzers"] = "false",
            ["BuildProjectReferences"] = "false",
        });
        workspace.LoadMetadataForReferencedProjects = false;
        var failures = new ConcurrentQueue<string>();
        workspace.WorkspaceFailed += (_, eventArgs) =>
        {
            if (eventArgs.Diagnostic.Kind == WorkspaceDiagnosticKind.Failure)
            {
                failures.Enqueue(eventArgs.Diagnostic.Message);
            }
        };
        // Roslyn 4.x's solution loader does not understand slnx; load its production projects directly.
        var projectPaths = XDocument.Load(Path.Combine(root, "Microsoft.Mcp.slnx")).Descendants("Project")
            .Select(element => Path.GetFullPath(Path.Combine(root, (string)element.Attribute("Path")!)))
            .Where(path => IsProduction(root, path)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        foreach (var path in projectPaths)
        {
            if (!workspace.CurrentSolution.Projects.Any(project => string.Equals(project.FilePath, path, StringComparison.OrdinalIgnoreCase)))
            {
                await workspace.OpenProjectAsync(path);
            }
        }
        var solution = workspace.CurrentSolution;
        var report = new StringBuilder("# JSON context diagnostic inventory\n\n")
            .AppendLine("All rules are explicitly enabled for this audit, including for projects that opt out of the build analyzers.")
            .AppendLine("Suppressed diagnostics are included. Counts are actual analyzer diagnostics, not text matches.")
            .AppendLine()
            .AppendLine("| Assembly | Context | Diagnostics |")
            .AppendLine("| --- | --- | --- |");
        var totals = new Dictionary<string, int>(StringComparer.Ordinal);
        var fixes = new Dictionary<string, (string Content, string? Rename)>(StringComparer.OrdinalIgnoreCase);
        var analyzerOptions = new CompilationWithAnalyzersOptions(
            new AnalyzerOptions([]), onAnalyzerException: null, concurrentAnalysis: true,
            logAnalyzerExecutionTime: false, reportSuppressedDiagnostics: true);
        int assemblies = 0;
        int suppressedCount = 0;
        foreach (var project in solution.Projects.OrderBy(project => project.Name, StringComparer.Ordinal))
        {
            if (project.FilePath is null || !IsProduction(root, project.FilePath))
            {
                continue;
            }
            Console.WriteLine($"Analyzing {project.Name}");
            var compilation = await project.GetCompilationAsync()
                ?? throw new InvalidOperationException($"Compilation unavailable: {project.FilePath}");
            compilation = compilation.WithOptions(compilation.Options.WithSpecificDiagnosticOptions(
                compilation.Options.SpecificDiagnosticOptions.SetItems(JsonContextRules.All.Select(rule =>
                    new KeyValuePair<string, ReportDiagnostic>(rule.Id, ReportDiagnostic.Warn)))));
            var diagnostics = await compilation.WithAnalyzers([new JsonContextAnalyzer()], analyzerOptions).GetAnalyzerDiagnosticsAsync();
            var analyzerErrors = diagnostics.Where(diagnostic => diagnostic.Id == "AD0001").ToArray();
            if (analyzerErrors.Length != 0)
            {
                throw new InvalidOperationException(string.Join(Environment.NewLine, analyzerErrors.Select(item => item.ToString())));
            }
            var violations = diagnostics.Where(diagnostic => diagnostic.Id.StartsWith("MSMCPJSON", StringComparison.Ordinal)).ToArray();
            if (violations.Length == 0)
            {
                continue;
            }
            assemblies++;
            suppressedCount += violations.Count(diagnostic => diagnostic.IsSuppressed);
            foreach (var group in violations.GroupBy(diagnostic => diagnostic.Id))
            {
                totals[group.Key] = totals.GetValueOrDefault(group.Key) + group.Count();
            }
            var contexts = violations.SelectMany(diagnostic => diagnostic.Properties["Contexts"]!.Split(';'))
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
            foreach (var context in contexts)
            {
                var counts = violations.Where(diagnostic => diagnostic.Properties["Contexts"]!.Split(';').Contains(context))
                    .GroupBy(diagnostic => diagnostic.Id).OrderBy(group => group.Key)
                    .Select(group => $"{group.Key}: {group.Count()} ({group.Count(diagnostic => diagnostic.IsSuppressed)} suppressed)");
                report.AppendLine($"| {project.Name} | {context} | {string.Join(", ", counts)} |");
            }
            if (operation == "--fix")
            {
                foreach (var group in violations.Where(JsonContextFixes.CanFix)
                    .GroupBy(diagnostic => diagnostic.Location.SourceTree!))
                {
                    var tree = group.Key;
                    fixes.Add(tree.FilePath, (JsonContextFixes.FixText(tree, compilation.GetSemanticModel(tree), group).ToString(),
                        JsonContextFixes.RenamedFile(tree, group)));
                }
            }
        }
        report.AppendLine().AppendLine($"Violating assemblies: {assemblies}. Total diagnostics: {totals.Values.Sum()}.");
        report.AppendLine($"Suppressed diagnostics: {suppressedCount}. Active diagnostics: {totals.Values.Sum() - suppressedCount}.");
        foreach (var total in totals.OrderBy(entry => entry.Key))
        {
            report.AppendLine($"- {total.Key}: {total.Value}");
        }
        if (failures.Count != 0)
        {
            report.AppendLine().AppendLine("## Workspace failures (inventory incomplete)");
            foreach (var failure in failures.Distinct())
            {
                report.AppendLine(failure);
            }
        }
        await File.WriteAllTextAsync(reportPath, report.ToString());
        if (failures.Count == 0)
        {
            foreach (var fix in fixes)
            {
                // Preserve the original BOM and newline style; Roslyn text changes do not reformat unrelated code.
                var bytes = await File.ReadAllBytesAsync(fix.Key);
                bool bom = bytes.Length >= 3 && bytes[0] == 0xef && bytes[1] == 0xbb && bytes[2] == 0xbf;
                await File.WriteAllTextAsync(fix.Key, fix.Value.Content, new UTF8Encoding(bom));
                if (fix.Value.Rename is { } name)
                {
                    File.Move(fix.Key, Path.Combine(Path.GetDirectoryName(fix.Key)!, name));
                }
            }
        }
        Console.WriteLine($"Report: {reportPath}; {totals.Values.Sum()} diagnostics; {failures.Count} workspace failures.");
        return failures.Count == 0 ? 0 : 1;
    }

    private static bool IsProduction(string root, string projectPath)
    {
        var relative = Path.GetRelativePath(root, projectPath).Replace('\\', '/');
        return (relative.StartsWith("core/", StringComparison.Ordinal)
                || relative.StartsWith("tools/", StringComparison.Ordinal)
                || relative.StartsWith("servers/", StringComparison.Ordinal))
            && relative.Contains("/src/", StringComparison.Ordinal);
    }
}
