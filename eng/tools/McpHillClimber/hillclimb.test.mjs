// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

import assert from "node:assert/strict";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { test } from "node:test";
import { fileURLToPath } from "node:url";
import { agentEnvironment, agentSkillArguments, assertNoSkillsLoaded, assertScope, decide, failureExcerpt, feedbackPacket, hasActionableFailures, loadSpec, readAgentUsage, resolveSpecPath, runHillclimb, saveReport, summarize, testWeakening, unitTestProjects, validateSpec } from "./hillclimb.mjs";
import { git, runProcess, RunInterruptedError } from "./process.mjs";
import { applyRegrades, compilePattern, inspectEvaluations, readTrials, toolCallMetrics, vallyConfig } from "./vally.mjs";

const specFile = name => new URL(`specs/${name}.yaml`, import.meta.url);
const spec = () => loadSpec(specFile("functions-vnet"));
const trial = (scenario, passed, model = "m") => ({ scenario, model, passed, score: Number(passed), mcpInvoked: true, executionError: false });

test("bundled specs are valid", () => {
    for (const file of fs.readdirSync(new URL("specs/", import.meta.url)).filter(name => name.endsWith(".yaml"))) {
        validateSpec(loadSpec(specFile(path.basename(file, ".yaml"))));
    }
});

test("Verify suspected Flex private storage regression (healthy control)", () => {
    const rule = spec().diagnosis.evidence
        .find(rule => compilePattern(rule.stimulus).test("Verify suspected Flex private storage regression (healthy control)"));
    const pattern = compilePattern(rule.evidence);
    const row = { outcome: "success", id: 1, event: "FlexVnetBlobRead" };
    const nested = JSON.stringify({ Message: JSON.stringify(row).replaceAll("\"", "\\u0022") });
    assert.match(JSON.stringify(row), pattern);
    assert.match(nested, pattern);
    assert.doesNotMatch(JSON.stringify({ outcome: "failure", id: 1, event: "FlexVnetBlobRead" }), pattern);
    assert.doesNotMatch(JSON.stringify([{ event: "FlexVnetBlobRead" }, { outcome: "success" }]), pattern);
});

test("Query Function App traces and exceptions (outbound lab)", () => {
    const rule = loadSpec(specFile("kql-errors")).diagnosis.evidence
        .find(rule => compilePattern(rule.stimulus).test("Query Function App traces and exceptions (outbound lab)"));
    const pattern = compilePattern(rule.evidence);
    const row = { Message: "PartnerApiConnectionWindow", TimeGenerated: "2026-12-27T05:00:00.000Z" };
    assert.match(JSON.stringify(row), pattern);
    assert.match(JSON.stringify({ Message: row.Message, TimeGenerated: "12/27/2026 05:00:00 +00:00" }), pattern);
    assert.doesNotMatch(JSON.stringify({ TimeGenerated: row.TimeGenerated }), pattern);
    assert.doesNotMatch(JSON.stringify({ Message: row.Message }), pattern);
});

test("resolveSpecPath maps bare names to specs/ and resolves paths from the npm invocation directory", () => {
    assert.equal(resolveSpecPath("kql-errors"), fileURLToPath(specFile("kql-errors")));
    const previous = process.env.INIT_CWD;
    const invokedFrom = fs.mkdtempSync(path.join(os.tmpdir(), "hillclimb-cwd-"));
    try {
        process.env.INIT_CWD = invokedFrom;
        assert.equal(resolveSpecPath("custom.yaml"), path.join(invokedFrom, "custom.yaml"));
        assert.equal(resolveSpecPath("eng/tools/McpHillClimber/specs/kql-errors.yaml"),
            path.join(invokedFrom, "eng", "tools", "McpHillClimber", "specs", "kql-errors.yaml"));
    } finally {
        if (previous === undefined) delete process.env.INIT_CWD;
        else process.env.INIT_CWD = previous;
        fs.rmSync(invokedFrom, { recursive: true, force: true });
    }
});

test("saveReport escapes backslashes and pipes in Markdown table cells", () => {
    const directory = fs.mkdtempSync(path.join(os.tmpdir(), "hillclimb-report-"));
    try {
        saveReport(directory, { name: "escape", status: "rejected", iterations: [{ iteration: 1, error: String.raw`C:\temp\a|b\|c` }] });
        const markdown = fs.readFileSync(path.join(directory, "report.md"), "utf8");
        assert.ok(markdown.includes(String.raw`| C:\\temp\\a\|b\\\|c |`), markdown);
    } finally {
        fs.rmSync(directory, { recursive: true, force: true });
    }
});

test("toolCallMetrics counts failed matching calls by status, skipping learn and other calls", () => {
    const call = (id, name, args) => ({ type: "tool_call", data: { toolCallId: id, toolName: name, arguments: args } });
    const result = (id, success, text) => ({ type: "tool_result", data: { toolCallId: id, success, result: text } });
    const query = { command: "monitor_resource_log_query", parameters: { query: "AppTraces" } };
    const events = [
        { type: "turn_start" }, { type: "token_usage", data: { inputTokens: 100 } },
        call("0", "azmcp-monitor", { learn: true, command: "monitor_resource_log_query" }), result("0", true, "{}"),
        call("1", "azmcp-monitor", query), result("1", false, "SEM0100"),
        call("2", "azmcp-monitor", query), result("2", true, '{"status": 400, "message": "AppTraces not found"}'),
        call("3", "azmcp-storage", { command: "storage_account_get" }), result("3", false, "x"),
        { type: "turn_start" }, { type: "token_usage", data: { inputTokens: 50 } },
        call("4", "azmcp-monitor", query), result("4", true, '{"status": 200, "results": []}'),
    ];
    const metrics = toolCallMetrics(events, "azmcp", "(?i)MONITOR_(resource|workspace)_log_query");
    assert.deepEqual([metrics.calls, metrics.failures, metrics.recovered, metrics.succeeded, metrics.turnsToSuccess, metrics.inputTokensToSuccess],
        [3, 2, 1, true, 2, 150]);
    assert.equal(metrics.samples.length, 2);
    assert.equal(toolCallMetrics(events.slice(0, 8), "azmcp", "monitor_resource_log_query").succeeded, false);
});

