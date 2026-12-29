import assert from "node:assert/strict";
// cspell:ignore activityloglist databaselist
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import test from "node:test";
import { changeTarget, changeUsage, usageTable } from "./credit.mjs";
import { validateDiagnosis } from "./hillclimb.mjs";
import { buildSummary, causes, classifyFailure, failureCause, sanitize } from "./summarize.mjs";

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
test("buildSummary separates tool gaps, tool use, sign-in and reasoning failures", () => {
    const run = fs.mkdtempSync(path.join(os.tmpdir(), "summarize-"));
    const json = (file, value) => {
        fs.mkdirSync(path.dirname(path.join(run, file)), { recursive: true });
        fs.writeFileSync(path.join(run, file), typeof value === "string" ? value : JSON.stringify(value));
    };
    const summary = { passRate: 0, score: 0, count: 6, scenarios: {} };
    const diagnosis = { evidence: [{ stimulus: "^sync", evidence: "80C83096" }] };
    json("plan.json", { serverName: "azmcp", iterations: 0, spec: { diagnosis },
        evaluations: [{ relative: "e.eval.yaml", stimuli: ["sync", "sync-gap", "other"], heldOut: false }] });
    json("report.json", { name: "n", status: "baseline-completed", models: ["m"], iterations: [], baseline: summary });
    const trial = (stimulus, index, ...calls) => JSON.stringify({
        type: "trial-result", stimulus, model: "m", trialIndex: index, status: "success", gradeResult: { passed: false, details: [] },
        trajectory: { events: calls.flatMap(([tool, result, success = true], id) => [
            { type: "tool_call", data: { toolCallId: String(id), toolName: tool, arguments: { command: "x" } } },
            { type: "tool_result", data: { toolCallId: String(id), success, result } },
        ]) },
    });
    const tenantError = '{"status":401,"message":"InvalidAuthenticationTokenTenant"}';
    json(path.join("baseline-results", "t", "trials.jsonl"), [
        trial("sync", 0, ["azmcp-storagesync", '{"lastSyncResultHex":"0x80C83096"}']),
        trial("sync", 1, ["azmcp-storagesync", "{}"]),
        trial("sync", 2, ["azmcp-arm", tenantError, false]),
        // Documentation can quote the code without reading the resource, and a tenant error on a side tool doesn't
        // explain a missing code when the File Sync call worked, so both are tool gaps.
        trial("sync-gap", 0, ["azmcp-documentation", "0x80C83096 means the firewall blocks sync"]),
        trial("sync-gap", 1, ["azmcp-storagesync", "{}"], ["azmcp-resourcehealth", tenantError, false]),
        trial("other", 0, ["azmcp-storagesync", "{}"]),
    ].join("\n"));
    try {
        const text = buildSummary(run);
        const section = text.split("## Failed trials by cause")[1]?.split("\n## ")[0];
        assert.ok(section, "missing cause section");
        for (const [cause, count] of [[causes.reasoning, 1], [causes.use, 1], [causes.auth, 1], [causes.gap, 2], [causes.unclassified, 1]]) {
            assert.ok(section.includes(`| ${cause} | ${count} |`), `expected ${count} trial(s) for ${cause}`);
        }
        assert.match(text, /\*\*sync t0\*\* \(reasoning\)/);
        assert.doesNotMatch(buildSummary(run, { diagnosis: { evidence: [{ stimulus: "^nothing", evidence: "x" }] } }), /\| Tool gap/);
    } finally {
        fs.rmSync(run, { recursive: true, force: true });
    }
});

test("failureCause skips passing trials and reports execution errors first", () => {
    assert.equal(failureCause({ passed: true, evidence: false }, []), undefined);
    assert.equal(failureCause({ passed: false, error: "timeout", evidence: true }, []), causes.error);
});

test("validateDiagnosis requires compilable evidence rules", () => {
    assert.ok(validateDiagnosis({ evidence: [{ stimulus: "(?i)healthy", evidence: "lastSyncResult", tools: "storagesync" }] }));
    assert.throws(() => validateDiagnosis({ evidence: [] }), /at least one rule/);
    assert.throws(() => validateDiagnosis({ evidence: [{ stimulus: ".", evidence: "(" }] }), /evidence\[\]\.evidence/);
    assert.throws(() => validateDiagnosis({ evidence: [{ evidence: "x" }] }), /evidence\[\]\.stimulus/);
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
