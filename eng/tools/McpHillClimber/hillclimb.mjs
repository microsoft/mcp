// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

import fs from "node:fs";
import path from "node:path";
import { createHash, randomUUID } from "node:crypto";
import { fileURLToPath } from "node:url";
import { parseArgs } from "node:util";
import { git, runProcess } from "./process.mjs";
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

function validateAcceptance(acceptance, name, hasObjective) {
    for (const key of ["minimumPassRateImprovementPoints", "maximumScenarioRegressionPoints", "maximumModelRegressionPoints"]) {
        const value = acceptance?.[key];
        assert(Number.isFinite(value) && value >= 0 && value <= 100, `${name}.${key} must be between 0 and 100.`);
    }
    // With a tool-failure objective, progress comes from fewer failures, so the pass rate only needs to hold.
    assert(hasObjective || acceptance.minimumPassRateImprovementPoints > 0, `${name}.minimumPassRateImprovementPoints must require positive progress.`);
    const rate = acceptance.minimumMcpInvocationRate;
    assert(Number.isFinite(rate) && rate >= 0 && rate <= 1, `${name}.minimumMcpInvocationRate must be between 0 and 1.`);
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
    const { root, development, heldOut = [], params = {} } = spec.evaluations ?? {};
    assert(safeRelative(root), "evaluations.root must be a repository-relative path.");
    assert(!editable.some(prefix => `${root}/`.startsWith(prefix)),
        "target.editablePaths must not contain evaluations.root.");
    assert(Array.isArray(development) && development.length, "evaluations.development cannot be empty.");
    const evaluations = [...development, ...heldOut];
    assert(Array.isArray(heldOut) && evaluations.every(safeRelative) && new Set(evaluations).size === evaluations.length,
        "Evaluation paths must be unique paths relative to evaluations.root.");
    assert(typeof params === "object" && !Array.isArray(params) &&
        Object.entries(params).every(([key, value]) => /^[A-Za-z_]\w*$/.test(key) && key !== "AGENT_ENVIRONMENT" && typeof value === "string"),
    "evaluations.params must map parameter names to strings and cannot set AGENT_ENVIRONMENT.");
    assert(uniqueStrings(spec.models?.answers), "models.answers must list unique answer models.");
    assert(uniqueStrings(spec.models?.judges) && spec.models.judges.length === 1, "models.judges must list exactly one judge model.");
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
    assert(Number.isFinite(spec.limits.maxAgentCreditsPerIteration) && spec.limits.maxAgentCreditsPerIteration > 0,
        "limits.maxAgentCreditsPerIteration must be positive.");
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
    validateAcceptance(spec.acceptance, "acceptance", Boolean(toolFailures));
    if (spec.heldOutAcceptance !== undefined) validateAcceptance(spec.heldOutAcceptance, "heldOutAcceptance", Boolean(toolFailures));
    for (const key of ["minimumScoreImprovementPoints", "maximumPassRateRegressionPoints"]) {
        const value = spec.refinement?.[key];
        assert(Number.isFinite(value) && value >= 0 && value <= 100, `refinement.${key} must be between 0 and 100.`);
    }
    assert(spec.refinement.minimumScoreImprovementPoints > 0, "refinement.minimumScoreImprovementPoints must require positive progress.");
    return spec;
}

