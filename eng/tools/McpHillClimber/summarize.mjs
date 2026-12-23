#!/usr/bin/env node
// Writes a detailed Markdown summary of a hill-climb run directory, and optionally a shareable results folder.
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { parseArgs } from "node:util";
import { changeUsage, usageTable } from "./credit.mjs";
import { resolveArgumentPath } from "./process.mjs";
import { failureExcerpt, formatTokens, loadSpec, readAgentUsage, resolveSpecPath, sumTokens, validateDiagnosis } from "./hillclimb.mjs";
import { classifyFailure, compilePattern, describeCall, hasGraderError, matchingToolCalls, modelMismatch, sessionToolErrors } from "./vally.mjs";

export { classifyFailure };

const percent = value => value === undefined || value === null ? "-" : `${(value * 100).toFixed(1)}%`;
const number = (value, digits = 2) => value === undefined || value === null ? "-" : value.toFixed(digits);
const tokens = value => value === undefined || value === null ? "-" : `~${Math.round(value / 1000)}K`;
const cell = value => String(value ?? "").replace(/\\/g, "\\\\").replace(/\|/g, "\\|").replace(/\s+/g, " ").trim();
const table = (header, rows) => [`| ${header.join(" | ")} |`, `| ${header.map(() => "---").join(" | ")} |`,
    ...rows.map(row => `| ${row.map(cell).join(" | ")} |`)].join("\n");
const readJson = file => fs.existsSync(file) ? JSON.parse(fs.readFileSync(file, "utf8")) : undefined;
const shortStimulus = (stimulus, others) => {
    // Drops the words every stimulus shares, so "Query X (outbound lab)" becomes "outbound lab".
    const inner = stimulus.match(/\(([^)]+)\)\s*$/)?.[1];
    return inner && others.every(other => other === stimulus || other.replace(/\s*\([^)]+\)\s*$/, "") === stimulus.replace(/\s*\([^)]+\)\s*$/, ""))
        ? inner : stimulus;
};

// Rubric evidence usually praises first and explains the miss after "However"; keep the miss.
function shortfall(evidence, limit = 320) {
    const text = String(evidence ?? "").replace(/\s+/g, " ").trim();
    const index = text.search(/\bHowever,?\s/);
    const kept = index >= 0 ? text.slice(index) : text;
    return kept.length > limit ? `${kept.slice(0, limit).replace(/\s+\S*$/, "")}…` : kept;
}

// Documentation and guidance tools can quote an error code without reading the resource, so they never count as evidence.
const guidanceTool = /documentation|bestpractices/i;
const authError = /InvalidAuthenticationToken|AADSTS\d+|CredentialUnavailable|AuthenticationFailed|"status"\s*:\s*401\b/;

// Whether a successful Azure MCP call returned the fact a diagnosis needs, per the spec's diagnosis.evidence rules.
// Undefined when no rule covers the prompt.
function evidenceFound(rules, stimulus, calls) {
    const rule = rules.find(item => compilePattern(item.stimulus).test(stimulus ?? ""));
    if (!rule) return undefined;
    const evidence = compilePattern(rule.evidence);
    const tools = rule.tools ? compilePattern(rule.tools) : undefined;
    return calls.some(call => {
        const name = `${call.name} ${typeof call.args?.command === "string" ? call.args.command : ""}`;
        return !call.failed && (tools ? tools.test(name) : !guidanceTool.test(name)) && evidence.test(call.result);
    });
}