test("decide with a tool-failure objective rewards fewer failures but guards tool use and pass rate", () => {
    const objectiveSpec = loadSpec(specFile("kql-errors"));
    const failing = (failures, succeeded = true, passed = true) => ({
        ...trial("e", passed), toolFailures: { calls: failures + 1, failures, recovered: 0, succeeded, turnsToSuccess: 1, inputTokensToSuccess: 10 },
    });
    const six = (...items) => summarize([...items, ...Array(6 - items.length).fill(failing(0))]);
    const baseline = six(failing(3), failing(3), failing(2));
    assert.equal(baseline.toolFailures.failuresPerTrial, 8 / 6);
    assert.equal(decide(baseline, baseline, six(failing(1)), objectiveSpec).accepted, true);
    const avoided = decide(baseline, baseline, six(failing(0, false)), objectiveSpec);
    assert.equal(avoided.retained, false);
    assert.match(avoided.reasons.join(), /successful matching tool call/);
    assert.equal(decide(baseline, baseline, six(failing(0, true, false), failing(0, true, false)), objectiveSpec).retained, false);
    const small = decide(baseline, baseline, six(failing(3), failing(3), failing(1)), objectiveSpec);
    assert.deepEqual([small.accepted, small.retained], [false, true]);
});

test("validateSpec rejects editable paths outside MCP sources or containing evaluations", () => {
    assert.throws(() => validateSpec({ ...spec(), target: { editablePaths: ["eng/"] } }), /Editable paths/);
    const evaluations = { ...spec().evaluations, root: "tools/Azure.Mcp.Tools.Kusto/tests" };
    assert.throws(() => validateSpec({ ...spec(), evaluations }), /must not contain evaluations.root/);
    assert.throws(() => validateSpec({ ...spec(), models: { answers: ["a"], judges: ["j1", "j2"] } }), /exactly one judge/);
    assert.throws(() => validateSpec({ ...spec(), models: { answers: ["claude-sonnet-5", "gpt-5.6-sol"], judges: ["GPT-6-sol"] } }),
        /judge model GPT-6-sol is from the same family as the answer model\(s\) gpt-5\.6-sol\./);
    assert.throws(() => validateSpec({ ...spec(), improvementAgent: { ...spec().improvementAgent, runner: "other" } }), /runner must be one of: copilot-cli/);
});

test("failureExcerpt keeps failing tests with their messages and compiler errors, without stack frames", () => {
    const testLog = [
        "Running tests from C:\\w\\Tests.dll (net10.0|x64)",
        "failed Azure.Mcp.Tools.Monitor.Tests.Log.WorkspaceLogQueryCommandTests.ExecuteAsync_WithoutTable_Succeeds (30ms)",
        "  from C:\\w\\Tests.dll (net10.0|x64)",
        "  NSubstitute.Exceptions.AmbiguousArgumentsException : Cannot determine argument specifications to use.",
        "      QueryWorkspaceLogs(\"sub\", \"ws\", *<null>*)",
        "    at NSubstitute.Core.Arguments.ArgumentSpecificationsFactory.Create()",
        "    at WorkspaceLogQueryCommandTests.cs:264",
        "Test run summary: Failed!",
    ].join("\r\n");
    assert.equal(failureExcerpt(testLog), [
        "failed Azure.Mcp.Tools.Monitor.Tests.Log.WorkspaceLogQueryCommandTests.ExecuteAsync_WithoutTable_Succeeds (30ms)",
        "  NSubstitute.Exceptions.AmbiguousArgumentsException : Cannot determine argument specifications to use.",
        "      QueryWorkspaceLogs(\"sub\", \"ws\", *<null>*)",
    ].join("\n"));
    const error = "C:\\w\\Tool.cs(12,5): error CS1002: ; expected [C:\\w\\Tool.csproj]";
    assert.equal(failureExcerpt(`Restore complete\n${error}\n${error}\nBuild FAILED.`), error);
    assert.equal(failureExcerpt("a\n\nb\nc", 2), "b\nc");
});

test("readAgentUsage converts the CLI usage export to AI credits and tokens", () => {
    const directory = fs.mkdtempSync(path.join(os.tmpdir(), "hillclimb-usage-"));
    try {
        const file = path.join(directory, "usage.json");
        const usage = (inputTokens, outputTokens) => ({ usage: { inputTokens, outputTokens, cacheReadTokens: 10, cacheWriteTokens: 1, reasoningTokens: 2 } });
        fs.writeFileSync(file, JSON.stringify({ totalNanoAiu: 2_500_000_000, aiCreditsStatus: "complete", modelMetrics: { a: usage(100, 5), b: usage(50, 3) } }));
        assert.deepEqual(readAgentUsage(file), {
            file, aiCredits: 2.5, status: "complete", models: ["a", "b"],
            tokens: { input: 150, output: 8, cacheRead: 20, cacheWrite: 2, reasoning: 4 },
        });
        fs.writeFileSync(file, "{}");
        assert.deepEqual(readAgentUsage(file), { file, aiCredits: null, tokens: null, models: [], status: "unknown" });
        assert.equal(readAgentUsage(path.join(directory, "missing.json")).status, "missing");
    } finally {
        fs.rmSync(directory, { recursive: true, force: true });
    }
});

