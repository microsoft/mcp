// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

import fs from "node:fs";
import path from "node:path";
import { createHash, randomUUID } from "node:crypto";
import { fileURLToPath } from "node:url";
import { parseArgs } from "node:util";
import { git, resolveArgumentPath, invocationDirectory, runProcess, RunInterruptedError } from "./process.mjs";
import { changeUsage, patchFiles, usageTable } from "./credit.mjs";
import { compilePattern, evaluate, inspectEvaluations, parseYaml } from "./vally.mjs";

const serverProject = path.join("servers", "Azure.Mcp.Server", "src", "Azure.Mcp.Server.csproj");

function assert(condition, message) {
    if (!condition) throw new Error(message);
}

function safeRelative(value) {
    return typeof value === "string" && value.length > 0 && !value.includes("\\") &&
        !path.posix.isAbsolute(value) && !value.split("/").some(part => part === ".." || part === ".") &&
        !/[:*?\0\r\n]/.test(value);
}

const uniqueStrings = value => Array.isArray(value) && value.length > 0 && new Set(value).size === value.length &&
    value.every(item => typeof item === "string" && item.trim());

// A minimum improvement of 0 accepts a candidate that ties the baseline, which turns the check into "no regression".
// Use it for held-out confirmation; on the development set without an objective, an unchanged candidate would pass.
function validateAcceptance(acceptance, name) {
    for (const key of ["minimumPassRateImprovementPoints", "maximumScenarioRegressionPoints", "maximumModelRegressionPoints"]) {
        const value = acceptance?.[key];
        assert(Number.isFinite(value) && value >= 0 && value <= 100, `${name}.${key} must be between 0 and 100.`);
    }
    const rate = acceptance.minimumMcpInvocationRate;
    assert(Number.isFinite(rate) && rate >= 0 && rate <= 1, `${name}.minimumMcpInvocationRate must be between 0 and 1.`);
    const incumbent = acceptance.maximumIncumbentRegressionPoints;
    assert(incumbent === undefined || (Number.isFinite(incumbent) && incumbent >= 0 && incumbent <= 100),
        `${name}.maximumIncumbentRegressionPoints must be between 0 and 100.`);
}

// How far below the incumbent an accepted candidate's pass rate may fall: the spec's setting, or one trial flip.
const incumbentTolerance = (spec, candidate) => spec.acceptance.maximumIncumbentRegressionPoints ?? 100 / candidate.count;

// A model's family is the first segment of its ID: "claude" for claude-sonnet-5, "gpt" for gpt-5.6-sol.
export const modelFamily = model => model.trim().toLowerCase().split(/[-_.\s]/)[0];

// An LLM judge tends to favor answers written by its own model family, so the judge must come from another family.
export function assertJudgeFamily(answers, judge) {
    const same = answers.filter(model => modelFamily(model) === modelFamily(judge));
    assert(!same.length, `The judge model ${judge} is from the same family as the answer model(s) ${same.join(", ")}. ` +
        "Use a judge from a different model family, for example a GPT judge for Claude answers.");
}

export function validateSpec(spec) {
    assert(/^[a-z0-9][a-z0-9-]*$/.test(spec?.name ?? ""), "A lowercase experiment name is required.");
    const editable = spec.target?.editablePaths;
    assert(Array.isArray(editable) && editable.length, "target.editablePaths cannot be empty.");
    assert(editable.every(value => safeRelative(value) &&
        /^(tools\/Azure\.Mcp\.Tools\.[^/]+\/|core\/[^/]+\/|servers\/Azure\.Mcp\.Server\/)/.test(value)),
    "Editable paths must explicitly identify MCP toolsets, core projects, or Azure server paths.");
    assert(spec.target.baselineRef === undefined || (typeof spec.target.baselineRef === "string" && spec.target.baselineRef.trim()),
        "target.baselineRef must be a Git ref.");
    const { root, development, heldOut = [], healthyControls, params = {} } = spec.evaluations ?? {};
    assert(safeRelative(root), "evaluations.root must be a repository-relative path.");
    assert(!editable.some(prefix => `${root}/`.startsWith(prefix)),
        "target.editablePaths must not contain evaluations.root.");
    assert(Array.isArray(development) && development.length, "evaluations.development cannot be empty.");
    const evaluations = [...development, ...heldOut];
    assert(Array.isArray(heldOut) && evaluations.every(safeRelative) && new Set(evaluations).size === evaluations.length,
        "Evaluation paths must be unique paths relative to evaluations.root.");
    assert(healthyControls === undefined || uniqueStrings(healthyControls),
        "evaluations.healthyControls must list unique, non-empty stimulus names.");
    assert(typeof params === "object" && !Array.isArray(params) &&
        Object.entries(params).every(([key, value]) => /^[A-Za-z_]\w*$/.test(key) && key !== "AGENT_ENVIRONMENT" && typeof value === "string"),
    "evaluations.params must map parameter names to strings and cannot set AGENT_ENVIRONMENT.");
    assert(uniqueStrings(spec.models?.answers), "models.answers must list unique answer models.");
    assert(uniqueStrings(spec.models?.judges) && spec.models.judges.length === 1, "models.judges must list exactly one judge model.");
    assertJudgeFamily(spec.models.answers, spec.models.judges[0]);
    const agent = spec.improvementAgent ?? {};
    assert(agent.enabled === undefined || typeof agent.enabled === "boolean", "improvementAgent.enabled must be a boolean.");
    assert(agent.enabled === false || (typeof agent.model === "string" && agent.model.trim()), "improvementAgent.model is required.");
    assert(spec.mcp?.serverName === undefined || /^[a-z][a-z0-9_]*$/.test(spec.mcp.serverName), "mcp.serverName must be lowercase.");
    for (const [name, value] of Object.entries({
        "experiment.repetitions": spec.experiment?.repetitions, "limits.maxIterations": spec.limits?.maxIterations,
        "limits.maxAnswerGenerations": spec.limits?.maxAnswerGenerations, "limits.maxJudgeCalls": spec.limits?.maxJudgeCalls,
        "limits.maxDurationMinutes": spec.limits?.maxDurationMinutes,
    })) assert(Number.isSafeInteger(value) && value > 0, `${name} must be a positive integer.`);
    const heldOutRepetitions = spec.experiment.heldOutRepetitions;
    assert(heldOutRepetitions === undefined || (Number.isSafeInteger(heldOutRepetitions) && heldOutRepetitions > 0),
        "experiment.heldOutRepetitions must be a positive integer.");
    assert(agent.maxTestRepairs === undefined || (Number.isSafeInteger(agent.maxTestRepairs) && agent.maxTestRepairs >= 0),
        "improvementAgent.maxTestRepairs must be a non-negative integer.");
    assert(agent.runner === undefined || Object.hasOwn(improvementRunners, agent.runner),
        `improvementAgent.runner must be one of: ${Object.keys(improvementRunners).join(", ")}.`);
    assert(spec.limits.maxAgentCreditsPerIteration === undefined,
        "limits.maxAgentCreditsPerIteration is no longer supported: agent credits and tokens are tracked in the report, not capped.");
    const toolFailures = spec.objective?.toolFailures;
    assert(spec.objective === undefined || (toolFailures && typeof toolFailures === "object"), "objective must define toolFailures.");
    if (toolFailures) {
        let compiles = typeof toolFailures.call === "string" && toolFailures.call.trim();
        try { if (compiles) compilePattern(toolFailures.call); } catch { compiles = false; }
        assert(compiles, "objective.toolFailures.call must be a regular expression.");
        for (const key of ["minimumReductionPercent", "maximumPassRateRegressionPoints", "maximumSuccessRateRegressionPoints"]) {
            const value = toolFailures[key];
            assert(Number.isFinite(value) && value >= 0 && value <= 100, `objective.toolFailures.${key} must be between 0 and 100.`);
        }
        assert(toolFailures.minimumReductionPercent > 0, "objective.toolFailures.minimumReductionPercent must require positive progress.");
    }
    validateAcceptance(spec.acceptance, "acceptance");
    if (spec.heldOutAcceptance !== undefined) validateAcceptance(spec.heldOutAcceptance, "heldOutAcceptance");
    for (const key of ["minimumScoreImprovementPoints", "maximumPassRateRegressionPoints"]) {
        const value = spec.refinement?.[key];
        assert(Number.isFinite(value) && value >= 0 && value <= 100, `refinement.${key} must be between 0 and 100.`);
    }
    assert(spec.refinement.minimumScoreImprovementPoints > 0, "refinement.minimumScoreImprovementPoints must require positive progress.");
    if (spec.diagnosis !== undefined) validateDiagnosis(spec.diagnosis);
    return spec;
}

