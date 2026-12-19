import assert from "node:assert/strict";
// cspell:ignore activityloglist databaselist
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import test from "node:test";
import { changeTarget, changeUsage, usageTable } from "./credit.mjs";
import { buildSummary, classifyFailure, sanitize } from "./summarize.mjs";

test("buildSummary counts failed MCP calls even when the spec has no tool-failure objective", () => {
    const run = fs.mkdtempSync(path.join(os.tmpdir(), "summarize-"));
    const json = (file, value) => {
        fs.mkdirSync(path.dirname(path.join(run, file)), { recursive: true });
        fs.writeFileSync(path.join(run, file), typeof value === "string" ? value : JSON.stringify(value));
    };
    const summary = { passRate: 0, score: 0, count: 1, scenarios: {} };
    json("plan.json", { serverName: "azmcp", iterations: 0, spec: {}, evaluations: [{ relative: "e.eval.yaml", stimuli: ["s"], heldOut: false }] });
    json("report.json", { name: "n", status: "baseline-completed", models: ["m"], iterations: [], baseline: summary });
    const call = (id, toolName, args) => ({ type: "tool_call", data: { toolCallId: id, toolName, arguments: args } });
    json(path.join("baseline-results", "t", "trials.jsonl"), JSON.stringify({
        type: "trial-result", stimulus: "s", model: "m", trialIndex: 0, status: "success", gradeResult: { passed: false, details: [] },
        trajectory: { events: [
            call("1", "azmcp-functionapp", { command: "functionapp_get" }),
            { type: "tool_result", data: { toolCallId: "1", success: false, result: "Request rejected due to unknown arguments: resource-group" } },
            call("2", "azmcp-monitor", { command: "monitor_activitylog_list" }),
            { type: "tool_result", data: { toolCallId: "2", success: true, result: "{}" } },
            call("3", "powershell", { command: "az account show" }),
        ] },
    }));
    try {
        const text = buildSummary(run);
        assert.match(text, /## Failed MCP calls by type[\s\S]*\| Arguments that don't exist \| 1 \|/);
        assert.match(text, /\| s \| Fail \| 1 \|/);
    } finally {
        fs.rmSync(run, { recursive: true, force: true });
    }
});

test("changeUsage reports which changed commands the trials called", () => {
    assert.deepEqual(changeTarget("tools/Azure.Mcp.Tools.Monitor/src/Commands/ActivityLog/ActivityLogListCommand.cs"),
        { label: "Monitor ActivityLogList", toolset: "monitor", command: "activityloglist", file: "tools/Azure.Mcp.Tools.Monitor/src/Commands/ActivityLog/ActivityLogListCommand.cs" });
    assert.equal(changeTarget("tools/Azure.Mcp.Tools.Sql/src/Options/Database/ListOptions.cs").command, "databaselist");
    assert.equal(changeTarget("tools/Azure.Mcp.Tools.Monitor/src/Services/MonitorService.cs").label, "Monitor toolset (shared code)");
    assert.equal(changeTarget("tools/Azure.Mcp.Tools.Monitor/tests/Azure.Mcp.Tools.Monitor.Tests/ActivityLogListCommandTests.cs"), undefined);
    assert.equal(changeTarget("servers/Azure.Mcp.Server/changelog-entries/x.yaml"), undefined);
    const trials = [
        { passed: true, toolCalls: [{ tool: "monitor", command: "activitylog_list", failed: false }] },
        { passed: false, toolCalls: [{ tool: "monitor_activitylog_list", failed: true }, { tool: "monitor", command: "workspace_list", failed: false },
            { tool: "monitor", command: "activitylog list", failed: true, failure: { type: "Wrong command name" } }] },
        { passed: false, toolCalls: [{ tool: "monitor", command: "workspace_list", failed: false }] },
    ];
    const usage = changeUsage([
        "tools/Azure.Mcp.Tools.Monitor/src/Commands/ActivityLog/ActivityLogListCommand.cs",
        "tools/Azure.Mcp.Tools.Monitor/src/Services/MonitorService.cs",
        "tools/Azure.Mcp.Tools.FunctionApp/src/Commands/FunctionApp/FunctionAppGetCommand.cs",
        "core/Azure.Mcp.Core/src/Thing.cs",
    ], trials);
    assert.deepEqual(usage.map(item => [item.label, item.trials, item.calls, item.failed, item.passRateCalling, item.passRateOther]), [
        ["Monitor ActivityLogList", 2, 2, 1, 0.5, 0],
        ["Monitor toolset (shared code)", 3, 4, 1, 1 / 3, undefined],
        ["FunctionApp FunctionAppGet", 0, 0, 0, undefined, 1 / 3],
        ["Code outside a toolset", 0, 0, 0, undefined, 1 / 3],
    ]);
    const text = usageTable(usage);
    assert.match(text, /\| Code outside a toolset \| 1 \| not measured \|/);
    assert.match(text, /No trial called: `FunctionApp FunctionAppGet`\./);
});

test("classifyFailure groups MCP and service errors", () => {
    assert.deepEqual(classifyFailure("The command 'log query' is not available for the 'monitor' tool"),
        { type: "Wrong command name", detail: "log query" });
    assert.deepEqual(classifyFailure("Request rejected due to unknown arguments: resource-group, table-name"),
        { type: "Arguments that don't exist", detail: "resource-group, table-name" });
    assert.equal(classifyFailure("unknown arguments: app (did you mean 'function-app'?). Valid arguments for this command: x").detail, "app");
    assert.deepEqual(classifyFailure("Missing Required options: --table - Review the tool description"),
        { type: "Missing required option", detail: "--table" });
    assert.equal(classifyFailure('{"status":400,"message":"Log Analytics rejected the KQL query"}').type, "Query rejected by the service (400)");
    assert.equal(classifyFailure('{"status":400,"message":"Suspicious boolean tautology pattern"}').type, "Rejected by input validation (400)");
    assert.equal(classifyFailure('{"status":403}').type, "Authentication or authorization (403)");
    assert.equal(classifyFailure('{"status":503}').type, "Server error (503)");
    assert.equal(classifyFailure("The operation timed out").type, "Timeout");
});

test("sanitize removes local paths, redacted values and optionally GUIDs", () => {
    const text = String.raw`See C:\runs\abc\iteration-2\tests.log in C:/repo/tools; rg prefix_rg-lab; sub 11111111-2222-3333-4444-555555555555`;
    const options = { runDirectory: String.raw`C:\runs\abc`, repo: String.raw`C:\repo`, redact: ["prefix_rg-lab"] };
    assert.equal(sanitize(text, options), String.raw`See <run>\iteration-2\tests.log in <repo>/tools; rg <redacted>; sub <guid>`);
    assert.match(sanitize(text, { ...options, replaceIds: false }), /11111111-2222-3333-4444-555555555555/);
});
