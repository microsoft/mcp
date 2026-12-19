// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { createRequire } from "node:module";
import { fileURLToPath } from "node:url";
import { runProcess } from "./process.mjs";

// The repository pins vally in eng/common/scripts/eval; reuse it instead of a global install.
const evalPackageDirectory = fileURLToPath(new URL("../../common/scripts/eval/", import.meta.url));
const environmentName = "mcp_hillclimb";
const placeholderPattern = /\$\{([A-Za-z_]\w*)(=[^}]*)?\}/g;

function resolveEvalDependency(specifier) {
    try {
        return createRequire(path.join(evalPackageDirectory, "package.json")).resolve(specifier);
    } catch {
        throw new Error(`Missing evaluation dependencies. Run 'npm ci' in ${evalPackageDirectory}.`);
    }
}

export function parseYaml(text) {
    return createRequire(import.meta.url)(resolveEvalDependency("yaml")).parse(text);
}

function vallyCli() {
    const manifestPath = resolveEvalDependency("@microsoft/vally-cli/package.json");
    const manifest = JSON.parse(fs.readFileSync(manifestPath, "utf8"));
    return path.resolve(path.dirname(manifestPath), typeof manifest.bin === "string" ? manifest.bin : manifest.bin.vally);
}

export function inspectEvaluations(root, spec, params) {
    const heldOut = spec.evaluations.heldOut ?? [];
    return [...spec.evaluations.development, ...heldOut].map(relative => {
        const text = fs.readFileSync(path.join(root, relative), "utf8");
        const missing = [...new Set([...text.matchAll(placeholderPattern)]
            .filter(([, name, fallback]) => name !== "AGENT_ENVIRONMENT" && fallback === undefined && !(name in params))
            .map(([, name]) => name))];
        if (missing.length) throw new Error(`Evaluation ${relative} needs parameter values for: ${missing.join(", ")}. Set evaluations.params or pass --param.`);
        const document = parseYaml(text);
        const stimuli = document?.stimuli ?? [];
        const names = stimuli.map(stimulus => stimulus.name);
        if (!names.length || names.some(name => typeof name !== "string" || !name) || new Set(names).size !== names.length) {
            throw new Error(`Evaluation must have uniquely named stimuli: ${relative}`);
        }
        const optedOut = stimuli.filter(stimulus => stimulus.agent_environment !== "${AGENT_ENVIRONMENT}").map(stimulus => stimulus.name);
        if (optedOut.length) {
            throw new Error(`Stimuli in ${relative} must set 'agent_environment: \${AGENT_ENVIRONMENT}' to use the MCP server under test: ${optedOut.join(", ")}`);
        }
        const promptGraders = graders => (graders ?? []).filter(grader => grader?.type === "prompt").length;
        const judgeCalls = stimuli.reduce((total, stimulus) => total + promptGraders(stimulus.graders) + promptGraders(document.graders), 0);
        return { relative, stimuli: names, judgeCalls, heldOut: heldOut.includes(relative) };
    });
}

export function vallyConfig(binary, serverName) {
    return {
        environments: {
            [environmentName]: {
                mcpServers: {
                    [serverName]: {
                        type: "stdio", command: binary, args: ["server", "start"], timeout: "2m",
                        env: {
                            AZURE_MCP_COLLECT_TELEMETRY: "false",
                            // Lets a run pin the credential, e.g. AzureCliCredential when an IDE credential is for another tenant.
                            ...(process.env.AZURE_TOKEN_CREDENTIALS && { AZURE_TOKEN_CREDENTIALS: process.env.AZURE_TOKEN_CREDENTIALS }),
                        },
                    },
                },
            },
        },
    };
}

// Accepts the "(?i)" prefix used in eval YAML, which JavaScript regular expressions do not support.
export function compilePattern(pattern) {
    const insensitive = pattern.startsWith("(?i)");
    return new RegExp(insensitive ? pattern.slice(4) : pattern, insensitive ? "i" : "");
}

const resultText = result => typeof result === "string" ? result : JSON.stringify(result ?? "");

// Failure comes from the MCP error flag or the command status, never the message text, so rewording an error
// cannot change the count.
const failedResult = result => !result || result.data?.success === false ||
    /"status"\s*:\s*[45]\d\d\b/.test(resultText(result.data?.result));