// diagnosis.evidence lists, per prompt, the fact a correct diagnosis must read from Azure MCP output; summarize.mjs uses
// it to separate tool gaps from reasoning failures.
export function validateDiagnosis(diagnosis) {
    const rules = diagnosis?.evidence;
    assert(Array.isArray(rules) && rules.length, "diagnosis.evidence must list at least one rule.");
    for (const rule of rules) {
        for (const key of ["stimulus", "evidence", "tools"]) {
            const value = rule?.[key];
            if (key === "tools" && value === undefined) continue;
            let compiles = typeof value === "string" && value.trim();
            try { if (compiles) compilePattern(value); } catch { compiles = false; }
            assert(compiles, `diagnosis.evidence[].${key} must be a regular expression.`);
        }
    }
    return diagnosis;
}

export function loadSpec(file) {
    return parseYaml(fs.readFileSync(file, "utf8"));
}

// A bare name such as "kql-errors" means specs/kql-errors.yaml; anything else is a path.
export function resolveSpecPath(value) {
    if (!/[\\/]/.test(value) && !/\.ya?ml$/i.test(value)) {
        return fileURLToPath(new URL(`specs/${value}.yaml`, import.meta.url));
    }
    return resolveArgumentPath(value);
}

function summarizeToolFailures(trials) {
    const metrics = trials.map(trial => trial.toolFailures).filter(Boolean);
    if (metrics.length !== trials.length) return undefined;
    const sum = key => metrics.reduce((total, item) => total + item[key], 0);
    const succeeded = metrics.filter(item => item.succeeded);
    const mean = key => succeeded.length ? succeeded.reduce((total, item) => total + item[key], 0) / succeeded.length : null;
    const failures = sum("failures");
    return {
        failuresPerTrial: failures / metrics.length, callsPerTrial: sum("calls") / metrics.length,
        recoveryRate: failures ? sum("recovered") / failures : null,
        successRate: succeeded.length / metrics.length,
        meanTurnsToSuccess: mean("turnsToSuccess"), meanInputTokensToSuccess: mean("inputTokensToSuccess"),
    };
}

export function summarize(trials, healthyControls = []) {
    assert(trials.length > 0, "Cannot summarize empty trials.");
    const average = (items, property) => items.reduce((sum, item) => sum + Number(item[property]), 0) / items.length;
    const group = (key, rows = trials) => Object.fromEntries(Object.entries(Object.groupBy(rows, key)).map(([name, items]) => {
        const toolFailures = summarizeToolFailures(items);
        return [name, { count: items.length, passRate: average(items, "passed"), score: average(items, "score"), ...(toolFailures && { toolFailures }) }];
    }));
    const toolFailures = summarizeToolFailures(trials);
    return {
        count: trials.length, passRate: average(trials, "passed"), score: average(trials, "score"),
        mcpInvocationRate: average(trials, "mcpInvoked"),
        executionErrors: trials.filter(trial => trial.executionError).length,
        judgeErrors: trials.filter(trial => trial.judgeError).length,
        skillTrials: trials.filter(trial => trial.skills?.length).length,
        cliTrials: trials.filter(trial => trial.cliCalls).length,
        cliCalls: trials.reduce((total, trial) => total + (trial.cliCalls ?? 0), 0),
        ...(toolFailures && { toolFailures }),
        scenarios: group(trial => trial.scenario), models: group(trial => trial.model),
        healthyControls: group(trial => JSON.stringify([trial.scenario, trial.model, trial.stimulus]),
            trials.filter(trial => healthyControls.includes(trial.stimulus))),
    };
}

// With --skills none, results must come from the MCP server alone; vally already gives each trial an empty Copilot
// config home and loads only skills an evaluation lists, so this catches an evaluation or vally change that adds some.
export function assertNoSkillsLoaded(trials) {
    const offending = trials.filter(trial => trial.skills?.length);
    assert(!offending.length, `--skills none, but ${offending.length} trial(s) loaded or invoked skills: ` +
        offending.slice(0, 3).map(trial => `${trial.scenario}/${trial.stimulus} (${trial.skills.join(", ")})`).join("; "));
}

export function decide(baseline, incumbent, candidate, spec) {
    const reasons = [];
    assert(candidate.count === baseline.count, "Candidate trial count differs from baseline.");
    for (const [group, tolerance] of [
        ["scenarios", spec.acceptance.maximumScenarioRegressionPoints],
        ["models", spec.acceptance.maximumModelRegressionPoints],
        ["healthyControls", 0],
    ]) {
        assert(JSON.stringify(Object.keys(baseline[group]).sort()) === JSON.stringify(Object.keys(candidate[group]).sort()),
            `Candidate ${group} differ from baseline.`);
        for (const [name, before] of Object.entries(baseline[group])) {
            assert(candidate[group][name].count === before.count, `Candidate trial count differs for ${name}.`);
            if ((before.passRate - candidate[group][name].passRate) * 100 > tolerance + 1e-9) {
                reasons.push(`${group}/${name} exceeded its pass-rate regression limit.`);
            }
        }
    }
    if (candidate.executionErrors) {
        reasons.push(`Candidate has execution errors${candidate.judgeErrors ? ` (${candidate.judgeErrors} from the LLM judge after re-grading)` : ""}.`);
    }
    if (candidate.mcpInvocationRate < spec.acceptance.minimumMcpInvocationRate) reasons.push("MCP invocation rate is below its minimum.");
    // An accepted candidate replaces the incumbent, so it must not fall below an earlier candidate by more than noise.
    // Skipped when the incumbent is the baseline, which the baseline checks already cover.
    const incumbentDrop = incumbent === baseline ? 0 : (incumbent.passRate - candidate.passRate) * 100;
    const keepsIncumbent = incumbentDrop <= incumbentTolerance(spec, candidate) + 1e-9;
    const incumbentReason = `Pass rate is ${incumbentDrop.toFixed(1)} points below the incumbent's, more than the ${incumbentTolerance(spec, candidate).toFixed(1)} allowed.`;
    const objective = spec.objective?.toolFailures;
    if (objective) {
        const [before, current, after] = [baseline.toolFailures, incumbent.toolFailures, candidate.toolFailures];
        assert(before && current && after, "Tool-failure metrics are missing from the summaries.");
        // Guards stop a candidate from cutting failures by making the agent avoid the tool or the task.
        if ((before.successRate - after.successRate) * 100 > objective.maximumSuccessRateRegressionPoints + 1e-9) {
            reasons.push("Fewer trials reached a successful matching tool call.");
        }
        if ((baseline.passRate - candidate.passRate) * 100 > objective.maximumPassRateRegressionPoints + 1e-9) {
            reasons.push("Pass rate regressed beyond the objective's guard.");
        }
        const reduction = before.failuresPerTrial ? (before.failuresPerTrial - after.failuresPerTrial) / before.failuresPerTrial * 100 : 0;
        const qualifies = !reasons.length && reduction + 1e-9 >= objective.minimumReductionPercent &&
            (candidate.passRate - baseline.passRate) * 100 + 1e-9 >= spec.acceptance.minimumPassRateImprovementPoints;
        const accepted = qualifies && keepsIncumbent;
        const refined = !reasons.length && after.failuresPerTrial < current.failuresPerTrial - 1e-9 &&
            (incumbent.passRate - candidate.passRate) * 100 <= spec.refinement.maximumPassRateRegressionPoints + 1e-9;
        if (qualifies && !keepsIncumbent) reasons.push(incumbentReason);
        if (!accepted && !refined && !reasons.length) reasons.push("Candidate did not reduce matching tool failures enough.");
        return { accepted, retained: accepted || refined, reasons, failureReductionPercent: reduction };
    }
    const qualifies = !reasons.length && (candidate.passRate - baseline.passRate) * 100 + 1e-9 >= spec.acceptance.minimumPassRateImprovementPoints;
    const accepted = qualifies && keepsIncumbent;
    const refined = !reasons.length &&
        (candidate.score - incumbent.score) * 100 + 1e-9 >= spec.refinement.minimumScoreImprovementPoints &&
        (incumbent.passRate - candidate.passRate) * 100 <= spec.refinement.maximumPassRateRegressionPoints + 1e-9;
    if (qualifies && !keepsIncumbent) reasons.push(incumbentReason);
    if (!accepted && !refined && !reasons.length) reasons.push("Candidate did not make the required pass-rate or score progress.");
    return { accepted, retained: accepted || refined, reasons };
}