function readPhase(directory, plan) {
    if (!fs.existsSync(directory)) return undefined;
    const rules = plan.spec?.diagnosis?.evidence ?? [];
    // Without a tool-failure objective, every MCP call counts, so the summary still shows which calls failed.
    const call = plan.spec?.objective?.toolFailures?.call ?? ".";
    const scenarioOf = new Map(plan.evaluations.flatMap(evaluation => evaluation.stimuli.map(stimulus => [stimulus, evaluation.relative])));
    const trials = [];
    for (const task of fs.readdirSync(directory).sort()) {
        const file = path.join(directory, task, "trials.jsonl");
        if (!fs.existsSync(file)) continue;
        const records = fs.readFileSync(file, "utf8").split(/\r?\n/).filter(line => line.trim()).map(line => JSON.parse(line))
            .filter(record => record.type === "trial-result");
        for (const record of records) {
            const stimulus = record.stimulus ?? record.trajectory?.stimulus?.name;
            const events = record.trajectory?.events ?? [];
            const errors = sessionToolErrors(path.dirname(file), record);
            const calls = matchingToolCalls(events, plan.serverName, call, errors).calls;
            const allCalls = call === "." ? calls : matchingToolCalls(events, plan.serverName, ".", errors).calls;
            const error = record.status === "error" ? String(record.error ?? "execution error") : modelMismatch(record, record.model) ??
                (hasGraderError(record.gradeResult) ? `LLM judge error after ${record.regradeAttempts ?? 0} re-grade(s)` : undefined);
            trials.push({
                scenario: scenarioOf.get(stimulus) ?? record.evalName, stimulus, model: record.model, index: record.trialIndex,
                passed: !error && record.status === "success" && record.gradeResult?.passed === true,
                error,
                failedGraders: (record.gradeResult?.details ?? []).filter(detail => !detail.passed)
                    .map(detail => ({ name: `${detail.name ?? detail.graderType}${detail.label ? ` (${detail.label})` : ""}`, evidence: detail.evidence })),
                failures: calls.filter(item => item.failed).map(item => classifyFailure(item.result)),
                toolCalls: allCalls.map(item => describeCall(item, plan.serverName)),
                evidence: evidenceFound(rules, stimulus, allCalls),
                // Only when sign-in failed and no other Azure MCP call worked; a tenant error on a side tool doesn't hide a tool gap.
                authBlocked: allCalls.some(item => authError.test(item.result)) &&
                    !allCalls.some(item => !item.failed && !guidanceTool.test(`${item.name} ${item.args?.command ?? ""}`)),
            });
        }
    }
    return trials.sort((a, b) => a.scenario.localeCompare(b.scenario) || a.stimulus.localeCompare(b.stimulus) ||
        a.model.localeCompare(b.model) || a.index - b.index);
}

function newestTime(directory) {
    let newest = fs.statSync(directory).mtimeMs;
    for (const entry of fs.readdirSync(directory, { withFileTypes: true, recursive: true })) {
        if (entry.isFile()) newest = Math.max(newest, fs.statSync(path.join(entry.parentPath ?? entry.path, entry.name)).mtimeMs);
    }
    return newest;
}

function span(directory) {
    return fs.existsSync(directory) ? { start: fs.statSync(directory).birthtimeMs, end: newestTime(directory) } : undefined;
}

// Reads one improvement-agent session: the usage export when present, otherwise the CLI's closing text summary.
function agentSession(directory) {
    const log = path.join(directory, "agent.jsonl");
    if (!fs.existsSync(log)) return undefined;
    const text = fs.readFileSync(log, "utf8");
    const usage = readAgentUsage(path.join(directory, "agent-usage.json"));
    const printed = text.match(/AI Credits\s+([\d.]+)\s+\(([^)]+)\)/);
    const changes = text.match(/Changes\s+\+(\d+)\s+-(\d+)/);
    return {
        model: usage.models.join(", ") || text.match(/Using model "([^"]+)"/)?.[1],
        aiCredits: usage.aiCredits ?? (printed ? Number(printed[1]) : null),
        tokens: usage.tokens,
        duration: printed?.[2],
        changes: changes ? `+${changes[1]} -${changes[2]}` : undefined,
    };
}

function patchFacts(file) {
    if (!file || !fs.existsSync(file)) return { files: [], changelog: [] };
    const lines = fs.readFileSync(file, "utf8").split(/\r?\n/);
    const files = [];
    const changelog = [];
    let current;
    for (const line of lines) {
        const header = line.match(/^diff --git a\/(\S+)/);
        if (header) { current = header[1]; files.push(current); continue; }
        const description = current?.includes("changelog-entries/") && line.match(/^\+\s*description:\s*"?(.*?)"?\s*$/);
        if (description) changelog.push(description[1]);
    }
    return { files, changelog };
}

const logOf = message => String(message ?? "").match(/ See (.+)$/)?.[1];
const excerptOf = message => {
    const log = logOf(message);
    return log && fs.existsSync(log) ? failureExcerpt(fs.readFileSync(log, "utf8"), 20) : undefined;
};