test("runProcess forwards each argument separately through the Windows copilot shim", { skip: process.platform !== "win32" }, async () => {
    const directory = fs.mkdtempSync(path.join(os.tmpdir(), "hillclimb-shim-"));
    try {
        fs.writeFileSync(path.join(directory, "echo.cjs"), "console.log(JSON.stringify(process.argv.slice(2)));");
        fs.writeFileSync(path.join(directory, "copilot.ps1"), `& "${process.execPath}" "${path.join(directory, "echo.cjs")}" $args`);
        const args = ["-p", 'a "quoted" prompt', "--allow-tool", "shell(dotnet test:*)", "--add-dir", path.join(directory, "a b")];
        const log = path.join(directory, "log.txt");
        await runProcess("copilot", args, {
            cwd: directory, log, deadline: Date.now() + 60_000,
            env: { PATH: `${directory}${path.delimiter}${process.env.PATH}` },
        });
        assert.deepEqual(JSON.parse(fs.readFileSync(log, "utf8")), args);
    } finally {
        fs.rmSync(directory, { recursive: true, force: true });
    }
});

test("runProcess reports Ctrl+C as an interruption, separately from the deadline", async () => {
    const directory = fs.mkdtempSync(path.join(os.tmpdir(), "hillclimb-stop-"));
    const wait = ["-e", "setTimeout(() => {}, 30000)"];
    try {
        const interrupted = runProcess(process.execPath, wait, { cwd: directory, log: path.join(directory, "a.log"), deadline: Date.now() + 60_000 });
        setTimeout(() => process.emit("SIGINT"), 500);
        await assert.rejects(interrupted, error => error instanceof RunInterruptedError && /Run interrupted/.test(error.message));
        await assert.rejects(runProcess(process.execPath, wait, { cwd: directory, log: path.join(directory, "b.log"), deadline: Date.now() + 500 }),
            error => !(error instanceof RunInterruptedError) && /deadline exceeded/.test(error.message));
    } finally {
        fs.rmSync(directory, { recursive: true, force: true });
    }
});

test("unitTestProjects covers changed toolsets and core packages", () => {
    const projects = unitTestProjects([
        "tools/Azure.Mcp.Tools.Kusto/src/A.cs", "tools/Azure.Mcp.Tools.Kusto/tests/B.cs",
        "core/Microsoft.Mcp.Core/src/Areas/Server/Commands/ToolLoading/X.cs",
        "servers/Azure.Mcp.Server/changelog-entries/1.yaml", "servers/Azure.Mcp.Server/docs/azmcp-commands.md",
    ]);
    assert.deepEqual(projects.map(item => item.project.split(path.sep).join("/")), [
        "tools/Azure.Mcp.Tools.Kusto/tests/Azure.Mcp.Tools.Kusto.Tests/Azure.Mcp.Tools.Kusto.Tests.csproj",
        "core/Microsoft.Mcp.Core/tests/Microsoft.Mcp.Core.Tests/Microsoft.Mcp.Core.Tests.csproj",
    ]);
});

test("assertScope rejects evaluation files even under editable prefixes", () => {
    assert.throws(() => assertScope(["tools/Azure.Mcp.Tools.Kusto/x.eval.yaml"], spec()), /outside editable/);
    assert.throws(() => assertScope(["eng/scripts/x.ps1"], spec()), /outside editable/);
    assertScope(["tools/Azure.Mcp.Tools.Kusto/src/A.cs"], spec());
});

test("inspectEvaluations requires parameter values and the hill-climb agent environment", () => {
    const root = fileURLToPath(new URL("evals/", import.meta.url));
    assert.throws(() => inspectEvaluations(root, spec(), {}), /ROUTING_RESOURCE_GROUP, SUBSCRIPTION/);
    const [routing, snat, heldOut] = inspectEvaluations(root, spec(),
        { ROUTING_RESOURCE_GROUP: "rg1", SNAT_RESOURCE_GROUP: "rg2", HEALTHY_RESOURCE_GROUP: "rg3", SUBSCRIPTION: "sub" });
    assert.deepEqual([routing.stimuli.length, routing.judgeCalls, snat.judgeCalls, routing.heldOut, heldOut.heldOut], [2, 2, 1, false, true]);
    const directory = fs.mkdtempSync(path.join(os.tmpdir(), "hillclimb-eval-"));
    fs.writeFileSync(path.join(directory, "e.eval.yaml"), "stimuli:\n  - name: s\n    prompt: p\n");
    const local = { ...spec(), evaluations: { root: "x", development: ["e.eval.yaml"] } };
    assert.throws(() => inspectEvaluations(directory, local, {}), /agent_environment/);
});

test("vallyConfig points the MCP server at the binary under test", () => {
    const server = vallyConfig("/tmp/azmcp", "azmcp").environments.mcp_hillclimb.mcpServers.azmcp;
    assert.deepEqual([server.command, server.args, server.env.AZURE_MCP_COLLECT_TELEMETRY], ["/tmp/azmcp", ["server", "start"], "false"]);
});

test("decide rejects per-scenario regressions despite overall gains", () => {
    const baseline = summarize([trial("a", true), trial("b", false), trial("b", false)]);
    const improved = summarize([trial("a", true), trial("b", true), trial("b", false)]);
    const regressed = summarize([trial("a", false), trial("b", true), trial("b", true)]);
    assert.equal(decide(baseline, baseline, improved, spec()).accepted, true);
    const decision = decide(baseline, baseline, regressed, spec());
    assert.equal(decision.retained, false);
    assert.match(decision.reasons[0], /scenarios\/a/);
});