// Orders candidates best first: higher pass rate, then higher score. Ties keep their order.
export const compareCandidates = (a, b) => b.summary.passRate - a.summary.passRate || b.summary.score - a.summary.score;

// True when the incumbent still has something for the improvement agent to fix: a failed trial, a failed matching call,
// an execution error, or an MCP invocation rate below the minimum. Otherwise the loop stops, because another round
// would only spend credits.
export function hasActionableFailures(trials, spec) {
    return trials.some(trial => !trial.passed || trial.executionError || trial.toolFailures?.failures) ||
        summarize(trials).mcpInvocationRate < spec.acceptance.minimumMcpInvocationRate;
}

export function changedFiles(worktree) {
    const tracked = git(worktree, ["diff", "--name-only", "-z", "--no-renames", "HEAD"]);
    const untracked = git(worktree, ["ls-files", "--others", "--exclude-standard", "-z"]);
    return [...new Set(`${tracked}\0${untracked}`.split("\0").filter(Boolean))];
}

export function assertScope(files, spec) {
    const evaluationFiles = new Set([...spec.evaluations.development, ...(spec.evaluations.heldOut ?? [])]
        .map(relative => `${spec.evaluations.root}/${relative}`));
    const outside = files.filter(file => !spec.target.editablePaths.some(prefix =>
        prefix.endsWith("/") ? file.startsWith(prefix) : file === prefix) ||
        evaluationFiles.has(file) ||
        /(^|\/)(?:eval\.yaml|[^/]+\.eval\.yaml)$/.test(file));
    assert(!outside.length, `Changes outside editable paths: ${outside.join(", ")}`);
}