function metricsRow(label, summary, baseline, extra) {
    const failures = summary?.toolFailures;
    const base = baseline?.toolFailures?.failuresPerTrial;
    const change = failures && base ? ` (${failures.failuresPerTrial <= base ? "−" : "+"}${Math.abs((1 - failures.failuresPerTrial / base) * 100).toFixed(0)}%)` : "";
    return [label, percent(summary?.passRate), percent(summary?.score),
        failures ? `${number(failures.failuresPerTrial)}${label === "Baseline" ? "" : change}` : "-",
        percent(failures?.recoveryRate), number(failures?.meanTurnsToSuccess, 1), tokens(failures?.meanInputTokensToSuccess),
        summary?.cliCalls === undefined ? "-" : `${summary.cliTrials} / ${summary.cliCalls}`, ...extra];
}

function trialGrid(trials) {
    const groups = new Map();
    for (const trial of trials) {
        const key = `${trial.scenario}\u0000${trial.stimulus}\u0000${trial.model}`;
        groups.set(key, [...(groups.get(key) ?? []), trial]);
    }
    const stimuli = [...new Set(trials.map(trial => trial.stimulus))];
    const models = new Set(trials.map(trial => trial.model));
    const width = Math.max(...[...groups.values()].map(group => group.length));
    const rows = [...groups.values()].map(group => [
        `${shortStimulus(group[0].stimulus, stimuli)}${models.size > 1 ? ` (${group[0].model})` : ""}`,
        ...Array.from({ length: width }, (_, index) => group[index] ? (group[index].error ? "Error" : group[index].passed ? "Pass" : "Fail") : ""),
        group.map(trial => trial.failures.length).join(", "),
    ]);
    return table(["Prompt", ...Array.from({ length: width }, (_, index) => `t${index}`), "Failed calls per trial"], rows);
}

// Why a failed trial failed, when the spec says which fact each diagnosis needs: the tool never returned it, the agent
// didn't get it although other trials of the same prompt did, sign-in blocked it, or the agent had it and still
// reasoned wrongly. Only tool gaps and tool use are failures an MCP change can fix.
export const causes = {
    error: "Execution or judge error",
    auth: "Sign-in or tenant error blocked every Azure MCP call",
    gap: "Tool gap: no trial got the evidence from Azure MCP",
    use: "Tool use: other trials got the evidence, this one didn't",
    reasoning: "Reasoning: the evidence was in Azure MCP output",
    unclassified: "Not classified: no diagnosis.evidence rule",
};

export function failureCause(trial, trials) {
    if (trial.passed) return undefined;
    if (trial.error) return causes.error;
    if (trial.evidence === undefined) return causes.unclassified;
    if (trial.evidence) return causes.reasoning;
    if (trial.authBlocked) return causes.auth;
    return trials.some(other => other.stimulus === trial.stimulus && other.evidence) ? causes.use : causes.gap;
}

function causeTable(phases) {
    const labels = phases.map(([label]) => label);
    const counts = phases.map(([, trials]) => trials.map(trial => failureCause(trial, trials)).filter(Boolean));
    const rows = Object.values(causes).filter(cause => counts.some(list => list.includes(cause)))
        .map(cause => [cause, ...counts.map(list => list.filter(item => item === cause).length)]);
    return rows.length ? table(["Cause", ...labels], rows) : "No trial failed.";
}

function whyTrialsFailed(trials) {
    const stimuli = [...new Set(trials.map(trial => trial.stimulus))];
    const classified = trials.some(trial => trial.evidence !== undefined);
    const lines = trials.filter(trial => !trial.passed).map(trial => {
        const reasons = trial.error ? [`execution error: ${shortfall(trial.error)}`]
            : trial.failedGraders.map(grader => `${grader.name}: ${shortfall(grader.evidence)}`);
        const cause = classified && !trial.error ? ` (${failureCause(trial, trials).split(":")[0].toLowerCase()})` : "";
        return `- **${shortStimulus(trial.stimulus, stimuli)} t${trial.index}**${cause}: ${reasons.join(" ") || "no failing grader recorded"}`;
    });
    return lines.length ? ["Why trials failed:", "", ...lines].join("\n") : "Every trial passed.";
}

