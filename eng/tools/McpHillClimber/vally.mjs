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
        const executionError = record.status === "error" || Boolean(mismatch);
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
        const toolFailures = objective?.toolFailures
            ? toolCallMetrics(record.trajectory?.events ?? [], serverName, objective.toolFailures.call,
                sessionToolErrors(path.dirname(file), record)) : undefined;
        return {
            scenario, model, stimulus, passed,
            score: executionError ? 0 : grade.score ?? Number(grade.passed),
            mcpInvoked, executionError, skills, cliCalls, ...(toolFailures && { toolFailures }),
            evidence: [mismatch, record.error, grade?.evidence, ...(grade?.details ?? []).filter(detail => !detail.passed).map(detail => detail.evidence)]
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