// A candidate must not delete or skip tests to pass; returns the reason a test file was weakened, if any.
export function testWeakening(before, after) {
    const occurrences = (text, pattern) => (text.match(pattern) ?? []).length;
    const tests = /\[\s*(?:Fact|Theory)\b/g, skips = /\bSkip\s*=/g;
    if (occurrences(after, tests) < occurrences(before, tests)) return "removed tests";
    if (occurrences(after, skips) > occurrences(before, skips)) return "skipped tests";
    return null;
}

// Compares each test file with its staged version (the baseline before the proposal, the candidate before a repair).
function assertTestsNotWeakened(source, files, stage) {
    const weakened = files.filter(file => /\/tests\/.+\.cs$/.test(file)).flatMap(file => {
        let before = "";
        try { before = git(source, ["show", `:${file}`]); } catch { /* not in the index yet */ }
        const absolute = path.join(source, file);
        const after = fs.existsSync(absolute) ? fs.readFileSync(absolute, "utf8") : "";
        const reason = testWeakening(before, after);
        return reason ? [`${file} (${reason})`] : [];
    });
    assert(!weakened.length, `${stage} weakened tests: ${weakened.join(", ")}`);
}

const repairableFailure = error => / exited \d+\. See /.test(error?.message ?? "");

// Pulls failing test names, their assertion messages, and compiler errors out of a dotnet build or test log, so the
// agent sees the failure itself rather than only a log path. Falls back to the log's tail.
export function failureExcerpt(log, maxLines = 80) {
    const lines = log.split(/\r?\n/);
    const picked = [];
    lines.forEach((line, index) => {
        if (/^\s*failed\s+\S/.test(line)) {
            picked.push(line.trim());
            for (const next of lines.slice(index + 1, index + 20)) {
                if (/^\S/.test(next) || /^\s+at\s/.test(next)) break;
                if (next.trim() && !/^\s+from\s.+\.dll\b/.test(next)) picked.push(next.trimEnd());
            }
        } else if (/:\s+error\s+[A-Z]+\d+:/.test(line)) {
            picked.push(line.trim());
        }
    });
    const unique = [...new Set(picked)];
    return (unique.length ? unique.slice(0, maxLines) : lines.filter(line => line.trim()).slice(-Math.min(40, maxLines))).join("\n");
}

function readFailureExcerpt(message) {
    const log = message.match(/ See (.+)$/)?.[1];
    return log && fs.existsSync(log) ? failureExcerpt(fs.readFileSync(log, "utf8")) : null;
}

const nanoAiuPerAiCredit = 1_000_000_000;
const tokenKinds = { input: "inputTokens", output: "outputTokens", cacheRead: "cacheReadTokens", cacheWrite: "cacheWriteTokens", reasoning: "reasoningTokens" };

// Adds token counts by kind, skipping sessions that did not report them; null when none did.
export function sumTokens(items) {
    const known = items.filter(Boolean);
    return known.length ? Object.fromEntries(Object.keys(tokenKinds).map(kind =>
        [kind, known.reduce((total, item) => total + (item[kind] ?? 0), 0)])) : null;
}

// Summarizes a Copilot CLI --usage-output-file export; credits and tokens are null when the CLI did not report them.
export function readAgentUsage(file) {
    let usage;
    try { usage = JSON.parse(fs.readFileSync(file, "utf8")); } catch { return { file, aiCredits: null, tokens: null, models: [], status: "missing" }; }
    const nano = usage?.totalNanoAiu;
    const metrics = Object.values(usage?.modelMetrics ?? {}).map(model => model?.usage).filter(Boolean);
    const tokens = sumTokens(metrics.map(item => Object.fromEntries(Object.entries(tokenKinds)
        .map(([kind, property]) => [kind, Number.isFinite(item[property]) ? item[property] : 0]))));
    return {
        file, aiCredits: Number.isFinite(nano) ? nano / nanoAiuPerAiCredit : null, tokens,
        models: Object.keys(usage?.modelMetrics ?? {}), status: usage?.aiCreditsStatus ?? "unknown",
    };
}

// Formats a token count compactly, for example 1.2M or 35k.
export function formatTokens(value) {
    if (!Number.isFinite(value)) return "-";
    return value >= 1e6 ? `${(value / 1e6).toFixed(1)}M` : value >= 1e3 ? `${Math.round(value / 1e3)}k` : String(value);
}

// Toolsets (tools/Azure.Mcp.Tools.X) and core packages (core/X) keep their unit tests in <root>/<name>/tests/<name>.Tests.
const unitTestProject = (name, root = "tools") => path.join(root, name, "tests", `${name}.Tests`, `${name}.Tests.csproj`);
const unitTestArguments = project => ["test", "--project", project, "--configuration", "Release", "--filter-not-trait", "TestType=Live"];

export async function build(source, directory, deadline) {
    fs.mkdirSync(directory);
    await runProcess("dotnet", ["build", serverProject, "--configuration", "Release", "--nologo"], {
        cwd: source, deadline, log: path.join(directory, "build.log"),
    });
    const binaryDirectory = path.join(directory, "server");
    await runProcess("dotnet", [
        "publish", serverProject, "--configuration", "Release", "--no-build",
        "--self-contained", "false", "--output", binaryDirectory,
        "-p:PublishAot=false", "-p:PublishTrimmed=false", "-p:UseAppHost=true",
    ], { cwd: source, deadline, log: path.join(directory, "publish.log") });
    const binary = path.join(binaryDirectory, process.platform === "win32" ? "azmcp.exe" : "azmcp");
    assert(fs.existsSync(binary), "Publish did not produce the MCP executable.");
    await runProcess(binary, ["--version"], { cwd: source, deadline, log: path.join(directory, "version.log") });
    return binary;
}

// The unit-test projects covering changed files under tools/ and core/; other editable paths (server docs, changelog) have none.
export function unitTestProjects(files) {
    const packages = files.map(file => file.match(/^(tools)\/(Azure\.Mcp\.Tools\.[^/]+)\//) ?? file.match(/^(core)\/([^/]+)\//)).filter(Boolean);
    return [...new Map(packages.map(([, root, name]) => [`${root}/${name}`, { name, project: unitTestProject(name, root) }])).values()];
}

export async function testChanges(source, files, directory, deadline) {
    for (const { name, project } of unitTestProjects(files)) {
        assert(fs.existsSync(path.join(source, project)), `Configure unit-test validation before changing ${name}: the conventional test project is missing.`);
        await runProcess("dotnet", unitTestArguments(project), {
            cwd: source, deadline, log: path.join(directory, `${name}.tests.log`),
        });
    }
}

function writeJson(file, value) {
    fs.writeFileSync(file, `${JSON.stringify(value, null, 2)}\n`);
}

export function saveReport(directory, report) {
    writeJson(path.join(directory, "report.json"), report);
    const percentage = value => `${(value * 100).toFixed(1)}%`;
    const failures = summary => summary?.toolFailures ? summary.toolFailures.failuresPerTrial.toFixed(2) : "-";
    const hasObjective = Boolean(report.baseline?.toolFailures);
    const cell = text => String(text ?? "").replace(/\r?\n/g, " ").replace(/\\/g, "\\\\").replace(/\|/g, "\\|");
    const notes = item => cell(item.error ?? item.decision?.reasons?.join("; "));
    const credits = item => item.agentCredits === undefined || item.agentCredits === null ? "-" : item.agentCredits.toFixed(2);
    const cli = summary => summary?.cliCalls === undefined ? "-" : `${summary.cliTrials} / ${summary.cliCalls}`;
    const tokens = item => item.agentTokens ? `${formatTokens(item.agentTokens.input)} / ${formatTokens(item.agentTokens.output)}` : "-";
    const rows = report.iterations.map(item => `| ${item.iteration} | ${item.summary ? percentage(item.summary.passRate) : "-"} | ${item.summary ? percentage(item.summary.score) : "-"} |${hasObjective ? ` ${failures(item.summary)} |` : ""} ${cli(item.summary)} | ${credits(item)} | ${tokens(item)} | ${item.decision?.accepted ? "Accepted" : item.decision?.retained ? "Refined" : "Rejected"} | ${notes(item)} |`);
    const heldOut = report.heldOut;
    const heldOutRow = (label, summary) => `| ${label} | ${percentage(summary.passRate)} | ${percentage(summary.score)} |${hasObjective ? ` ${failures(summary)} |` : ""}`;
    const heldOutScenarioRows = heldOut ? Object.keys(heldOut.baseline.scenarios ?? {}).map(name => {
        const before = heldOut.baseline.scenarios[name], after = heldOut.candidate.scenarios?.[name];
        return `| ${name} | ${percentage(before.passRate)} → ${after ? percentage(after.passRate) : "-"} |${hasObjective ? ` ${failures(before)} → ${failures(after)} |` : ""}`;
    }) : [];
    const decisionText = decision => `**${decision.accepted ? "Accepted" : "Rejected"}**${decision.failureReductionPercent === undefined ? "" : ` (failure reduction ${decision.failureReductionPercent.toFixed(1)}%)`}${decision.reasons?.length ? `. ${cell(decision.reasons.join("; "))}` : ""}`;
    // Older reports have one unlabeled held-out candidate.
    const finalists = heldOut?.candidates ?? (heldOut ? [{ iteration: heldOut.iteration, summary: heldOut.candidate, decision: heldOut.decision }] : []);
    const heldOutSection = heldOut ? [
        "## Held-out check", "",
        `| Server | Pass rate | Score |${hasObjective ? " Failures/trial |" : ""}`, `| --- | --- | --- |${hasObjective ? " --- |" : ""}`,
        heldOutRow("Baseline", heldOut.baseline),
        ...finalists.map(item => heldOutRow(item.iteration ? `Iteration ${item.iteration}` : "Accepted candidate", item.summary)), "",
        `Scenarios for ${heldOut.iteration ? `iteration ${heldOut.iteration}` : "the candidate"}:`, "",
        `| Scenario | Pass rate |${hasObjective ? " Failures/trial |" : ""}`, `| --- | --- |${hasObjective ? " --- |" : ""}`, ...heldOutScenarioRows, "",
        ...finalists.map(item => `${item.iteration ? `Iteration ${item.iteration}` : "Decision"}: ${decisionText(item.decision)}`), "",
    ] : [];
    fs.writeFileSync(path.join(directory, "report.md"), [
        `# ${report.name}`, "", `Status: **${report.status}**${report.acceptedIteration ? ` (iteration ${report.acceptedIteration})` : ""}`, "",
        ...(report.stopReason === "no-actionable-failures" ? [`Stopped early after ${report.iterations.length} iteration(s): the ${report.iterations.some(item => item.decision?.retained) ? "kept candidate" : "baseline"} had no failed trials, failed matching calls, or execution errors left to fix.`, ""] : []),
        `MCP baseline: \`${report.baselineCommit}\``, `Evaluations: \`${report.evaluationRoot}\` (sha256 \`${report.evaluationDigest}\`)`, "",
        `Skills: \`${report.skills ?? "all"}\`${report.skills === "none" ? " (no skills for the improvement agent; trials that load a skill fail the run)" : ""}`, "",
        ...(report.baseline ? [`Baseline pass rate: ${percentage(report.baseline.passRate)}; score: ${percentage(report.baseline.score)}.${report.baseline.skillTrials ? ` ${report.baseline.skillTrials} trial(s) loaded or invoked skills.` : ""}${report.baseline.cliCalls ? ` ${report.baseline.cliTrials} of ${report.baseline.count} trials also ran az/azd in a shell (${report.baseline.cliCalls} calls).` : ""}${report.baseline.judgeErrors ? ` ${report.baseline.judgeErrors} trial(s) still had LLM judge errors after re-grading and count as execution errors.` : ""}`, ""] : []),
        ...(hasObjective ? [`Baseline matching tool failures per trial: ${failures(report.baseline)}; recovery rate: ${report.baseline.toolFailures.recoveryRate === null ? "-" : percentage(report.baseline.toolFailures.recoveryRate)}.`, ""] : []),
        `| Iteration | Pass rate | Score |${hasObjective ? " Failures/trial |" : ""} az CLI trials / calls | Agent credits | Agent tokens (in / out) | Decision | Notes |`, `| --- | --- | --- |${hasObjective ? " --- |" : ""} --- | --- | --- | --- | --- |`, ...rows, "",
        ...heldOutSection,
        ...(report.acceptedPatch ? [`Accepted patch: \`${report.acceptedPatch}\``, ""] : []),
        ...(report.error ? [`Failure: ${report.error}`, ""] : []),
        "Full per-scenario/model metrics, decisions, and artifact paths are in report.json.", "",
    ].join("\n"));
}

function snapshotEvaluations(source, target) {
    const skipped = new Set(["bin", "obj", "node_modules"]);
    fs.cpSync(source, target, { recursive: true, filter: file => !skipped.has(path.basename(file)) });
    const hash = createHash("sha256");
    const visit = directory => {
        for (const entry of fs.readdirSync(directory, { withFileTypes: true }).sort((a, b) => a.name.localeCompare(b.name))) {
            const file = path.join(directory, entry.name);
            if (entry.isDirectory()) visit(file);
            else hash.update(path.relative(target, file).replaceAll("\\", "/")).update("\0").update(fs.readFileSync(file)).update("\0");
        }
    };
    visit(target);
    return hash.digest("hex");
}

export async function runHillclimb(options, dependencies = {}) {
    const spec = validateSpec(options.spec);
    const repo = path.resolve(options.repo);
    const baselineCommit = git(repo, ["rev-parse", "--verify", `${options.baseline ?? spec.target.baselineRef ?? "HEAD"}^{commit}`]);
    const models = options.models?.length ? options.models : spec.models.answers;
    const judgeModel = options.judgeModel ?? spec.models.judges[0];
    const improvementEnabled = !options.baselineOnly && spec.improvementAgent?.enabled !== false;
    const improvementModel = options.improvementModel ?? spec.improvementAgent?.model;
    const params = { ...spec.evaluations.params, ...options.params };
    const serverName = spec.mcp?.serverName ?? "azmcp";
    const skills = options.skills ?? "none";
    assert(["all", "none"].includes(skills), "--skills must be 'all' or 'none'.");
    assert(new Set(models).size === models.length && models.every(model => typeof model === "string" && model.trim()), "Specify unique answer models.");
    assert(judgeModel?.trim(), "Specify a judge model.");
    assertJudgeFamily(models, judgeModel);
    assert(!improvementEnabled || improvementModel?.trim(), "Specify an improvement model.");
    // Evaluations come from the working tree so they can be authored without committing; the run uses a snapshot.
    const evaluationSource = path.join(repo, spec.evaluations.root);
    assert(fs.existsSync(evaluationSource), `Evaluation root not found: ${spec.evaluations.root}`);
    const inspect = dependencies.inspect ?? inspectEvaluations;
    const evaluations = inspect(evaluationSource, spec, params);
    const { healthyControls = [] } = spec.evaluations;
    for (const name of healthyControls) {
        assert(evaluations.some(item => item.stimuli.includes(name)), `Unknown healthy control stimulus: ${name}`);
    }
    const development = evaluations.filter(item => !item.heldOut), heldOut = evaluations.filter(item => item.heldOut);
    const iterations = improvementEnabled ? spec.limits.maxIterations : 0;
    const heldOutRepetitions = spec.experiment.heldOutRepetitions ?? spec.experiment.repetitions;
    const count = (items, property, repetitions = spec.experiment.repetitions) =>
        items.reduce((total, item) => total + (property ? item[property] : item.stimuli.length), 0) * repetitions * models.length;
    // Held-out runs the baseline plus up to two finalists: the best and the last accepted candidates.
    const passes = property => count(development, property) * (1 + iterations) +
        (iterations ? count(heldOut, property, heldOutRepetitions) * (1 + Math.min(2, iterations)) : 0);
    const plannedGenerations = passes();
    const plannedJudgeCalls = passes("judgeCalls");
    assert(plannedGenerations <= spec.limits.maxAnswerGenerations,
        `Plan needs ${plannedGenerations} answer generations; limit is ${spec.limits.maxAnswerGenerations}.`);
    assert(plannedJudgeCalls <= spec.limits.maxJudgeCalls,
        `Plan needs up to ${plannedJudgeCalls} judge calls; limit is ${spec.limits.maxJudgeCalls}.`);
    const plan = {
        name: spec.name, baselineCommit, evaluationRoot: spec.evaluations.root, plannedGenerations, plannedJudgeCalls, iterations,
        repetitions: spec.experiment.repetitions, heldOutRepetitions,
        models, judgeModel, improvementModel: improvementEnabled ? improvementModel : null, serverName, skills,
        parameters: Object.keys(params), evaluations, editablePaths: spec.target.editablePaths,
    };
    if (options.dryRun) return plan;
    const directory = path.join(repo, ".work", "hillclimb", `${spec.name}-${Date.now()}-${randomUUID().slice(0, 8)}`);
    fs.mkdirSync(directory, { recursive: true });
    const evaluationRoot = path.join(directory, "evaluations");
    plan.evaluationDigest = snapshotEvaluations(evaluationSource, evaluationRoot);
    writeJson(path.join(directory, "plan.json"), { ...plan, spec });
    const report = { ...plan, directory, status: "running", iterations: [], acceptedPatch: null };
    const deadline = Date.now() + spec.limits.maxDurationMinutes * 60_000;
    const buildServer = dependencies.build ?? build;
    const validate = dependencies.test ?? testChanges;
    const evaluateServer = dependencies.evaluate ?? evaluate;
    const improve = dependencies.improve ?? improveCandidate;
    const repair = dependencies.repair ?? repairCandidate;
    const maxTestRepairs = spec.improvementAgent?.maxTestRepairs ?? 0;
    const worktrees = [];
    const createSource = (name, patch) => {
        const source = path.join(directory, name);
        git(repo, ["worktree", "add", "--detach", source, baselineCommit]);
        worktrees.push(source);
        if (patch) git(source, ["apply", "--binary", patch]);
        return source;
    };
    const summarizeTrials = trials => summarize(trials, healthyControls);
    const runEvaluation = async (binary, items, name, repetitions = spec.experiment.repetitions) => {
        const trials = await evaluateServer({
            evaluationRoot, binary, evaluations: items, models, judgeModel, params, serverName, objective: spec.objective,
            repetitions, directory: path.join(directory, name), deadline,
        });
        if (skills === "none") assertNoSkillsLoaded(trials);
        return trials;
    };
    saveReport(directory, report);
    console.log(`Run artifacts: ${directory}`);
    try {
        const source = createSource("baseline");
        const baselineBinary = await buildServer(source, path.join(directory, "baseline-build"), deadline);
        const baselineTrials = await runEvaluation(baselineBinary, development, "baseline-results");
        writeJson(path.join(directory, "baseline-trials.json"), baselineTrials);
        report.baseline = summarizeTrials(baselineTrials);
        let incumbent = report.baseline, incumbentPatch, incumbentTrials = baselineTrials, feedbackTrials = baselineTrials, feedbackPatch;
        let previous, outcome;
        const accepted = [];
        for (let iteration = 1; iteration <= iterations; iteration++) {
            if (!hasActionableFailures(incumbentTrials, spec)) {
                report.stopReason = "no-actionable-failures";
                console.log(`Stopping before iteration ${iteration}: the ${incumbentPatch ? "incumbent candidate" : "baseline"} has no failed trials, failed matching calls, or execution errors.`);
                break;
            }
            const candidate = createSource(`candidate-${iteration}`, incumbentPatch);
            const artifacts = path.join(directory, `iteration-${iteration}`);
            fs.mkdirSync(artifacts);
            const entry = { iteration, worktree: candidate };
            report.iterations.push(entry);
            const recordUsage = (stage, usage) => {
                if (!usage) return;
                (entry.agentUsage ??= []).push({ stage, ...usage });
                const known = entry.agentUsage.filter(item => item.aiCredits !== null);
                entry.agentCredits = known.length ? known.reduce((total, item) => total + item.aiCredits, 0) : null;
                entry.agentTokens = sumTokens(entry.agentUsage.map(item => item.tokens));
            };
            try {
                recordUsage("improve", await improve({
                    source: candidate, artifacts, spec, model: improvementModel, feedback: { trials: feedbackTrials, outcome, patch: feedbackPatch }, previous, skills, deadline,
                }));
                assert(git(candidate, ["rev-parse", "HEAD"]) === baselineCommit, "Improvement agent must not create commits.");
                let files = changedFiles(candidate);
                assertScope(files, spec);
                assert(files.length, "Improvement agent did not change any allowed files.");
                assertTestsNotWeakened(candidate, files, "Improvement agent");
                git(candidate, ["add", "--", ...files]);
                const patch = path.join(artifacts, "candidate.patch");
                const writePatch = () => fs.writeFileSync(patch, git(candidate, ["diff", "--cached", "--binary", baselineCommit], { trim: false }));
                writePatch();
                entry.patch = patch;
                let binary, stage = artifacts;
                for (let attempt = 1; ; attempt++) {
                    try {
                        binary = await buildServer(candidate, path.join(stage, "build"), deadline);
                        await validate(candidate, files, stage, deadline);
                        break;
                    } catch (error) {
                        if (attempt > maxTestRepairs || Date.now() >= deadline || !repairableFailure(error)) throw error;
                        // Each attempt gets its own directory because build and test logs are created exclusively.
                        stage = path.join(artifacts, `repair-${attempt}`);
                        fs.mkdirSync(stage);
                        const excerpt = readFailureExcerpt(error.message);
                        if (excerpt) fs.writeFileSync(path.join(stage, "failure-excerpt.txt"), `${excerpt}\n`);
                        (entry.repairs ??= []).push({ attempt, failure: error.message });
                        saveReport(directory, report);
                        recordUsage(`repair-${attempt}`, await repair({
                            source: candidate, artifacts, directory: stage, spec, model: improvementModel, failure: error.message, excerpt, skills, deadline,
                        }));
                        assert(git(candidate, ["rev-parse", "HEAD"]) === baselineCommit, "Repair agent must not create commits.");
                        const repaired = changedFiles(candidate);
                        assertScope(repaired, spec);
                        assert(repaired.length, "Repair agent removed every change.");
                        // The index holds the pre-repair candidate, so newly added test files that were deleted are caught too.
                        const touched = [...new Set([...files, ...repaired])];
                        assertTestsNotWeakened(candidate, touched, "Test repair");
                        git(candidate, ["add", "-A", "--", ...touched]);
                        files = repaired;
                        writePatch();
                    }
                }
                const trials = await runEvaluation(binary, development, `iteration-${iteration}-results`);
                writeJson(path.join(artifacts, "trials.json"), trials);
                entry.summary = summarizeTrials(trials);
                entry.decision = decide(report.baseline, incumbent, entry.summary, spec);
                feedbackTrials = trials;
                feedbackPatch = patch;
                outcome = entry.decision.accepted ? undefined : {
                    retained: entry.decision.retained,
                    reasons: entry.decision.reasons.length ? entry.decision.reasons : ["It improved on the incumbent, but not enough to be accepted."],
                };
                if (entry.decision.retained) {
                    incumbent = entry.summary;
                    incumbentPatch = patch;
                    incumbentTrials = trials;
                }
                if (entry.decision.accepted) accepted.push({ iteration, summary: entry.summary, patch, binary });
            } catch (error) {
                // Stopping the run (Ctrl+C) must not fall through to the next paid iteration.
                if (Date.now() >= deadline || error instanceof RunInterruptedError) throw error;
                entry.error = error.message;
                outcome = { reasons: [error.message], excerpt: readFailureExcerpt(error.message) ?? undefined };
            }
            // A rejected candidate may still hold useful pieces; the next agent gets its patch to reuse selectively.
            previous = entry.patch && !entry.decision?.retained
                ? { patch: entry.patch, reason: entry.error ?? entry.decision?.reasons?.join("; ") ?? "rejected" }
                : undefined;
            saveReport(directory, report);
        }
        // A later accepted candidate can score below an earlier one, so the finalists are the best by development pass rate
        // then score, and the last accepted; held-out results pick between them.
        const ranked = [...accepted].sort(compareCandidates);
        const finalists = [...new Set([ranked[0], accepted.at(-1)])].filter(Boolean);
        let chosen = finalists[0];
        if (chosen && heldOut.length) {
            const before = summarizeTrials(await runEvaluation(baselineBinary, heldOut, "held-out-baseline", heldOutRepetitions));
            const acceptance = { ...spec, acceptance: spec.heldOutAcceptance ?? spec.acceptance };
            const checked = [];
            for (const finalist of finalists) {
                const results = `held-out-iteration-${finalist.iteration}`;
                const after = summarizeTrials(await runEvaluation(finalist.binary, heldOut, results, heldOutRepetitions));
                checked.push({ finalist, iteration: finalist.iteration, results, summary: after, decision: decide(before, before, after, acceptance) });
            }
            const passing = checked.filter(item => item.decision.accepted).sort(compareCandidates);
            const shown = passing[0] ?? checked[0];
            chosen = passing[0]?.finalist;
            report.heldOut = {
                baseline: before, iteration: shown.iteration, candidate: shown.summary, decision: shown.decision,
                candidates: checked.map(({ iteration, results, summary, decision }) => ({ iteration, results, summary, decision })),
            };
        }
        report.acceptedIteration = chosen?.iteration ?? null;
        report.acceptedPatch = chosen?.patch ?? null;
        report.status = !iterations ? "baseline-completed" : report.acceptedPatch ? "accepted" : "rejected";
    } catch (error) {
        report.status = "failed";
        report.error = error.message;
    } finally {
        report.worktrees = worktrees;
        saveReport(directory, report);
    }
    return report;
}

// The improvement agent's input: why the previous candidate was not kept, which of its changes the trials called, every
// failed MCP call grouped by tool and cause, then the trials that need attention, worst first, with the MCP calls each
// made, grader evidence and the answer the model gave. Trials are numbered so the agent can cite them.
export function feedbackPacket(spec, trials, outcome, changedFiles) {
    const objectiveFailures = trial => trial.toolFailures?.failures ?? 0;
    const failedCalls = trial => (trial.toolCalls ?? []).filter(call => call.failed);
    const quote = text => text.split(/\r?\n/).map(line => `> ${line}`);
    const callName = call => [call.tool, call.command].filter(Boolean).join(" ");
    const lines = ["# Development evaluation feedback", ""];
    if (outcome) {
        lines.push(outcome.retained ? "## Previous candidate kept as a refinement, but not accepted" : "## Previous candidate rejected", "",
            ...outcome.reasons.map(reason => `- ${reason}`), "");
        if (outcome.excerpt) lines.push("Failing tests and errors:", "", "```text", outcome.excerpt, "```", "");
    }
    if (changedFiles?.length) {
        lines.push("## Which changed code these trials called", "",
            "These trials ran on the previous candidate. A change no trial called cannot have affected its score.", "",
            usageTable(changeUsage(changedFiles, trials)), "");
    }
    const attention = trials.filter(trial => !trial.passed || objectiveFailures(trial) || failedCalls(trial).length)
        .sort((a, b) => objectiveFailures(b) - objectiveFailures(a) || failedCalls(b).length - failedCalls(a).length || a.score - b.score);
    const number = new Map(attention.map((trial, index) => [trial, index + 1]));

    const groups = new Map();
    for (const trial of attention) {
        for (const call of failedCalls(trial)) {
            const key = [callName(call), call.failure.type, call.failure.detail ?? ""].join("\u0000");
            const group = groups.get(key) ?? { call, count: 0, trials: new Set() };
            group.count++;
            group.trials.add(number.get(trial));
            groups.set(key, group);
        }
    }
    const allCalls = trials.reduce((total, trial) => total + (trial.toolCalls?.length ?? 0), 0);
    const allFailed = trials.reduce((total, trial) => total + failedCalls(trial).length, 0);
    lines.push("## Failed MCP calls by tool and cause", "",
        `${allFailed} of ${allCalls} MCP calls failed across ${trials.length} trials. Most frequent first; trial numbers refer to the section below.`, "");
    const ranked = [...groups.values()].sort((a, b) => b.count - a.count || b.trials.size - a.trials.size);
    for (const { call, count, trials: seen } of ranked.slice(0, 20)) {
        lines.push(`### ${callName(call)}: ${call.failure.type}${call.failure.detail ? ` (${call.failure.detail})` : ""}`, "",
            `- ${count} failed call(s) in trial(s) ${[...seen].join(", ")}`,
            `- Argument names in one failed call: ${call.argumentNames.length ? call.argumentNames.map(name => `\`${name}\``).join(", ") : "none"}`, "",
            "```text", call.error.slice(0, 300), "```", "");
    }
    if (ranked.length > 20) lines.push(`${ranked.length - 20} rarer failure group(s) are listed only under their trials.`, "");
    if (!ranked.length) lines.push("No MCP call failed.", "");

    const objective = spec.objective?.toolFailures;
    const calls = trials.reduce((total, trial) => total + (trial.toolFailures?.calls ?? 0), 0);
    const failures = trials.reduce((total, trial) => total + objectiveFailures(trial), 0);
    lines.push("## Trials needing attention", "",
        `${attention.length} of ${trials.length} trials failed or had failed MCP calls${objective ? `; ${failures} of ${calls} calls matching the objective failed overall` : ""}. Worst first.`, "");
    for (const [index, trial] of attention.entries()) {
        const metrics = trial.toolFailures;
        lines.push(`### ${index + 1}. ${trial.scenario}: ${trial.stimulus}`, "",
            `- Model under test: \`${trial.model}\``,
            `- Result: ${trial.executionError ? "execution error" : trial.passed ? "passed" : "failed"}, score ${(trial.score * 100).toFixed(1)}%, MCP ${trial.mcpInvoked ? "used" : "not used"}`,
            ...(metrics?.calls ? [`- Matching calls: ${metrics.failures} of ${metrics.calls} failed, ${metrics.recovered} recovered on the next call`] : []), "");
        if (trial.toolCalls) {
            const shown = trial.toolCalls.slice(0, 40);
            lines.push(trial.toolCalls.length ? "MCP calls, in order (tool, command, argument names):" : "MCP calls: none.", "",
                ...shown.map((call, position) => `${position + 1}. ${callName(call)} (${call.argumentNames.join(", ")}): ${call.failed
                    ? `failed, ${call.failure.type}${call.failure.detail ? `: ${call.failure.detail}` : ""}` : "ok"}`),
                ...(trial.toolCalls.length > shown.length ? [`... and ${trial.toolCalls.length - shown.length} more`] : []), "");
        }
        for (const sample of metrics?.samples ?? []) {
            lines.push("Failed call arguments:", "", "```json", JSON.stringify(sample.arguments ?? {}, null, 2), "```", "",
                "Result:", "", "```text", sample.result, "```", "");
        }
        if (trial.evidence) lines.push("Grader evidence:", "", ...quote(trial.evidence), "");
        if (trial.answer) lines.push("Answer excerpt:", "", ...quote(trial.answer), "");
    }
    if (!attention.length) lines.push("No trial failed or had failed MCP calls.", "");
    return `${lines.join("\n")}\n`;
}

async function improveCandidate({ source, artifacts, spec, model, feedback, previous, skills, deadline }) {
    const packet = path.join(artifacts, "feedback.md");
    fs.writeFileSync(packet, feedbackPacket(spec, feedback.trials, feedback.outcome, feedback.patch && patchFiles(fs.readFileSync(feedback.patch, "utf8"))));
    const changes = path.join(artifacts, "changes.md");
    const objective = spec.objective?.toolFailures;
    const prompt = [
        "Improve the Azure MCP server's code using this development-evaluation feedback.",
        `Read ${packet} before making changes. It says why the previous candidate was not kept, if there was one, which`,
        "changed code the trials called, every failed MCP call grouped by tool and cause, and the development trials that",
        "need attention, worst first, with the MCP calls each made.",
        "Only edit these repository-relative files or directory prefixes:",
        ...spec.target.editablePaths,
        "Work from the evidence, not from guesses:",
        "- Every change must fix a failure shown in the feedback: a failed MCP call, or grader evidence that a tool returned",
        "  wrong, missing or misleading output. Find the cause in the code before changing it.",
        "- Do not change code for a failure you cannot tie to a specific call or tool output. If a trial failed only because",
        "  of the model's own reasoning, and every tool it called answered correctly, leave it.",
        "- A change to a command no trial called cannot improve the score. Don't make one unless the evidence shows the model",
        "  needed that command and could not find or use it.",
        "- Prefer one focused fix for the failure that affects the most trials over several smaller ones.",
        `- Before you finish, write ${changes}. For each change, list the files, the trial numbers and the failed call or`,
        "  grader evidence it addresses (quote the error or argument names), and the cause you found in the code.",
        "Fix each failure where it lies:",
        "- If our code mishandles a valid request, fix the code so the same request succeeds. Prefer this when it applies.",
        "- If the model under test did not choose or use the right tool, or misread what a tool needs (for example wrong",
        "  argument names), improve that tool's description or parameters.",
        "- If the caller's input is wrong and the code cannot know what was meant, make the error say what is wrong and how",
        "  to fix it.",
        "Never hide a failure, report a failed operation as successful, rename or split tools, or steer callers away from a tool.",
        "In the changelog entry, state the cause of each failure you fixed.",
        ...(objective ? [
            `Primary metric: failed MCP tool calls matching /${objective.call}/; the feedback includes sample arguments and results.`,
            "The runner accepts the change only if these failures drop and the judged pass rate does not regress.",
        ] : [
            "The runner accepts the change only if the judged pass rate improves without regressing any scenario or model.",
        ]),
        `Do not change evaluations under ${spec.evaluations.root}, graders, fixtures, Git configuration, commits, branches, or external repositories.`,
        "Do not use network tools, deploy Azure resources, push, or open a pull request.",
        "Address the general failure mechanism; do not special-case the evaluation prompts.",
        "Keep the change minimal and consistent with the surrounding code's structure and conventions; prefer one focused",
        "fix over layers of new guidance.",
        "Follow AGENTS.md. Add focused unit tests for changed behavior and update affected command documentation.",
        "Update existing unit tests whose expectations your change legitimately alters; do not delete or skip tests.",
        ...(previous ? [
            "The previous candidate was rejected; the feedback file says why.",
            `Its patch against the baseline commit is ${copyPrevious(previous.patch, artifacts)}; it may include changes already in`,
            "this worktree. Reuse only the parts the trials called and that reduced failures; do not reapply it wholesale.",
        ] : []),
        ...(feedback.patch && !previous ? [
            "This worktree already holds the previous candidate's changes. If the feedback shows no trial called some of that",
            "changed code, you may remove it, and must not build on it.",
        ] : []),
        ...commandGuidance,
        "The runner will build, run unit tests for the changed toolsets and core packages, and evaluate your changes after you finish.",
    ].join("\n");
    return runAgent({ source, prompt, model, spec, skills, addDirectory: artifacts, directory: artifacts, deadline });
}

function copyPrevious(patch, artifacts) {
    const copy = path.join(artifacts, "previous-candidate.patch");
    fs.copyFileSync(patch, copy);
    return copy;
}

async function repairCandidate({ source, artifacts, directory, spec, model, failure, excerpt, skills, deadline }) {
    const prompt = [
        "Your earlier change to this Azure MCP worktree failed the runner's build or unit tests:",
        failure,
        ...(excerpt ? ["Failing tests and errors from that log:", "```", excerpt, "```"] : []),
        "Find the root cause and fix it. Keep the intent of the change; fix the implementation, or update",
        "test expectations only where the new behavior is intended. Do not delete, skip, or weaken tests to make them pass.",
        "Only edit these repository-relative files or directory prefixes:",
        ...spec.target.editablePaths,
        `Do not change evaluations under ${spec.evaluations.root}, graders, fixtures, Git configuration, commits, branches, or external repositories.`,
        ...commandGuidance,
        "Rerun the failing tests until they pass before you finish; the runner will rebuild and rerun them afterward.",
    ].join("\n");
    return runAgent({ source, prompt, model, spec, skills, addDirectory: artifacts, directory, deadline });
}

const commandGuidance = [
    "You may run only `dotnet build`, `dotnet test`, `git status`, and `git diff`, from the worktree root, one command at a time (no `cd` or chaining).",
    "To check a toolset, build and run its unit tests, for example:",
    `dotnet ${unitTestArguments(unitTestProject("Azure.Mcp.Tools.<Toolset>")).join(" ")}`,
    "Other shell commands, Git commands that change history, Azure CLIs, and network tools are denied.",
];

// Write access, build and unit-test commands, and read-only git inspection; anything else that would need approval is
// denied in -p mode, and these explicit denials win over any allow rule.
export const allowedAgentTools = [
    "write", "shell(dotnet build:*)", "shell(dotnet test:*)", "shell(git status:*)", "shell(git diff:*)",
];
export const deniedAgentTools = [
    "web_fetch", "shell(az:*)", "shell(azd:*)",
    ...["commit", "push", "branch", "checkout", "switch", "reset", "rebase", "merge", "stash", "tag", "worktree", "remote", "config"]
        .map(command => `shell(git ${command})`),
];

// Each runner starts one headless agent session in `source` and returns its usage summary (or null).
const improvementRunners = { "copilot-cli": runCopilotCli };

function runAgent(options) {
    return improvementRunners[options.spec.improvementAgent?.runner ?? "copilot-cli"](options);
}

// With --skills none (the default), the improvement agent gets no skills for this run only, without changing settings:
// COPILOT_PLUGIN_DIR_ONLY stops installed plugins (and their skills and MCP servers) from loading, and excluding the
// skill tool keeps the model from loading built-in, personal or project skills.
export const agentEnvironment = skills => skills === "none" ? { COPILOT_PLUGIN_DIR_ONLY: "true" } : {};
export const agentSkillArguments = skills => skills === "none" ? ["--excluded-tools", "skill"] : [];

async function runCopilotCli({ source, prompt, model, spec, skills, addDirectory, directory, deadline }) {
    const usageFile = path.join(directory, "agent-usage.json");
    const env = agentEnvironment(skills);
    // Records the skills installed for this session; with --skills none the model still cannot load any of them.
    await runProcess("copilot", ["skill", "list", "--json"], {
        cwd: source, env, deadline, stdout: path.join(directory, "agent-skills.json"), log: path.join(directory, "agent-skills.log"),
    });
    // --disable-builtin-mcps leaves user, workspace and plugin servers (such as an Azure plugin) running, so disable each.
    const serversFile = path.join(directory, "mcp-servers.json");
    await runProcess("copilot", ["mcp", "list", "--json"], {
        cwd: source, env, deadline, stdout: serversFile, log: path.join(directory, "mcp-servers.log"),
    });
    const servers = Object.keys(JSON.parse(fs.readFileSync(serversFile, "utf8")).mcpServers ?? {});
    await runProcess("copilot", [
        "-p", prompt, "--model", model, "--mode", "autopilot",
        ...allowedAgentTools.flatMap(rule => ["--allow-tool", rule]),
        ...deniedAgentTools.flatMap(rule => ["--deny-tool", rule]),
        "--disable-builtin-mcps", ...servers.flatMap(name => ["--disable-mcp-server", name]), ...agentSkillArguments(skills),
        "--no-ask-user", "--no-auto-update", "--sync-session", "off", "--output-format", "json",
        "--usage-output-file", usageFile, "--add-dir", addDirectory,
    ], { cwd: source, env, deadline, log: path.join(directory, "agent.jsonl") });
    return readAgentUsage(usageFile);
}

async function main() {
    const { values } = parseArgs({
        options: {
            spec: { type: "string" },
            repo: { type: "string", default: git(invocationDirectory(), ["rev-parse", "--show-toplevel"]) },
            baseline: { type: "string" }, param: { type: "string", multiple: true },
            "answer-model": { type: "string", multiple: true }, "judge-model": { type: "string" },
            "improvement-model": { type: "string" }, skills: { type: "string" }, "dry-run": { type: "boolean" },
            "baseline-only": { type: "boolean" }, help: { type: "boolean" },
        },
    });
    if (values.help) {
        console.log([
            "Usage: npm run hillclimb -- --spec <name|yaml> [--param KEY=VALUE ...] [--dry-run | --baseline-only]",
            "       [--baseline <ref>] [--answer-model <id> ...] [--judge-model <id>] [--improvement-model <id>]",
            "       [--skills all|none]",
            "--spec takes a spec name from specs/ (for example kql-errors) or a path to a spec file.",
            "Model and baseline flags override the spec; --param overrides evaluations.params.",
            "--skills none (default) gives the improvement agent no skills and fails the run if a trial loads one; all allows them.",
        ].join("\n"));
        return;
    }
    assert(values.spec, "--spec is required, for example --spec appconfig-smoke.");
    const params = Object.fromEntries((values.param ?? []).map(entry => {
        const separator = entry.indexOf("=");
        assert(separator > 0, `--param must be KEY=VALUE: ${entry}`);
        return [entry.slice(0, separator), entry.slice(separator + 1)];
    }));
    assert(!("AGENT_ENVIRONMENT" in params), "AGENT_ENVIRONMENT is set by the runner.");
    const result = await runHillclimb({
        spec: loadSpec(resolveSpecPath(values.spec)), repo: values.repo, baseline: values.baseline, params,
        models: values["answer-model"], judgeModel: values["judge-model"], improvementModel: values["improvement-model"],
        skills: values.skills,
        dryRun: values["dry-run"], baselineOnly: values["baseline-only"],
    });
    if (values["dry-run"]) console.log(JSON.stringify(result, null, 2));
    else {
        console.log(`${result.status}: ${path.join(result.directory, "report.md")}`);
        if (result.status === "failed") process.exitCode = 1;
    }
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
    main().catch(error => { console.error(error.message); process.exitCode = 1; });
}