function failureTypes(phases) {
    const counts = new Map();
    const details = new Map();
    for (const [label, trials] of phases) {
        for (const failure of trials.flatMap(trial => trial.failures)) {
            const row = counts.get(failure.type) ?? new Map();
            row.set(label, (row.get(label) ?? 0) + 1);
            counts.set(failure.type, row);
            if (failure.detail) {
                const seen = details.get(failure.type) ?? new Map();
                seen.set(failure.detail, (seen.get(failure.detail) ?? 0) + 1);
                details.set(failure.type, seen);
            }
        }
    }
    if (!counts.size) return undefined;
    const labels = phases.map(([label]) => label);
    const rows = [...counts].sort((a, b) => sum(b[1]) - sum(a[1]))
        .map(([type, row]) => [type, ...labels.map(label => row.get(label) ?? 0)]);
    rows.push(["**Total**", ...labels.map(label => `**${phases.find(([name]) => name === label)[1].reduce((total, trial) => total + trial.failures.length, 0)}**`)]);
    const notes = [...details].map(([type, seen]) => `- ${type}: ${[...seen].sort((a, b) => b[1] - a[1])
        .map(([detail, count]) => `\`${detail}\` (${count})`).join(", ")}`);
    return [table(["Failure type", ...labels], rows), "", "What the agent got wrong, across all phases:", "", ...notes].join("\n");
}

const sum = map => [...map.values()].reduce((total, value) => total + value, 0);

export function buildSummary(runDirectory, { linkPatch = iteration => path.join(runDirectory, `iteration-${iteration}`, "candidate.patch"), diagnosis } = {}) {
    const report = readJson(path.join(runDirectory, "report.json"));
    const saved = readJson(path.join(runDirectory, "plan.json"));
    if (!report || !saved) throw new Error(`${runDirectory} has no report.json and plan.json; is the run finished?`);
    // --spec lets a run that predates diagnosis.evidence, or one with different rules, be classified again.
    const plan = diagnosis ? { ...saved, spec: { ...saved.spec, diagnosis } } : saved;
    const spec = plan.spec ?? {};
    const objective = spec.objective?.toolFailures;
    const started = fs.statSync(path.join(runDirectory, "plan.json")).birthtimeMs;
    const date = new Date(started);
    const day = `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, "0")}-${String(date.getDate()).padStart(2, "0")}`;
    const time = ms => new Date(ms).toLocaleTimeString("en-US", { hour: "numeric", minute: "2-digit" });
    const minutes = (start, end) => `~${Math.max(1, Math.round((end - start) / 60000))} min`;

    const baselineTrials = readPhase(path.join(runDirectory, "baseline-results"), plan) ?? [];
    const iterations = report.iterations.map(item => ({
        ...item,
        trials: readPhase(path.join(runDirectory, `iteration-${item.iteration}-results`), plan),
        agents: [agentSession(path.join(runDirectory, `iteration-${item.iteration}`)),
            ...(item.repairs ?? []).map(repair => agentSession(path.join(runDirectory, `iteration-${item.iteration}`, `repair-${repair.attempt}`)))]
            .filter(Boolean),
        patchFacts: patchFacts(item.patch),
    }));
    // Older runs saved one held-out candidate under held-out-candidate (always the last accepted iteration); newer ones
    // save each finalist by iteration.
    const lastAccepted = iterations.findLast(item => item.decision?.accepted)?.iteration;
    const heldOutCandidates = (report.heldOut?.candidates ?? (report.heldOut
        ? [{ iteration: report.heldOut.iteration ?? lastAccepted, results: "held-out-candidate", summary: report.heldOut.candidate, decision: report.heldOut.decision }] : []))
        .map(item => ({ ...item, trials: readPhase(path.join(runDirectory, item.results), plan) }));
    const heldOut = { baseline: readPhase(path.join(runDirectory, "held-out-baseline"), plan) };
    const accepted = iterations.find(item => item.iteration === (report.acceptedIteration ?? report.heldOut?.iteration ?? lastAccepted));
    const heldOutLabel = item => item.iteration ? `Held-out iteration ${item.iteration}` : "Held-out candidate";
    const models = [...new Set(iterations.flatMap(item => item.agents.map(agent => agent.model)).filter(Boolean))];

    const decisionText = item => item.error ? `Failed: ${item.error.split(/\r?\n/)[0].replace(/ See .+$/, "")}`
        : item.decision?.accepted ? "Accepted" : item.decision?.retained ? "Refined: kept as the starting point, not accepted"
            : `Rejected: ${(item.decision?.reasons ?? []).join(" ") || "no improvement"}`;
    const credits = item => {
        const known = item.agents.map(agent => agent.aiCredits).filter(value => typeof value === "number");
        return known.length ? number(known.reduce((total, value) => total + value, 0)) : "-";
    };
    const sessions = iterations.flatMap(item => item.agents);
    const knownCredits = sessions.map(agent => agent.aiCredits).filter(value => typeof value === "number");
    const totalTokens = sumTokens(sessions.map(agent => agent.tokens));
    const tokenText = tokens => `${formatTokens(tokens.input)} input (${formatTokens(tokens.cacheRead)} cached), ${formatTokens(tokens.output)} output tokens`;

    const out = [];
    out.push(`# ${report.name} hill-climb, ${day}: detailed summary`, "");
    const best = iterations.filter(item => item.decision?.failureReductionPercent !== undefined)
        .sort((a, b) => b.decision.failureReductionPercent - a.decision.failureReductionPercent)[0];
    out.push(`**Outcome: ${report.status}.** ${report.status === "accepted"
        ? `Iteration ${accepted?.iteration}'s change was accepted${report.heldOut ? " and confirmed on the held-out set" : ""}.`
        : report.heldOut?.decision && !report.heldOut.decision.accepted
            ? `Iteration ${accepted?.iteration}'s change passed the development set but not the held-out set: ${report.heldOut.decision.reasons.join(" ")}`
            : `No change met the acceptance bar${best ? `; the best was iteration ${best.iteration} at ${best.decision.failureReductionPercent.toFixed(1)}% fewer failed calls` : ""}${objective ? ` (bar: ${objective.minimumReductionPercent}%)` : ""}.`}`, "");
    if (report.stopReason === "no-actionable-failures") {
        out.push(`The run stopped after ${report.iterations.length} of ${plan.iterations} planned iteration(s): the trials the next improvement round would start from had no failures left to fix.`, "");
    }
    out.push("<!-- Add your conclusions and next steps here; everything else is generated by summarize.mjs. -->", "");

    out.push("## Setup", "");
    const describe = held => plan.evaluations.filter(evaluation => evaluation.heldOut === held)
        .map(evaluation => `\`${evaluation.relative}\` (${evaluation.stimuli.length} prompts)`).join(", ") || "none";
    out.push(table(["Setting", "Value"], [
        ["Spec", `\`${report.name}\``],
        ["MCP baseline commit", `\`${report.baselineCommit}\``],
        ["Evaluations digest", `\`${report.evaluationDigest}\``],
        ["Agent under test", report.models.join(", ")],
        ["Judge", report.judgeModel],
        ["Improvement agent", `${spec.improvementAgent?.runner ?? "copilot-cli"}, requested \`${report.improvementModel}\`${models.length ? `, ran on \`${models.join("`, `")}\`` : ""}`],
        ["Skills", report.skills === "none" ? "`none`: no skills for the improvement agent; a trial that loads or invokes a skill fails the run" : `\`${report.skills ?? "all"}\``],
        ...(knownCredits.length ? [["Improvement agent cost", `${number(knownCredits.reduce((total, value) => total + value, 0))} AI credits over ${sessions.length} sessions${knownCredits.length < sessions.length ? ` (${sessions.length - knownCredits.length} unknown)` : ""}`]] : []),
        ...(totalTokens ? [["Improvement agent tokens", tokenText(totalTokens)]] : []),
        ["Development set", `${describe(false)}, ${report.repetitions ?? plan.repetitions} runs each`],
        ["Held-out set", `${describe(true)}, ${report.heldOutRepetitions ?? plan.heldOutRepetitions ?? report.repetitions} runs each`],
        ...(objective ? [["Objective", `Failed calls matching \`${objective.call}\`: at least ${objective.minimumReductionPercent}% fewer per trial, pass rate down at most ${objective.maximumPassRateRegressionPoints} points, success rate down at most ${objective.maximumSuccessRateRegressionPoints} points`]] : []),
        ["Acceptance", Object.entries(spec.acceptance ?? {}).map(([key, value]) => `${key} ${value}`).join(", ")],
        ...(spec.heldOutAcceptance ? [["Held-out acceptance", Object.entries(spec.heldOutAcceptance).map(([key, value]) => `${key} ${value}`).join(", ")]] : []),
        ["Editable paths", (spec.target?.editablePaths ?? report.editablePaths ?? []).map(item => `\`${item}\``).join(", ")],
        ["Unit-test repairs", String(spec.improvementAgent?.maxTestRepairs ?? 0)],
    ]), "");
    if (models.some(model => model !== report.improvementModel)) {
        out.push(`> The improvement agent did not run on the requested model; it ran on \`${models.join("`, `")}\`. Runs before the Copilot CLI argument-forwarding fix ignored \`--model\`; otherwise an administrator setting can force a model.`, "");
    }

    out.push("## Timeline (local time)", "");
    const steps = [];
    const add = (label, range) => range && steps.push([time(range.start), label, minutes(range.start, range.end)]);
    add("Baseline server built", span(path.join(runDirectory, "baseline-build")));
    add("Baseline: development set", span(path.join(runDirectory, "baseline-results")));
    for (const item of iterations) {
        const directory = path.join(runDirectory, `iteration-${item.iteration}`);
        const results = span(path.join(runDirectory, `iteration-${item.iteration}-results`));
        const whole = span(directory);
        if (!whole) continue;
        const end = Math.max(whole.end, results?.end ?? 0);
        steps.push([time(whole.start), `Iteration ${item.iteration}: ${item.error ? "change, build or tests failed" : results ? "change, build, tests and development set" : "change"}${item.repairs?.length ? `, ${item.repairs.length} repair attempt(s)` : ""}`, minutes(whole.start, end)]);
    }
    add("Held-out set on the baseline server", span(path.join(runDirectory, "held-out-baseline")));
    for (const item of heldOutCandidates) {
        add(`Held-out set on the ${item.iteration ? `iteration ${item.iteration}` : "candidate"} server`, span(path.join(runDirectory, item.results)));
    }
    const finished = fs.statSync(path.join(runDirectory, "report.json")).mtimeMs;
    steps.push([time(finished), `Run finished: ${report.status}`, `~${((finished - started) / 3600000).toFixed(1)} h total`]);
    out.push(table(["Time", "Phase", "Length"], steps), "");

    out.push("## Development set results", "");
    out.push(table(["", "Pass rate", "Score", "Failed calls / trial", "Recovery on next call", "Turns to first success", "Input tokens to first success", "az CLI trials / calls", "Agent credits", "Decision"], [
        metricsRow("Baseline", report.baseline, undefined, ["-", "-"]),
        ...iterations.map(item => metricsRow(`Iteration ${item.iteration}`, item.summary, report.baseline, [credits(item), decisionText(item)])),
    ]), "");
    const phases = [["Baseline", baselineTrials], ...iterations.filter(item => item.trials).map(item => [`Iteration ${item.iteration}`, item.trials])];
    if (heldOut.baseline) phases.push(["Held-out baseline", heldOut.baseline]);
    for (const item of heldOutCandidates) if (item.trials) phases.push([heldOutLabel(item), item.trials]);
    const types = failureTypes(phases);
    if (types) out.push(objective ? "## Failed calls by type" : "## Failed MCP calls by type", "", types, "");
    if (plan.spec?.diagnosis?.evidence?.length) {
        out.push("## Failed trials by cause", "",
            "Each failed trial is classified by whether a successful Azure MCP call returned the evidence its prompt needs (`diagnosis.evidence` in the spec; documentation tools don't count). An MCP change can only fix tool gaps and tool use; reasoning failures had the evidence and still answered wrongly.", "",
            causeTable(phases), "");
    }

    out.push("## Baseline", "", trialGrid(baselineTrials), "", whyTrialsFailed(baselineTrials), "");

    let incumbent = "the baseline";
    for (const item of iterations) {
        out.push(`## Iteration ${item.iteration}: ${decisionText(item).split(":")[0].toLowerCase()}`, "");
        out.push(`Built on ${incumbent}. [Patch](${linkPatch(item.iteration)}) changes ${item.patchFacts.files.length} files:`, "");
        out.push(...item.patchFacts.files.map(file => `- \`${file}\``), "");
        if (item.patchFacts.changelog.length) out.push("Its changelog entry says:", "", ...item.patchFacts.changelog.map(text => `> ${text}`), "");
        for (const [index, agent] of item.agents.entries()) {
            out.push(`- ${index ? `Repair ${index}` : "Change"} session: ${[agent.model && `model \`${agent.model}\``, agent.aiCredits !== null && `${number(agent.aiCredits)} AI credits`, agent.tokens && tokenText(agent.tokens), agent.duration, agent.changes && `${agent.changes} lines`].filter(Boolean).join(", ")}`);
        }
        if (item.agents.length) out.push("");
        // Repeated failures are common when a repair doesn't work; show each distinct one once.
        const comparable = text => text?.replace(/\(\d+(\.\d+)?\s*m?s\)/g, "");
        let previousExcerpt;
        const failure = (label, message, tail) => {
            const excerpt = excerptOf(message);
            if (excerpt && comparable(excerpt) === comparable(previousExcerpt)) {
                out.push(`${label} failed the build or unit tests the same way${tail}.`, "");
            } else {
                out.push(`${label} failed the build or unit tests${tail}${excerpt ? ":" : "."}`, "");
                if (excerpt) out.push("```text", excerpt, "```", "");
            }
            previousExcerpt = excerpt;
        };
        const attemptLabel = index => index ? `Repair ${index}` : "The change";
        (item.repairs ?? []).forEach((repair, index) => failure(attemptLabel(index), repair.failure, ""));
        if (item.error && logOf(item.error)) failure(attemptLabel(item.repairs?.length ?? 0), item.error, ", so the iteration was never evaluated");
        else if (item.error) out.push(`Error: ${item.error}`, "");
        if (item.trials) out.push(trialGrid(item.trials), "", whyTrialsFailed(item.trials), "");
        if (item.trials && item.patchFacts.files.length) {
            out.push("Did the development trials use the changed code? (Matched by toolset and command name; shared code counts any call to its toolset.)", "",
                usageTable(changeUsage(item.patchFacts.files, item.trials)), "");
        }
        const heldOutTrials = heldOutCandidates.find(candidate => candidate.iteration === item.iteration)?.trials;
        if (heldOutTrials && item.patchFacts.files.length) {
            out.push("Did the held-out trials use the changed code?", "", usageTable(changeUsage(item.patchFacts.files, heldOutTrials)), "");
        }
        if (item.decision?.accepted || item.decision?.retained) incumbent = `iteration ${item.iteration}`;
    }

    if (report.heldOut) {
        const names = heldOutCandidates.map(item => item.iteration ? `iteration ${item.iteration}` : "the candidate").join(" and ");
        out.push(`## Held-out check: ${names} vs. the baseline`, "");
        if (heldOutCandidates.length > 1) {
            out.push(`The best accepted candidate by development pass rate and the last accepted one were both checked; ${report.acceptedIteration ? `iteration ${report.acceptedIteration} was kept` : "neither passed"}.`, "");
        }
        out.push(table(["", "Pass rate", "Score", "Failed calls / trial", "Recovery on next call", "Turns to first success", "Input tokens to first success", "az CLI trials / calls"], [
            metricsRow("Baseline", report.heldOut.baseline, undefined, []),
            ...heldOutCandidates.map(item => metricsRow(item.iteration ? `Iteration ${item.iteration}` : "Candidate", item.summary, report.heldOut.baseline, [])),
        ]), "");
        const scenarios = Object.keys(report.heldOut.baseline.scenarios ?? {});
        for (const item of heldOutCandidates) {
            if (heldOutCandidates.length > 1) out.push(`Iteration ${item.iteration} by prompt file:`, "");
            out.push(table(["Prompt file", "Pass rate", "Failed calls / trial"], scenarios.map(name => {
                const before = report.heldOut.baseline.scenarios[name], after = item.summary.scenarios[name];
                return [`\`${name}\``, `${percent(before.passRate)} → ${percent(after?.passRate)}`,
                    `${number(before.toolFailures?.failuresPerTrial)} → ${number(after?.toolFailures?.failuresPerTrial)}`];
            })), "");
            out.push(`Decision${heldOutCandidates.length > 1 ? ` for iteration ${item.iteration}` : ""}: **${item.decision.accepted ? "accepted" : "rejected"}**. ${item.decision.reasons.join(" ")}`, "");
        }
        for (const [label, trials] of [["Baseline server", heldOut.baseline],
            ...heldOutCandidates.map(item => [item.iteration ? `Iteration ${item.iteration} server` : "Candidate server", item.trials])]) {
            if (trials) out.push(`### ${label}`, "", trialGrid(trials), "", whyTrialsFailed(trials), "");
        }
    } else {
        out.push("## Held-out check", "", "Not run: held-out evaluations only confirm an accepted change.", "");
    }
    return `${out.join("\n").replace(/\n{3,}/g, "\n\n").trimEnd()}\n`;
}