// Returns the MCP calls matching `callPattern` in trajectory order, with whether each failed and its result text.
export function matchingToolCalls(events, serverName, callPattern, errors = new Map()) {
    const pattern = compilePattern(callPattern);
    const results = new Map(events.filter(event => event.type === "tool_result").map(event => [event.data?.toolCallId, event]));
    const calls = [];
    let turns = 0, inputTokens = 0, turnsToSuccess = null, inputTokensToSuccess = null;
    for (const event of events) {
        if (event.type === "turn_start") turns++;
        if (event.type === "token_usage") inputTokens += Number(event.data?.inputTokens) || 0;
        const name = event.data?.toolName ?? "";
        const args = event.data?.arguments;
        if (event.type !== "tool_call" || event.data?.simulated || !name.startsWith(`${serverName}-`) ||
            (args && typeof args === "object" && args.learn === true) ||
            !pattern.test(`${name} ${JSON.stringify(args ?? {})}`)) continue;
        const result = results.get(event.data.toolCallId);
        const failed = failedResult(result);
        const text = result?.data?.result === undefined ? errors.get(event.data.toolCallId) ?? "" : resultText(result.data.result);
        calls.push({ name, args, failed, result: text });
        if (!failed && turnsToSuccess === null) {
            turnsToSuccess = turns;
            inputTokensToSuccess = inputTokens;
        }
    }
    return { calls, turnsToSuccess, inputTokensToSuccess };
}