export function loadSpec(file) {
    return parseYaml(fs.readFileSync(file, "utf8"));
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

export function summarize(trials) {
    assert(trials.length > 0, "Cannot summarize empty trials.");
    const average = (items, property) => items.reduce((sum, item) => sum + Number(item[property]), 0) / items.length;
    const group = key => Object.fromEntries([...new Set(trials.map(trial => trial[key]))].map(name => {
        const items = trials.filter(trial => trial[key] === name);
        const toolFailures = summarizeToolFailures(items);
        return [name, { count: items.length, passRate: average(items, "passed"), score: average(items, "score"), ...(toolFailures && { toolFailures }) }];
    }));
    const toolFailures = summarizeToolFailures(trials);
    return {
        count: trials.length, passRate: average(trials, "passed"), score: average(trials, "score"),
        mcpInvocationRate: average(trials, "mcpInvoked"),
        executionErrors: trials.filter(trial => trial.executionError).length,
        ...(toolFailures && { toolFailures }),
        scenarios: group("scenario"), models: group("model"),
    };
}

export function decide(baseline, incumbent, candidate, spec) {
    const reasons = [];
    assert(candidate.count === baseline.count, "Candidate trial count differs from baseline.");
    for (const [group, tolerance] of [
        ["scenarios", spec.acceptance.maximumScenarioRegressionPoints],
        ["models", spec.acceptance.maximumModelRegressionPoints],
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
    if (candidate.executionErrors) reasons.push("Candidate has execution errors.");
    if (candidate.mcpInvocationRate < spec.acceptance.minimumMcpInvocationRate) reasons.push("MCP invocation rate is below its minimum.");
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
        const accepted = !reasons.length && reduction + 1e-9 >= objective.minimumReductionPercent &&
            (candidate.passRate - baseline.passRate) * 100 + 1e-9 >= spec.acceptance.minimumPassRateImprovementPoints;
        const refined = !reasons.length && after.failuresPerTrial < current.failuresPerTrial - 1e-9 &&
            (incumbent.passRate - candidate.passRate) * 100 <= spec.refinement.maximumPassRateRegressionPoints + 1e-9;
        if (!accepted && !refined && !reasons.length) reasons.push("Candidate did not reduce matching tool failures enough.");
        return { accepted, retained: accepted || refined, reasons, failureReductionPercent: reduction };
    }
    const accepted = !reasons.length && (candidate.passRate - baseline.passRate) * 100 + 1e-9 >= spec.acceptance.minimumPassRateImprovementPoints;
    const refined = !reasons.length &&
        (candidate.score - incumbent.score) * 100 + 1e-9 >= spec.refinement.minimumScoreImprovementPoints &&
        (incumbent.passRate - candidate.passRate) * 100 <= spec.refinement.maximumPassRateRegressionPoints + 1e-9;
    if (!accepted && !refined && !reasons.length) reasons.push("Candidate did not make the required pass-rate or score progress.");
    return { accepted, retained: accepted || refined, reasons };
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

// A repair must make tests pass without deleting or skipping them; returns the reason a test file was weakened, if any.
export function testWeakening(before, after) {
    const occurrences = (text, pattern) => (text.match(pattern) ?? []).length;
    const tests = /\[\s*(?:Fact|Theory)\b/g, skips = /\bSkip\s*=/g;
    if (occurrences(after, tests) < occurrences(before, tests)) return "removed tests";
    if (occurrences(after, skips) > occurrences(before, skips)) return "skipped tests";
    return null;
}

function assertTestsNotWeakened(source, files) {
    const weakened = files.filter(file => /\/tests\/.+\.cs$/.test(file)).flatMap(file => {
        let before = "";
        try { before = git(source, ["show", `:${file}`]); } catch { /* not in the index before the repair */ }
        const absolute = path.join(source, file);
        const after = fs.existsSync(absolute) ? fs.readFileSync(absolute, "utf8") : "";
        const reason = testWeakening(before, after);
        return reason ? [`${file} (${reason})`] : [];
    });
    assert(!weakened.length, `Test repair weakened tests: ${weakened.join(", ")}`);
}

const repairableFailure = error => / exited \d+\. See /.test(error?.message ?? "");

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

async function testChanges(source, files, directory, deadline) {
    const toolsets = [...new Set(files.map(file => file.match(/^tools\/(Azure\.Mcp\.Tools\.[^/]+)\//)?.[1]).filter(Boolean))];
    for (const toolset of toolsets) {
        const project = path.join("tools", toolset, "tests", `${toolset}.Tests`, `${toolset}.Tests.csproj`);
        assert(fs.existsSync(path.join(source, project)), `Configure unit-test validation before changing ${toolset}: the conventional test project is missing.`);
        await runProcess("dotnet", ["test", "--project", project, "--configuration", "Release", "--filter-not-trait", "TestType=Live"], {
            cwd: source, deadline, log: path.join(directory, `${toolset}.tests.log`),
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
    const cell = text => String(text ?? "").replace(/\r?\n/g, " ").replace(/\|/g, "\\|");
    const notes = item => cell(item.error ?? item.decision?.reasons?.join("; "));
    const rows = report.iterations.map(item => `| ${item.iteration} | ${item.summary ? percentage(item.summary.passRate) : "-"} | ${item.summary ? percentage(item.summary.score) : "-"} |${hasObjective ? ` ${failures(item.summary)} |` : ""} ${item.decision?.accepted ? "Accepted" : item.decision?.retained ? "Refined" : "Rejected"} | ${notes(item)} |`);
    const heldOut = report.heldOut;
    const heldOutRow = (label, summary) => `| ${label} | ${percentage(summary.passRate)} | ${percentage(summary.score)} |${hasObjective ? ` ${failures(summary)} |` : ""}`;
    const heldOutScenarioRows = heldOut ? Object.keys(heldOut.baseline.scenarios ?? {}).map(name => {
        const before = heldOut.baseline.scenarios[name], after = heldOut.candidate.scenarios?.[name];
        return `| ${name} | ${percentage(before.passRate)} → ${after ? percentage(after.passRate) : "-"} |${hasObjective ? ` ${failures(before)} → ${failures(after)} |` : ""}`;
    }) : [];
    const heldOutSection = heldOut ? [
        "## Held-out check", "",
        `| Server | Pass rate | Score |${hasObjective ? " Failures/trial |" : ""}`, `| --- | --- | --- |${hasObjective ? " --- |" : ""}`,
        heldOutRow("Baseline", heldOut.baseline), heldOutRow("Accepted candidate", heldOut.candidate), "",
        `| Scenario | Pass rate |${hasObjective ? " Failures/trial |" : ""}`, `| --- | --- |${hasObjective ? " --- |" : ""}`, ...heldOutScenarioRows, "",
        `Decision: **${heldOut.decision.accepted ? "Accepted" : "Rejected"}**${heldOut.decision.failureReductionPercent === undefined ? "" : ` (failure reduction ${heldOut.decision.failureReductionPercent.toFixed(1)}%)`}${heldOut.decision.reasons?.length ? `. ${cell(heldOut.decision.reasons.join("; "))}` : ""}`, "",
    ] : [];
    fs.writeFileSync(path.join(directory, "report.md"), [
        `# ${report.name}`, "", `Status: **${report.status}**`, "",
        `MCP baseline: \`${report.baselineCommit}\``, `Evaluations: \`${report.evaluationRoot}\` (sha256 \`${report.evaluationDigest}\`)`, "",
        ...(report.baseline ? [`Baseline pass rate: ${percentage(report.baseline.passRate)}; score: ${percentage(report.baseline.score)}.`, ""] : []),
        ...(hasObjective ? [`Baseline matching tool failures per trial: ${failures(report.baseline)}; recovery rate: ${report.baseline.toolFailures.recoveryRate === null ? "-" : percentage(report.baseline.toolFailures.recoveryRate)}.`, ""] : []),
        `| Iteration | Pass rate | Score |${hasObjective ? " Failures/trial |" : ""} Decision | Notes |`, `| --- | --- | --- |${hasObjective ? " --- |" : ""} --- | --- |`, ...rows, "",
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
    assert(new Set(models).size === models.length && models.every(model => typeof model === "string" && model.trim()), "Specify unique answer models.");
    assert(judgeModel?.trim(), "Specify a judge model.");
    assert(!improvementEnabled || improvementModel?.trim(), "Specify an improvement model.");
    // Evaluations come from the working tree so they can be authored without committing; the run uses a snapshot.
    const evaluationSource = path.join(repo, spec.evaluations.root);
    assert(fs.existsSync(evaluationSource), `Evaluation root not found: ${spec.evaluations.root}`);
    const inspect = dependencies.inspect ?? inspectEvaluations;
    const evaluations = inspect(evaluationSource, spec, params);
    const development = evaluations.filter(item => !item.heldOut), heldOut = evaluations.filter(item => item.heldOut);
    const iterations = improvementEnabled ? spec.limits.maxIterations : 0;
    const heldOutRepetitions = spec.experiment.heldOutRepetitions ?? spec.experiment.repetitions;
    const count = (items, property, repetitions = spec.experiment.repetitions) =>
        items.reduce((total, item) => total + (property ? item[property] : item.stimuli.length), 0) * repetitions * models.length;
    const passes = property => count(development, property) * (1 + iterations) +
        (iterations ? count(heldOut, property, heldOutRepetitions) * 2 : 0);
    const plannedGenerations = passes();
    const plannedJudgeCalls = passes("judgeCalls");
    assert(plannedGenerations <= spec.limits.maxAnswerGenerations,
        `Plan needs ${plannedGenerations} answer generations; limit is ${spec.limits.maxAnswerGenerations}.`);
    assert(plannedJudgeCalls <= spec.limits.maxJudgeCalls,
        `Plan needs up to ${plannedJudgeCalls} judge calls; limit is ${spec.limits.maxJudgeCalls}.`);
    const plan = {
        name: spec.name, baselineCommit, evaluationRoot: spec.evaluations.root, plannedGenerations, plannedJudgeCalls, iterations,
        repetitions: spec.experiment.repetitions, heldOutRepetitions,
        models, judgeModel, improvementModel: improvementEnabled ? improvementModel : null, serverName,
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
    const runEvaluation = (binary, items, name, repetitions = spec.experiment.repetitions) => evaluateServer({
        evaluationRoot, binary, evaluations: items, models, judgeModel, params, serverName, objective: spec.objective,
        repetitions, directory: path.join(directory, name), deadline,
    });
    saveReport(directory, report);
    console.log(`Run artifacts: ${directory}`);
    try {
        const source = createSource("baseline");
        const baselineBinary = await buildServer(source, path.join(directory, "baseline-build"), deadline);
        const baselineTrials = await runEvaluation(baselineBinary, development, "baseline-results");
        writeJson(path.join(directory, "baseline-trials.json"), baselineTrials);
        report.baseline = summarize(baselineTrials);
        let incumbent = report.baseline, incumbentPatch, feedback = baselineTrials;
        let acceptedBinary;
        for (let iteration = 1; iteration <= iterations; iteration++) {
            const candidate = createSource(`candidate-${iteration}`, incumbentPatch);
            const artifacts = path.join(directory, `iteration-${iteration}`);
            fs.mkdirSync(artifacts);
            const entry = { iteration, worktree: candidate };
            report.iterations.push(entry);
            try {
                await improve({
                    source: candidate, artifacts, spec, model: improvementModel, feedback, deadline,
                });
                assert(git(candidate, ["rev-parse", "HEAD"]) === baselineCommit, "Improvement agent must not create commits.");
                let files = changedFiles(candidate);
                assertScope(files, spec);
                assert(files.length, "Improvement agent did not change any allowed files.");
                git(candidate, ["add", "--", ...files]);
                const patch = path.join(artifacts, "candidate.patch");
                const writePatch = () => fs.writeFileSync(patch, git(candidate, ["diff", "--cached", "--binary", baselineCommit]) + "\n");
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
                        (entry.repairs ??= []).push({ attempt, failure: error.message });
                        saveReport(directory, report);
                        await repair({ source: candidate, artifacts, directory: stage, spec, model: improvementModel, failure: error.message, deadline });
                        assert(git(candidate, ["rev-parse", "HEAD"]) === baselineCommit, "Repair agent must not create commits.");
                        const repaired = changedFiles(candidate);
                        assertScope(repaired, spec);
                        assert(repaired.length, "Repair agent removed every change.");
                        // The index holds the pre-repair candidate, so newly added test files that were deleted are caught too.
                        const touched = [...new Set([...files, ...repaired])];
                        assertTestsNotWeakened(candidate, touched);
                        git(candidate, ["add", "-A", "--", ...touched]);
                        files = repaired;
                        writePatch();
                    }
                }
                const trials = await runEvaluation(binary, development, `iteration-${iteration}-results`);
                writeJson(path.join(artifacts, "trials.json"), trials);
                entry.summary = summarize(trials);
                entry.decision = decide(report.baseline, incumbent, entry.summary, spec);
                feedback = trials;
                if (entry.decision.retained) {
                    incumbent = entry.summary;
                    incumbentPatch = patch;
                }
                if (entry.decision.accepted) {
                    report.acceptedPatch = patch;
                    acceptedBinary = binary;
                }
            } catch (error) {
                if (Date.now() >= deadline) throw error;
                entry.error = error.message;
                feedback = { validationFailure: error.message, previousTrials: Array.isArray(feedback) ? feedback : feedback.previousTrials };
            }
            saveReport(directory, report);
        }
        if (report.acceptedPatch && heldOut.length) {
            const before = summarize(await runEvaluation(baselineBinary, heldOut, "held-out-baseline", heldOutRepetitions));
            const after = summarize(await runEvaluation(acceptedBinary, heldOut, "held-out-candidate", heldOutRepetitions));
            const decision = decide(before, before, after, { ...spec, acceptance: spec.heldOutAcceptance ?? spec.acceptance });
            report.heldOut = { baseline: before, candidate: after, decision };
            if (!decision.accepted) report.acceptedPatch = null;
        }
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

async function improveCandidate({ source, artifacts, spec, model, feedback, deadline }) {
    const packet = path.join(artifacts, "feedback.json");
    writeJson(packet, feedback);
    const objective = spec.objective?.toolFailures;
    const prompt = [
        "Improve Azure MCP implementation and tool descriptions using this development-evaluation feedback.",
        `Read ${packet}. Only edit these repository-relative files or directory prefixes:`,
        ...spec.target.editablePaths,
        ...(objective ? [
            `Primary objective: reduce failed MCP tool calls matching /${objective.call}/ per trial. Each trial's toolFailures`,
            "field counts them and includes sample failing arguments and results. Help the agent avoid the failing call or",
            "recover on its next attempt, for example with actionable error messages, guidance in tool descriptions, or",
            "better parameter handling. Never hide a failure, report a failed operation as successful, or discourage use of the tool.",
            "The judged pass rate must not regress.",
        ] : []),
        `Do not change evaluations under ${spec.evaluations.root}, graders, fixtures, Git configuration, commits, branches, or external repositories.`,
        "Do not use network tools, deploy Azure resources, push, or open a pull request.",
        "Address the general failure mechanism; do not special-case the evaluation prompts.",
        "Follow AGENTS.md. Add focused unit tests for changed behavior and update affected command documentation.",
        "Update existing unit tests whose expectations your change legitimately alters; do not delete or skip tests.",
        "The runner will build, run affected toolset unit tests, and evaluate your changes after you finish.",
    ].join("\n");
    await runCopilot({ source, prompt, model, spec, addDirectory: artifacts, log: path.join(artifacts, "agent.jsonl"), deadline });
}

async function repairCandidate({ source, artifacts, directory, spec, model, failure, deadline }) {
    const prompt = [
        "Your earlier change to this Azure MCP worktree failed the runner's build or unit tests:",
        failure,
        "Read that log, find the root cause, and fix it. Keep the intent of the change; fix the implementation, or update",
        "test expectations only where the new behavior is intended. Do not delete, skip, or weaken tests to make them pass.",
        "Only edit these repository-relative files or directory prefixes:",
        ...spec.target.editablePaths,
        `Do not change evaluations under ${spec.evaluations.root}, graders, fixtures, Git configuration, commits, branches, or external repositories.`,
        "You cannot run commands; the runner will rebuild and rerun the tests after you finish.",
    ].join("\n");
    await runCopilot({ source, prompt, model, spec, addDirectory: artifacts, log: path.join(directory, "agent.jsonl"), deadline });
}

async function runCopilot({ source, prompt, model, spec, addDirectory, log, deadline }) {
    await runProcess("copilot", [
        "-p", prompt, "--model", model, "--allow-tool", "write",
        "--deny-tool", "shell", "--deny-tool", "web_fetch", "--disable-builtin-mcps",
        "--no-ask-user", "--no-auto-update", "--sync-session", "off", "--output-format", "json",
        "--max-ai-credits", String(spec.limits.maxAgentCreditsPerIteration), "--add-dir", addDirectory,
    ], { cwd: source, deadline, log });
}

async function main() {
    const { values } = parseArgs({
        options: {
            spec: { type: "string", default: fileURLToPath(new URL("specs/functions-vnet.yaml", import.meta.url)) },
            repo: { type: "string", default: git(process.cwd(), ["rev-parse", "--show-toplevel"]) },
            baseline: { type: "string" }, param: { type: "string", multiple: true },
            "answer-model": { type: "string", multiple: true }, "judge-model": { type: "string" },
            "improvement-model": { type: "string" }, "dry-run": { type: "boolean" },
            "baseline-only": { type: "boolean" }, help: { type: "boolean" },
        },
    });
    if (values.help) {
        console.log([
            "Usage: node hillclimb.mjs [--spec <yaml>] [--param KEY=VALUE ...] [--dry-run | --baseline-only]",
            "       [--baseline <ref>] [--answer-model <id> ...] [--judge-model <id>] [--improvement-model <id>]",
            "Model and baseline flags override the spec; --param overrides evaluations.params.",
        ].join("\n"));
        return;
    }
    const params = Object.fromEntries((values.param ?? []).map(entry => {
        const separator = entry.indexOf("=");
        assert(separator > 0, `--param must be KEY=VALUE: ${entry}`);
        return [entry.slice(0, separator), entry.slice(separator + 1)];
    }));
    assert(!("AGENT_ENVIRONMENT" in params), "AGENT_ENVIRONMENT is set by the runner.");
    const result = await runHillclimb({
        spec: loadSpec(values.spec), repo: values.repo, baseline: values.baseline, params,
        models: values["answer-model"], judgeModel: values["judge-model"], improvementModel: values["improvement-model"],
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