const escape = value => value.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");

// Removes local paths, GUIDs (subscription and session IDs), and any --redact values from shared text.
export function sanitize(text, { runDirectory, repo, redact = [], replaceIds = true }) {
    let result = text;
    const replacements = [[runDirectory, "<run>"], [repo, "<repo>"], [os.homedir(), "~"], ...redact.map(value => [value, "<redacted>"])]
        .filter(([value]) => value);
    for (const [value, replacement] of replacements) {
        for (const variant of new Set([value, value.replace(/\\/g, "/"), value.replace(/\\/g, "\\\\")])) {
            result = result.replace(new RegExp(escape(variant), "gi"), replacement);
        }
    }
    return replaceIds ? result.replace(/\b[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\b/gi, "<guid>") : result;
}

export function exportResults(runDirectory, target, { repo, redact = [], diagnosis }) {
    fs.mkdirSync(target, { recursive: true });
    const options = { runDirectory, repo, redact };
    const write = (name, text, replaceIds = true) => fs.writeFileSync(path.join(target, name), sanitize(text, { ...options, replaceIds }));
    const copied = [];
    for (const name of ["report.md", "report.json", "plan.json"]) {
        const file = path.join(runDirectory, name);
        if (fs.existsSync(file)) { write(name, fs.readFileSync(file, "utf8")); copied.push(name); }
    }
    const report = readJson(path.join(runDirectory, "report.json"));
    for (const item of report.iterations) {
        if (item.patch && fs.existsSync(item.patch)) {
            write(`iteration-${item.iteration}.patch`, fs.readFileSync(item.patch, "utf8"), false);
        }
        const log = logOf(item.error);
        if (log && fs.existsSync(log)) write(`iteration-${item.iteration}-unit-tests.log`, fs.readFileSync(log, "utf8"));
    }
    write("detailed-summary.md", buildSummary(runDirectory, { linkPatch: iteration => `iteration-${iteration}.patch`, diagnosis }));
    return target;
}

function main() {
    const { values } = parseArgs({
        options: {
            run: { type: "string" }, out: { type: "string" }, export: { type: "string" },
            redact: { type: "string", multiple: true }, spec: { type: "string" }, help: { type: "boolean" },
        },
    });
    if (values.help || !values.run) {
        console.log([
            "Usage: npm run summarize -- --run <run directory> [--spec <name or file>] [--out <file>] [--export <directory> [--redact <text> ...]]",
            "Writes <run>/detailed-summary.md (or --out). --export also writes a shareable copy of the summary, report,",
            "plan, iteration patches, and failing unit-test logs with local paths, GUIDs, and --redact values removed.",
            "--spec classifies failed trials with that spec's diagnosis.evidence rules instead of the ones the run saved.",
        ].join("\n"));
        return;
    }
    const runDirectory = resolveArgumentPath(values.run);
    const out = values.out ? resolveArgumentPath(values.out) : path.join(runDirectory, "detailed-summary.md");
    const diagnosis = values.spec ? validateDiagnosis(loadSpec(resolveSpecPath(values.spec)).diagnosis) : undefined;
    fs.writeFileSync(out, buildSummary(runDirectory, { diagnosis }));
    console.log(`Summary: ${out}`);
    if (values.export) {
        const repo = path.resolve(fileURLToPath(new URL("../../..", import.meta.url)));
        console.log(`Export: ${exportResults(runDirectory, resolveArgumentPath(values.export), { repo, redact: values.redact ?? [], diagnosis })}`);
    }
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
    try { main(); } catch (error) { console.error(error.message); process.exitCode = 1; }
}