// Groups a failed MCP call by why it failed. `detail` names what the agent got wrong.
export function classifyFailure(text) {
    const status = Number(text.match(/"status"\s*:\s*(\d{3})/)?.[1]);
    let match;
    if ((match = text.match(/The command '([^']+)' is not available/))) return { type: "Wrong command name", detail: match[1] };
    if ((match = text.match(/unknown arguments: ([^\r\n"(]+?)(?:\s*\(|\.\s|"|\r|\n|$)/))) return { type: "Arguments that don't exist", detail: match[1].trim() };
    if ((match = text.match(/Missing Required options: ([^\r\n]+?)(?: - |\r|\n|$)/))) return { type: "Missing required option", detail: match[1].trim() };
    if (status === 400 && /BadArgumentError|rejected the KQL query|SEM\d{4}|SYN\d{4}/.test(text)) return { type: "Query rejected by the service (400)" };
    if (status === 400) return { type: "Rejected by input validation (400)" };
    if (status === 401 || status === 403) return { type: `Authentication or authorization (${status})` };
    if (status === 404) return { type: "Not found (404)" };
    if (status === 429) return { type: "Throttled (429)" };
    if (status >= 500) return { type: `Server error (${status})` };
    if (/timed out|timeout/i.test(text)) return { type: "Timeout" };
    return { type: "Other" };
}

// A compact view of one MCP call: the tool without the server prefix, the command (namespace and consolidated modes pass
// it as an argument), the argument names the agent used, and, for a failed call, why it failed. Argument values are
// left out so the view stays short and holds no resource names or IDs.
export function describeCall(call, serverName) {
    const args = call.args && typeof call.args === "object" ? call.args : {};
    const parameters = args.parameters && typeof args.parameters === "object" ? args.parameters
        : Object.fromEntries(Object.entries(args).filter(([key]) => !["command", "intent", "learn"].includes(key)));
    return {
        tool: call.name.startsWith(`${serverName}-`) ? call.name.slice(serverName.length + 1) : call.name,
        ...(typeof args.command === "string" && { command: args.command }),
        argumentNames: Object.keys(parameters),
        failed: call.failed,
        ...(call.failed && { failure: classifyFailure(call.result), error: call.result.slice(0, 600) }),
    };
}

export function toolCallMetrics(events, serverName, callPattern, errors = new Map()) {
    const { calls, turnsToSuccess, inputTokensToSuccess } = matchingToolCalls(events, serverName, callPattern, errors);
    const failures = calls.filter(call => call.failed);
    return {
        calls: calls.length,
        failures: failures.length,
        recovered: calls.filter((call, index) => call.failed && calls[index + 1] && !calls[index + 1].failed).length,
        succeeded: turnsToSuccess !== null,
        turnsToSuccess, inputTokensToSuccess,
        samples: failures.slice(0, 3).map(call => ({ arguments: call.args, result: call.result.slice(0, 2000) })),
    };
}

// vally's trajectory omits the error text of failed tool calls; the Copilot session log beside the results keeps it at
// <run>/<eval name>/<stimulus folder>/<model>/<trial index>/events.jsonl. Best effort: returns an empty map if absent.
export function sessionToolErrors(directory, record) {
    const errors = new Map();
    const normalize = value => String(value ?? "").toLowerCase().replace(/[^a-z0-9]/g, "");
    const stimulus = normalize(record.stimulus);
    for (const run of fs.readdirSync(directory, { withFileTypes: true }).filter(entry => entry.isDirectory())) {
        const evalDirectory = path.join(directory, run.name, String(record.evalName ?? ""));
        if (!record.evalName || !fs.existsSync(evalDirectory)) continue;
        for (const folder of fs.readdirSync(evalDirectory).filter(name => normalize(name) === stimulus)) {
            const log = path.join(evalDirectory, folder, String(record.model), String(record.trialIndex), "events.jsonl");
            if (!fs.existsSync(log)) continue;
            for (const line of fs.readFileSync(log, "utf8").split(/\r?\n/).filter(Boolean)) {
                try {
                    const event = JSON.parse(line);
                    if (event.type === "tool.execution_complete" && event.data?.error?.message) {
                        errors.set(event.data.toolCallId, event.data.error.message);
                    }
                } catch { /* ignore partial lines */ }
            }
        }
    }
    return errors;
}

// LLM judges can time out or fail (for example "Timeout after 120000ms waiting for session.idle"). vally then marks the
// grade, or one of its details, with status "error"; this mirrors vally's own hasGraderError check.
export function hasGraderError(grade) {
    return Boolean(grade) && (grade.status === "error" || (grade.details ?? []).some(hasGraderError));
}

function graderErrors(grade) {
    if (!grade) return [];
    const own = grade.status === "error" ? [`${grade.name ?? "grade"}: ${grade.evidence ?? grade.metadata?.error ?? "error"}`] : [];
    return [...own, ...(grade.details ?? []).flatMap(graderErrors)];
}

// Re-grade attempts for trials whose judge errored; the agent's answer is kept and only the judge runs again.
export const judgeRetries = 2;

// vally grade writes one outcome per input record, in input order. Only a clean grade for the same stimulus replaces
// the errored one; anything else keeps the original record so it is retried or reported.
export function applyRegrades(records, indices, outputs) {
    if (outputs.length !== indices.length) return 0;
    let fixed = 0;
    indices.forEach((index, position) => {
        const output = outputs[position];
        const original = records[index];
        if (output?.status === "success" && output.gradeResult && !hasGraderError(output.gradeResult) &&
            output.trajectory?.stimulus?.name === original.trajectory?.stimulus?.name) {
            records[index] = { ...original, gradeResult: output.gradeResult, regradeAttempts: (original.regradeAttempts ?? 0) + 1 };
            fixed++;
        } else {
            records[index] = { ...original, regradeAttempts: (original.regradeAttempts ?? 0) + 1 };
        }
    });
    return fixed;
}

const readJsonl = file => fs.readFileSync(file, "utf8").split(/\r?\n/).filter(line => line.trim()).map(line => JSON.parse(line));

async function regradeJudgeErrors({ cli, records: file, task, evalSpec, judgeModel, params, workDirectory, deadline }) {
    const records = readJsonl(file);
    const errored = () => records.flatMap((record, index) =>
        record.type === "trial-result" && record.status === "success" && hasGraderError(record.gradeResult) ? [index] : []);
    if (!errored().length) return;
    fs.copyFileSync(file, path.join(task, "trials.original.jsonl"));
    for (let attempt = 1; attempt <= judgeRetries; attempt++) {
        const indices = errored();
        if (!indices.length) break;
        const input = path.join(task, `regrade-${attempt}.input.jsonl`);
        const output = path.join(task, `regrade-${attempt}.jsonl`);
        fs.writeFileSync(input, indices.map(index => JSON.stringify(records[index])).join("\n") + "\n");
        await runProcess(process.execPath, [
            cli, "grade", "--eval-spec", evalSpec, "--judge-model", judgeModel, "--output", "jsonl", "--run-dir", task,
            "--param", `AGENT_ENVIRONMENT=${environmentName}`,
            ...Object.entries(params).flatMap(([key, value]) => ["--param", `${key}=${value}`]),
        ], {
            cwd: workDirectory, deadline, log: path.join(task, `regrade-${attempt}.log`), stdin: input, stdout: output, allowFailure: true,
            env: { AZURE_MCP_COLLECT_TELEMETRY: "false", COPILOT_CLI_PATH: "" },
        });
        let outputs;
        try { outputs = readJsonl(output); } catch { outputs = []; }
        applyRegrades(records, indices, outputs);
    }
    fs.writeFileSync(file, records.map(record => JSON.stringify(record)).join("\n") + "\n");
}

// The Copilot SDK silently falls back to a default model for unknown model IDs. A fallback replaces the requested model
// for the whole session; other models alongside it are subagents (e.g. the task tool), not a substitution.
export function modelMismatch(record, model) {
    const usedModels = [...new Set((record.trajectory?.events ?? [])
        .filter(event => event.type === "token_usage" && event.data?.model).map(event => event.data.model))];
    return usedModels.length && !usedModels.includes(model)
        ? `Requested model ${model} but the agent ran on ${usedModels.join(", ")}.` : undefined;
}

export function readTrials(file, { scenario, model, stimuli, repetitions, serverName, objective }) {
    const records = fs.readFileSync(file, "utf8").split(/\r?\n/).filter(line => line.trim()).map(line => JSON.parse(line));
    const trials = records.filter(record => record.type === "trial-result");
    const expected = new Map(stimuli.map(name => [name, repetitions]));
    if (trials.length !== stimuli.length * repetitions) throw new Error(`Incomplete results for ${scenario}/${model}.`);
    return trials.map(record => {
        const stimulus = record.stimulus ?? record.trajectory?.stimulus?.name;
        const grade = record.gradeResult;
        const mismatch = modelMismatch(record, model);
        // A judge that still errors after re-grading gives no verdict, so the trial counts as an execution error
        // rather than a silent fail.
        const judgeError = record.status === "success" && hasGraderError(grade);
        const executionError = record.status === "error" || Boolean(mismatch) || judgeError;
        if (!expected.get(stimulus) || !["success", "error"].includes(record.status) ||
            (!executionError && typeof grade?.passed !== "boolean") ||
            (grade?.score !== undefined && (!Number.isFinite(grade.score) || grade.score < 0 || grade.score > 1))) {
            throw new Error(`Invalid, ungraded, skipped, or unexpected trial in ${scenario}/${model}.`);
        }
        expected.set(stimulus, expected.get(stimulus) - 1);
        // The Copilot SDK names MCP tools "<server>-<tool>", e.g. "azmcp-appconfig".
        const mcpInvoked = (record.trajectory?.events ?? []).some(event => event.type === "tool_call" &&
            !event.data?.simulated && (event.data?.toolName ?? "").startsWith(`${serverName}-`));
        // Skills available to the agent (from the runtime's skills_loaded event) and skills it invoked.
        const skills = [...new Set([
            ...(record.trajectory?.metadata?.skillsLoaded ?? []),
            ...(record.trajectory?.events ?? []).filter(event => event.type === "tool_call" && event.data?.toolName === "skill")
                .map(event => String(event.data?.arguments?.skill ?? "skill")),
        ])];
        // Shell tool calls (powershell/bash) that ran the Azure CLI or azd; these answers did not come from MCP alone.
        const cliCalls = (record.trajectory?.events ?? []).filter(event => event.type === "tool_call" &&
            !(event.data?.toolName ?? "").startsWith(`${serverName}-`) && typeof event.data?.arguments?.command === "string" &&
            /(?:^|[\s;|&(])azd?(?:\.cmd|\.exe)?(?=\s|$)/im.test(event.data.arguments.command)).length;
        const passed = !executionError && grade.passed;
        const events = record.trajectory?.events ?? [];
        const errors = sessionToolErrors(path.dirname(file), record);
        const toolFailures = objective?.toolFailures
            ? toolCallMetrics(events, serverName, objective.toolFailures.call, errors) : undefined;
        // Every MCP call in order, whatever the objective, so the improvement agent sees what each trial did and which
        // calls failed.
        const toolCalls = matchingToolCalls(events, serverName, ".", errors).calls.map(call => describeCall(call, serverName));
        return {
            scenario, model, stimulus, passed,
            score: executionError ? 0 : grade.score ?? Number(grade.passed),
            mcpInvoked, executionError, ...(judgeError && { judgeError }), skills, cliCalls, ...(toolFailures && { toolFailures }), toolCalls,
            evidence: [mismatch, record.error, judgeError && `LLM judge error after ${record.regradeAttempts ?? 0} re-grade(s): ${graderErrors(grade).join("; ")}`,
                grade?.evidence, ...(grade?.details ?? []).filter(detail => !detail.passed).map(detail => detail.evidence)]
                .filter(Boolean).join("\n").slice(0, 4000),
            answer: String(record.trajectory?.output ?? "").slice(0, 4000),
        };
    });
}

export async function evaluate({ evaluationRoot, binary, evaluations, models, judgeModel, repetitions, params, serverName, objective, directory, deadline }) {
    const cli = vallyCli();
    // vally resolves environments from the .vally.yaml nearest each eval file, so the evals run from a temp copy
    // next to a generated config. Both temp directories sit outside the repository, keeping its .vally.yaml and
    // agent instructions out of the run, and the agent's empty work directory is separate from the rubrics.
    const configRoot = fs.mkdtempSync(path.join(os.tmpdir(), "mcp-hillclimb-evals-"));
    const workDirectory = fs.mkdtempSync(path.join(os.tmpdir(), "mcp-hillclimb-work-"));
    // JSON is valid YAML, so no YAML writer is needed.
    fs.writeFileSync(path.join(configRoot, ".vally.yaml"), `${JSON.stringify(vallyConfig(binary, serverName), null, 2)}\n`);
    fs.cpSync(evaluationRoot, path.join(configRoot, "evals"), { recursive: true });
    const trials = [];
    fs.mkdirSync(directory);
    try {
        for (const [index, evaluation] of evaluations.entries()) {
            for (const [modelIndex, model] of models.entries()) {
                const task = path.join(directory, `${index}-${modelIndex}`);
                fs.mkdirSync(task);
                const records = path.join(task, "trials.jsonl");
                const args = [
                    cli, "eval", "--eval-spec", path.join(configRoot, "evals", evaluation.relative),
                    "--work-dir", workDirectory, "--output-dir", task, "--model", model, "--judge-model", judgeModel,
                    "--runs", String(repetitions), "--workers", "1", "--max-retries", "0", "--output", "jsonl",
                    "--param", `AGENT_ENVIRONMENT=${environmentName}`,
                    ...Object.entries(params).flatMap(([key, value]) => ["--param", `${key}=${value}`]),
                ];
                // vally writes JSONL records to stdout; errored trials make it exit non-zero, and readTrials scores them.
                await runProcess(process.execPath, args, {
                    cwd: workDirectory, deadline, log: path.join(task, "vally.log"), stdout: records, allowFailure: true,
                    // An inherited COPILOT_CLI_PATH can point at a Copilot CLI whose protocol differs from
                    // vally's pinned SDK; clearing it makes the SDK use its matching bundled runtime.
                    env: { AZURE_MCP_COLLECT_TELEMETRY: "false", COPILOT_CLI_PATH: "" },
                });
                await regradeJudgeErrors({
                    cli, records, task, evalSpec: path.join(configRoot, "evals", evaluation.relative), judgeModel, params, workDirectory, deadline,
                });
                trials.push(...readTrials(records, {
                    scenario: evaluation.relative, model, stimuli: evaluation.stimuli, repetitions, serverName, objective,
                }));
            }
        }
    } finally {
        fs.rmSync(workDirectory, { recursive: true, force: true });
        fs.rmSync(configRoot, { recursive: true, force: true });
    }
    return trials;
}