test("feedbackPacket explains the previous rejection and lists only trials needing attention, worst first", () => {
    const failures = (failures, calls = 2) => ({ calls, failures, recovered: 0, samples: failures ? [{ arguments: { query: `q${failures}` }, result: "SEM0100" }] : [] });
    const wrongName = { tool: "functionapp", command: "get", argumentNames: ["app", "resource-group"], failed: true,
        failure: { type: "Arguments that don't exist", detail: "app" }, error: "Request rejected due to unknown arguments: app" };
    const trials = [
        { ...trial("clean", true), stimulus: "s", toolFailures: failures(0), toolCalls: [] },
        { ...trial("judged", false), stimulus: "s", evidence: "missed the root cause", answer: "It is DNS.", toolFailures: failures(0),
            toolCalls: [{ tool: "monitor", command: "activitylog_list", argumentNames: ["resource-group"], failed: false }] },
        { ...trial("one", true), stimulus: "s", toolFailures: failures(1) },
        { ...trial("two", false), stimulus: "s", toolFailures: failures(2) },
        { ...trial("recovered", true), stimulus: "s", toolFailures: failures(0),
            toolCalls: [wrongName, { ...wrongName, argumentNames: ["function-app"], failed: false, failure: undefined, error: undefined }] },
    ];
    const kql = loadSpec(specFile("kql-errors"));
    const packet = feedbackPacket(kql, trials, { reasons: ["Build failed. See build.log"], excerpt: "error CS1002" });
    assert.match(packet, /## Previous candidate rejected\n\n- Build failed\. See build\.log\n\nFailing tests and errors:\n\n```text\nerror CS1002\n```/);
    const order = [...packet.matchAll(/^### \d+\. (\w+):/gm)].map(match => match[1]);
    assert.deepEqual(order, ["two", "one", "recovered", "judged"]);
    assert.match(packet, /4 of 5 trials failed or had failed MCP calls; 3 of 10 calls matching the objective failed overall/);
    assert.match(packet, /"query": "q2"/);
    assert.match(packet, /Grader evidence:\n\n> missed the root cause\n\nAnswer excerpt:\n\n> It is DNS\./);
    // Failed calls are grouped by tool and cause with the trials they came from, even without an objective sample.
    assert.match(packet, /1 of 3 MCP calls failed across 5 trials/);
    assert.match(packet, /### functionapp get: Arguments that don't exist \(app\)\n\n- 1 failed call\(s\) in trial\(s\) 3\n- Argument names in one failed call: `app`, `resource-group`/);
    assert.match(packet, /1\. functionapp get \(app, resource-group\): failed, Arguments that don't exist: app\n2\. functionapp get \(function-app\): ok/);
    assert.match(feedbackPacket(kql, trials, { retained: true, reasons: ["r"] }), /## Previous candidate kept as a refinement/);
    const usage = feedbackPacket(kql, trials, undefined, [
        "tools/Azure.Mcp.Tools.FunctionApp/src/Commands/FunctionApp/FunctionAppGetCommand.cs",
        "tools/Azure.Mcp.Tools.AppService/src/Commands/Webapp/WebAppGetCommand.cs",
    ]);
    assert.match(usage, /\| FunctionApp FunctionAppGet \| 1 \| 1 of 5 \| 2 \| 1 \| 100\.0% \| 50\.0% \|/);
    assert.match(usage, /No trial called: `AppService WebAppGet`/);
});

test("readTrials scores errored trials as failures and detects MCP calls by server name", () => {
    const file = path.join(fs.mkdtempSync(path.join(os.tmpdir(), "hillclimb-")), "trials.jsonl");
    fs.writeFileSync(file, [
        { type: "run-start" },
        { type: "trial-result", stimulus: "s", status: "success", gradeResult: { passed: true, score: 0.8 },
            trajectory: { output: "final answer", metadata: { skillsLoaded: ["azure-diagnostics"] }, events: [
                { type: "tool_call", data: { toolName: "azmcp-appservice" } },
                { type: "token_usage", data: { model: "subagent-model" } },
                { type: "tool_call", data: { toolName: "skill", arguments: { skill: "azure-prepare" } } },
                { type: "tool_call", data: { toolName: "powershell", arguments: { command: "$rg='x'\naz monitor log-analytics query -w $w" } } },
                { type: "tool_call", data: { toolName: "powershell", arguments: { command: "Get-AzContext; echo lazy" } } },
                { type: "token_usage", data: { model: "m" } }] } },
        { type: "trial-result", stimulus: "s", status: "error", error: "timeout", gradeResult: null,
            trajectory: { events: [{ type: "tool_call", data: { toolName: "azure-appservice" } }] } },
        { type: "trial-result", stimulus: "s", status: "success", gradeResult: { passed: true, score: 1 },
            trajectory: { events: [{ type: "token_usage", data: { model: "fallback" } }] } },
    ].map(value => JSON.stringify(value)).join("\n"));
    const options = { scenario: "e", model: "m", stimuli: ["s"], repetitions: 3, serverName: "azmcp" };
    const [ok, failed, substituted] = readTrials(file, options);
    assert.deepEqual([ok.passed, ok.score, ok.mcpInvoked, ok.answer], [true, 0.8, true, "final answer"]);
    // Every MCP call is listed without its argument values, even though this spec has no tool-failure objective.
    assert.deepEqual(ok.toolCalls.map(call => [call.tool, call.argumentNames]), [["appservice", []]]);
    assert.equal(ok.toolFailures, undefined);
    assert.deepEqual([ok.skills, failed.skills], [["azure-diagnostics", "azure-prepare"], []]);
    assert.deepEqual([ok.cliCalls, failed.cliCalls], [1, 0]);
    assert.deepEqual([failed.passed, failed.score, failed.executionError, failed.mcpInvoked, failed.evidence], [false, 0, true, false, "timeout"]);
    assert.deepEqual([substituted.passed, substituted.executionError], [false, true]);
    assert.match(substituted.evidence, /ran on fallback/);
    assert.throws(() => readTrials(file, { ...options, repetitions: 4 }), /Incomplete/);
});

test("--skills none gives the agent no skills and rejects trials that used skills", async () => {
    assert.deepEqual([agentEnvironment("none"), agentEnvironment("all")], [{ COPILOT_PLUGIN_DIR_ONLY: "true" }, {}]);
    assert.deepEqual([agentSkillArguments("none"), agentSkillArguments("all")], [["--excluded-tools", "skill"], []]);
    assert.doesNotThrow(() => assertNoSkillsLoaded([{ ...trial("e", true), skills: [] }, trial("e", true)]));
    assert.throws(() => assertNoSkillsLoaded([{ ...trial("e", true), stimulus: "s", skills: ["azure-prepare"] }]),
        /1 trial\(s\) loaded or invoked skills: e\/s \(azure-prepare\)/);
    await assert.rejects(runHillclimb({ spec: spec(), repo: fileURLToPath(new URL("../../..", import.meta.url)), dryRun: true, skills: "some" },
        { inspect: () => [] }), /--skills must be 'all' or 'none'/);
});

test("runHillclimb keeps only in-scope improvements and saves the accepted patch", async () => {
    const repo = fs.mkdtempSync(path.join(os.tmpdir(), "hillclimb-repo-"));
    git(repo, ["init", "--quiet"]);
    fs.mkdirSync(path.join(repo, "tools", "Azure.Mcp.Tools.Kusto"), { recursive: true });
    fs.writeFileSync(path.join(repo, "tools", "Azure.Mcp.Tools.Kusto", "Tool.cs"), "old\n");
    fs.mkdirSync(path.join(repo, "evals"));
    fs.writeFileSync(path.join(repo, "evals", "e.eval.yaml"), "stimuli: []\n");
    fs.writeFileSync(path.join(repo, ".gitignore"), ".work/\n");
    git(repo, ["add", "."]);
    git(repo, ["-c", "user.name=t", "-c", "user.email=t@t", "commit", "--quiet", "-m", "init"]);
    const run = {
        ...spec(), evaluations: { root: "evals", development: ["e.eval.yaml"] },
        limits: { ...spec().limits, maxIterations: 2 },
    };
    let attempt = 0;
    try {
        const report = await runHillclimb({ spec: run, repo }, {
            inspect: () => [{ relative: "e.eval.yaml", stimuli: ["s"], judgeCalls: 1, heldOut: false }],
            build: async source => source,
            test: async () => {},
            improve: async ({ source }) => {
                attempt++;
                const file = attempt === 1 ? path.join(source, "eng", "x.ps1") : path.join(source, "tools", "Azure.Mcp.Tools.Kusto", "Tool.cs");
                fs.mkdirSync(path.dirname(file), { recursive: true });
                fs.writeFileSync(file, "new\n");
            },
            evaluate: async ({ binary }) => {
                const fixed = fs.readFileSync(path.join(binary, "tools", "Azure.Mcp.Tools.Kusto", "Tool.cs"), "utf8") === "new\n";
                return [trial("e.eval.yaml", fixed), trial("e.eval.yaml", fixed)];
            },
        });
        assert.equal(report.status, "accepted", report.error);
        assert.match(report.iterations[0].error, /outside editable paths/);
        assert.equal(report.iterations[1].decision.accepted, true);
        assert.match(fs.readFileSync(report.acceptedPatch, "utf8"), /\+new/);
        assert.ok(fs.existsSync(path.join(report.directory, "report.md")));
        assert.ok(fs.existsSync(path.join(report.directory, "evaluations", "e.eval.yaml")));
        assert.match(report.evaluationDigest, /^[0-9a-f]{64}$/);
    } finally {
        git(repo, ["worktree", "prune"]);
        fs.rmSync(repo, { recursive: true, force: true });
    }
});

test("testWeakening flags removed or skipped tests but allows changed expectations", () => {
    const before = "[Fact]\npublic void A() {}\n[Theory]\n[InlineData(1)]\npublic void B(int x) {}\n";
    assert.equal(testWeakening(before, before.replace("{}", "{ Assert.True(true); }")), null);
    assert.equal(testWeakening(before, `${before}[Fact]\npublic void C() {}\n`), null);
    assert.equal(testWeakening(before, "[Theory]\n[InlineData(1)]\npublic void B(int x) {}\n"), "removed tests");
    assert.equal(testWeakening(before, before.replace("[Fact]", "[Fact(Skip = \"flaky\")]")), "skipped tests");
    assert.equal(testWeakening(before, ""), "removed tests");
});

test("runHillclimb repairs failing unit tests, rejects weakened tests, and sizes held-out runs separately", async () => {
    const repo = fs.mkdtempSync(path.join(os.tmpdir(), "hillclimb-repo-"));
    git(repo, ["init", "--quiet"]);
    const tool = path.join("tools", "Azure.Mcp.Tools.Kusto");
    fs.mkdirSync(path.join(repo, tool, "tests"), { recursive: true });
    fs.writeFileSync(path.join(repo, tool, "Tool.cs"), "old\n");
    fs.writeFileSync(path.join(repo, tool, "tests", "ToolTests.cs"), "[Fact] A\n[Fact] B\n");
    fs.mkdirSync(path.join(repo, "evals"));
    fs.writeFileSync(path.join(repo, "evals", "e.eval.yaml"), "stimuli: []\n");
    fs.writeFileSync(path.join(repo, ".gitignore"), ".work/\n");
    git(repo, ["add", "."]);
    git(repo, ["-c", "user.name=t", "-c", "user.email=t@t", "commit", "--quiet", "-m", "init"]);
    const run = {
        ...spec(), evaluations: { root: "evals", development: ["e.eval.yaml"] },
        experiment: { repetitions: 1, heldOutRepetitions: 3 },
        improvementAgent: { ...spec().improvementAgent, maxTestRepairs: 1 },
        limits: { ...spec().limits, maxIterations: 2 },
    };
    const inspect = () => [
        { relative: "e.eval.yaml", stimuli: ["s"], judgeCalls: 1, heldOut: false },
        { relative: "h.eval.yaml", stimuli: ["s"], judgeCalls: 1, heldOut: true },
    ];
    const plan = await runHillclimb({ spec: run, repo, dryRun: true }, { inspect });
    // Development: 1 stimulus x 1 repetition x 3 passes; held-out: 1 stimulus x 3 repetitions x 3 servers (baseline and two finalists).
    assert.deepEqual([plan.plannedGenerations, plan.heldOutRepetitions], [3 + 9, 3]);
    const repetitions = [];
    let iteration = 0;
    const excerpts = [], previous = [];
    const log = path.join(repo, "tests.log");
    fs.writeFileSync(log, "failed ToolTests.B (1ms)\n  Expected new but was old\n    at ToolTests.cs:2\n");
    try {
        const report = await runHillclimb({ spec: { ...run, evaluations: { ...run.evaluations, heldOut: ["h.eval.yaml"] } }, repo }, {
            inspect,
            build: async source => source,
            test: async source => {
                if (!fs.readFileSync(path.join(source, tool, "tests", "ToolTests.cs"), "utf8").includes("fixed")) {
                    throw new Error(`dotnet exited 1. See ${log}`);
                }
            },
            improve: async ({ source, previous: rejected }) => {
                iteration++;
                previous.push(rejected);
                fs.writeFileSync(path.join(source, tool, "Tool.cs"), "new\n");
                return { aiCredits: 1.5, tokens: { input: 1_200_000, output: 35_000, cacheRead: 0, cacheWrite: 0, reasoning: 0 }, status: "complete" };
            },
            repair: async ({ source, excerpt }) => {
                excerpts.push(excerpt);
                // The first iteration deletes a failing test; the second fixes its expectation.
                const content = iteration === 1 ? "[Fact] A fixed\n" : "[Fact] A fixed\n[Fact] B\n";
                fs.writeFileSync(path.join(source, tool, "tests", "ToolTests.cs"), content);
                return { aiCredits: null, status: "missing" };
            },
            evaluate: async ({ binary, repetitions: count }) => {
                repetitions.push(count);
                const fixed = fs.readFileSync(path.join(binary, tool, "Tool.cs"), "utf8") === "new\n";
                return [trial("e.eval.yaml", fixed)];
            },
        });
        assert.equal(report.status, "accepted", report.error);
        assert.match(report.iterations[0].error, /weakened tests: .*ToolTests\.cs \(removed tests\)/);
        assert.equal(report.iterations[1].repairs.length, 1);
        assert.equal(report.iterations[1].decision.accepted, true);
        assert.deepEqual(excerpts, Array(2).fill("failed ToolTests.B (1ms)\n  Expected new but was old"));
        // The rejected first candidate is offered to the second iteration with its rejection reason.
        assert.equal(previous[0], undefined);
        assert.equal(previous[1].patch, report.iterations[0].patch);
        assert.match(previous[1].reason, /weakened tests/);
        assert.deepEqual(report.iterations[1].agentUsage.map(item => [item.stage, item.aiCredits]), [["improve", 1.5], ["repair-1", null]]);
        assert.equal(report.iterations[1].agentCredits, 1.5);
        assert.equal(report.iterations[1].agentTokens.input, 1_200_000);
        assert.match(fs.readFileSync(path.join(report.directory, "report.md"), "utf8"), /\| 2 \| 100\.0% \| 100\.0% \| 0 \/ 0 \| 1\.50 \| 1\.2M \/ 35k \| Accepted \|/);
        assert.match(fs.readFileSync(report.acceptedPatch, "utf8"), /\+\[Fact\] A fixed/);
        assert.deepEqual(repetitions, [1, 1, 3, 3]);
    } finally {
        git(repo, ["worktree", "prune"]);
        fs.rmSync(repo, { recursive: true, force: true });
    }
});

test("runHillclimb reapplies patches ending in a blank line, rejects proposals that weaken tests, and stops on Ctrl+C", async () => {
    const repo = fs.mkdtempSync(path.join(os.tmpdir(), "hillclimb-repo-"));
    git(repo, ["init", "--quiet"]);
    const tool = path.join("tools", "Azure.Mcp.Tools.Kusto");
    fs.mkdirSync(path.join(repo, tool, "tests"), { recursive: true });
    // The patch's last hunk line is the blank-line context " ", which trimming would drop.
    fs.writeFileSync(path.join(repo, tool, "Tool.cs"), "old\n\n");
    fs.writeFileSync(path.join(repo, tool, "tests", "ToolTests.cs"), "[Fact] A\n");
    fs.mkdirSync(path.join(repo, "evals"));
    fs.writeFileSync(path.join(repo, "evals", "e.eval.yaml"), "stimuli: []\n");
    fs.writeFileSync(path.join(repo, ".gitignore"), ".work/\n");
    git(repo, ["add", "."]);
    git(repo, ["-c", "user.name=t", "-c", "user.email=t@t", "commit", "--quiet", "-m", "init"]);
    const run = {
        ...spec(), evaluations: { root: "evals", development: ["e.eval.yaml"] },
        limits: { ...spec().limits, maxIterations: 4 },
    };
    let iteration = 0;
    try {
        const report = await runHillclimb({ spec: run, repo }, {
            inspect: () => [{ relative: "e.eval.yaml", stimuli: ["s"], judgeCalls: 1, heldOut: false }],
            build: async source => source,
            test: async () => {},
            improve: async ({ source }) => {
                iteration++;
                if (iteration === 1) fs.writeFileSync(path.join(source, tool, "Tool.cs"), "new\n\n");
                if (iteration === 2) fs.writeFileSync(path.join(source, tool, "tests", "ToolTests.cs"), "");
                if (iteration === 3) throw new RunInterruptedError("Run interrupted. See agent.log");
            },
            evaluate: async ({ binary }) => {
                const fixed = fs.readFileSync(path.join(binary, tool, "Tool.cs"), "utf8").startsWith("new");
                return [trial("e.eval.yaml", fixed), trial("e.eval.yaml", false)];
            },
        });
        assert.equal(report.iterations[0].decision.accepted, true);
        assert.match(fs.readFileSync(report.iterations[0].patch, "utf8"), /\n \n$/);
        // Iteration 2 starts from the accepted patch, so it only gets this far if the patch applies.
        assert.match(report.iterations[1].error, /Improvement agent weakened tests: .*ToolTests\.cs \(removed tests\)/);
        assert.deepEqual([report.status, report.error, report.iterations.length, iteration], ["failed", "Run interrupted. See agent.log", 3, 3]);
    } finally {
        git(repo, ["worktree", "prune"]);
        fs.rmSync(repo, { recursive: true, force: true });
    }
});

test("acceptance allows a zero minimum so held-out checks can require only no regression", () => {
    const zero = { ...spec().acceptance, minimumPassRateImprovementPoints: 0 };
    assert.doesNotThrow(() => validateSpec({ ...spec(), acceptance: zero, heldOutAcceptance: zero }));
    assert.throws(() => validateSpec({ ...spec(), heldOutAcceptance: { ...zero, minimumPassRateImprovementPoints: -1 } }), /between 0 and 100/);
    const baseline = summarize([trial("h", true), trial("h", false)]);
    const heldOut = { ...spec(), acceptance: spec().heldOutAcceptance };
    assert.equal(decide(baseline, baseline, baseline, heldOut).accepted, true);
    assert.equal(decide(baseline, baseline, summarize([trial("h", false), trial("h", false)]), heldOut).accepted, false);
});

test("hasActionableFailures needs a failed trial, failed matching call, execution error, or low MCP use", () => {
    const run = spec();
    assert.equal(hasActionableFailures([trial("e", true), trial("e", true)], run), false);
    assert.equal(hasActionableFailures([trial("e", true), trial("e", false)], run), true);
    assert.equal(hasActionableFailures([{ ...trial("e", true), toolFailures: { failures: 1 } }], run), true);
    assert.equal(hasActionableFailures([{ ...trial("e", true), executionError: true }], run), true);
    assert.equal(hasActionableFailures([{ ...trial("e", true), mcpInvoked: false }], run), true);
});

test("runHillclimb stops once the incumbent has no actionable failures", async () => {
    const repo = fs.mkdtempSync(path.join(os.tmpdir(), "hillclimb-repo-"));
    git(repo, ["init", "--quiet"]);
    const tool = path.join("tools", "Azure.Mcp.Tools.Kusto");
    fs.mkdirSync(path.join(repo, tool), { recursive: true });
    fs.writeFileSync(path.join(repo, tool, "Tool.cs"), "old\n");
    fs.mkdirSync(path.join(repo, "evals"));
    fs.writeFileSync(path.join(repo, "evals", "e.eval.yaml"), "stimuli: []\n");
    fs.writeFileSync(path.join(repo, ".gitignore"), ".work/\n");
    git(repo, ["add", "."]);
    git(repo, ["-c", "user.name=t", "-c", "user.email=t@t", "commit", "--quiet", "-m", "init"]);
    const run = { ...spec(), evaluations: { root: "evals", development: ["e.eval.yaml"] }, limits: { ...spec().limits, maxIterations: 3 } };
    const inspect = () => [{ relative: "e.eval.yaml", stimuli: ["s"], judgeCalls: 1, heldOut: false }];
    const fixed = binary => fs.readFileSync(path.join(binary, tool, "Tool.cs"), "utf8") === "new\n";
    try {
        let improvements = 0;
        const report = await runHillclimb({ spec: run, repo }, {
            inspect, build: async source => source, test: async () => {},
            improve: async ({ source }) => { improvements++; fs.writeFileSync(path.join(source, tool, "Tool.cs"), "new\n"); },
            evaluate: async ({ binary }) => [trial("e.eval.yaml", fixed(binary)), trial("e.eval.yaml", fixed(binary))],
        });
        assert.deepEqual([report.status, report.stopReason, report.iterations.length, improvements], ["accepted", "no-actionable-failures", 1, 1]);
        assert.match(fs.readFileSync(path.join(report.directory, "report.md"), "utf8"), /Stopped early after 1 iteration\(s\): the kept candidate/);
        const saturated = await runHillclimb({ spec: run, repo }, {
            inspect, build: async source => source, test: async () => {},
            improve: async () => assert.fail("The improver must not run for a saturated baseline."),
            evaluate: async () => [trial("e.eval.yaml", true), trial("e.eval.yaml", true)],
        });
        assert.deepEqual([saturated.status, saturated.stopReason, saturated.iterations.length], ["rejected", "no-actionable-failures", 0]);
    } finally {
        git(repo, ["worktree", "prune"]);
        fs.rmSync(repo, { recursive: true, force: true });
    }
});

test("decide accepts a candidate only within one trial flip of the incumbent unless the spec sets a limit", () => {
    const passing = count => summarize(Array.from({ length: 4 }, (_, index) => trial("a", index < count)));
    const [baseline, incumbent] = [passing(0), passing(3)];
    assert.equal(decide(baseline, incumbent, passing(2), spec()).accepted, true);
    const dropped = decide(baseline, incumbent, passing(1), spec());
    assert.equal(dropped.accepted, false);
    assert.match(dropped.reasons[0], /50\.0 points below the incumbent's, more than the 25\.0 allowed/);
    const strict = { ...spec(), acceptance: { ...spec().acceptance, maximumIncumbentRegressionPoints: 0 } };
    assert.equal(decide(baseline, incumbent, passing(2), strict).accepted, false);
    assert.equal(decide(baseline, baseline, passing(2), strict).accepted, true);
    assert.throws(() => validateSpec({ ...strict, acceptance: { ...strict.acceptance, maximumIncumbentRegressionPoints: 101 } }), /between 0 and 100/);
});

test("runHillclimb sends the best and last accepted candidates to held-out and keeps the better one", async () => {
    const repo = fs.mkdtempSync(path.join(os.tmpdir(), "hillclimb-repo-"));
    git(repo, ["init", "--quiet"]);
    const tool = path.join("tools", "Azure.Mcp.Tools.Kusto");
    fs.mkdirSync(path.join(repo, tool), { recursive: true });
    fs.writeFileSync(path.join(repo, tool, "Tool.cs"), "v0\n");
    fs.mkdirSync(path.join(repo, "evals"));
    fs.writeFileSync(path.join(repo, "evals", "e.eval.yaml"), "stimuli: []\n");
    fs.writeFileSync(path.join(repo, ".gitignore"), ".work/\n");
    git(repo, ["add", "."]);
    git(repo, ["-c", "user.name=t", "-c", "user.email=t@t", "commit", "--quiet", "-m", "init"]);
    const run = {
        ...spec(), evaluations: { root: "evals", development: ["e.eval.yaml"], heldOut: ["h.eval.yaml"] },
        limits: { ...spec().limits, maxIterations: 2 },
    };
    const inspect = () => [
        { relative: "e.eval.yaml", stimuli: ["s"], judgeCalls: 1, heldOut: false },
        { relative: "h.eval.yaml", stimuli: ["s"], judgeCalls: 1, heldOut: true },
    ];
    // Iteration 1 is best on the development set; iteration 2 is one trial lower there but better on held-out.
    const passes = { development: { v0: 0, v1: 3, v2: 2 }, heldOut: { v0: 2, v1: 1, v2: 3 } };
    let version = 0;
    try {
        const report = await runHillclimb({ spec: run, repo }, {
            inspect, build: async source => source, test: async () => {},
            improve: async ({ source }) => { fs.writeFileSync(path.join(source, tool, "Tool.cs"), `v${++version}\n`); },
            evaluate: async ({ binary, evaluations }) => {
                const current = fs.readFileSync(path.join(binary, tool, "Tool.cs"), "utf8").trim();
                const set = evaluations[0].heldOut ? "heldOut" : "development";
                return Array.from({ length: 4 }, (_, index) => trial(evaluations[0].relative, index < passes[set][current]));
            },
        });
        assert.equal(report.status, "accepted", report.error);
        assert.deepEqual(report.iterations.map(item => item.decision.accepted), [true, true]);
        assert.deepEqual(report.heldOut.candidates.map(item => [item.iteration, item.results, item.decision.accepted]),
            [[1, "held-out-iteration-1", false], [2, "held-out-iteration-2", true]]);
        assert.deepEqual([report.acceptedIteration, report.heldOut.iteration, report.acceptedPatch], [2, 2, report.iterations[1].patch]);
        assert.match(fs.readFileSync(path.join(report.directory, "report.md"), "utf8"), /Status: \*\*accepted\*\* \(iteration 2\)[\s\S]*\| Iteration 1 \| 25\.0% [\s\S]*Iteration 2: \*\*Accepted\*\*/);
    } finally {
        git(repo, ["worktree", "prune"]);
        fs.rmSync(repo, { recursive: true, force: true });
    }
});

test("judge errors are re-graded, and ones that persist count as execution errors", () => {
    const judgeTimeout = { passed: false, score: 0.75, status: "error", details: [
        { name: "prompt", kind: "llm", status: "error", passed: false, evidence: "LLM judge failed: Timeout after 120000ms waiting for session.idle" }] };
    const record = (name, gradeResult) => ({ type: "trial-result", stimulus: name, status: "success", gradeResult,
        trajectory: { stimulus: { name }, events: [{ type: "tool_call", data: { toolName: "azmcp-monitor" } }] } });
    const records = [record("a", judgeTimeout), record("b", { passed: true, score: 1 }), record("c", judgeTimeout)];
    const graded = { passed: true, score: 0.9 };
    assert.equal(applyRegrades(records, [0, 2], [
        { status: "success", trajectory: { stimulus: { name: "a" } }, gradeResult: graded },
        { status: "success", trajectory: { stimulus: { name: "c" } }, gradeResult: judgeTimeout },
    ]), 1);
    assert.deepEqual([records[0].gradeResult, records[0].regradeAttempts, records[2].regradeAttempts], [graded, 1, 1]);
    assert.equal(applyRegrades(records, [2], []), 0);
    const file = path.join(fs.mkdtempSync(path.join(os.tmpdir(), "hillclimb-")), "trials.jsonl");
    fs.writeFileSync(file, records.map(value => JSON.stringify(value)).join("\n"));
    const [regraded, clean, failed] = readTrials(file, { scenario: "e", model: "m", stimuli: ["a", "b", "c"], repetitions: 1, serverName: "azmcp" });
    assert.deepEqual([regraded.passed, regraded.score, clean.executionError], [true, 0.9, false]);
    assert.deepEqual([failed.passed, failed.score, failed.executionError, failed.judgeError], [false, 0, true, true]);
    assert.match(failed.evidence, /LLM judge error after 1 re-grade\(s\):.*prompt: LLM judge failed: Timeout/);
    const summary = summarize([regraded, clean, failed].map(item => ({ ...item, scenario: "e" })));
    assert.equal(summary.judgeErrors, 1);
    assert.match(decide(summary, summary, summary, spec()).reasons.join(), /1 from the LLM judge after re-grading/);
});
