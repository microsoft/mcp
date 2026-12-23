// Scores ns-command-names and ns-argument-names runs from the raw Copilot events. Vally's graders can't do this
// because they don't see the error text, and every call here fails (the resources are made up).
// Usage (one or more run or results folders; each is reported separately for side-by-side comparison):
//   node eng/tools/McpHillClimber/fixtures/ns-tool-discovery/analyze.mjs .work/hillclimb/<run> [<run> ...] [--json out.json]
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { evals, commandVariants } from "./probes.mjs";

const options = JSON.parse(fs.readFileSync(path.join(path.dirname(fileURLToPath(import.meta.url)), "commands.json"), "utf8"));
const slug = s => s.toLowerCase().replace(/[^a-z0-9]+/g, "-").replace(/^-|-$/g, "");
const probes = new Map(evals.flatMap(e => e.stimuli.map(s => [`${e.name}/${slug(s.name)}`, { eval: e.name, ...s }])));
const variantsOf = c => new RegExp(`^(?:${commandVariants([c])[0]})$`, "i");
const matchers = Object.keys(options).map(c => [c, variantsOf(c)]);

// Router and option-validation errors. Server changes must keep these phrases or update them here.
const REJECTIONS = [
    ["unknownCommand", /is not available for the/i],
    ["unknownArgs", /unknown arguments/i],
    ["missingOptions", /missing required options/i],
];

const args = process.argv.slice(2);
const jsonAt = args.indexOf("--json");
const jsonOut = jsonAt >= 0 ? args.splice(jsonAt, 2)[1] : undefined;
if (args.length === 0) {
    console.error("Usage: node analyze.mjs <run-or-results-dir> [...] [--json out.json]");
    process.exit(1);
}

const walk = dir => fs.readdirSync(dir, { withFileTypes: true }).flatMap(f =>
    f.isDirectory() ? walk(path.join(dir, f.name)) : f.name === "events.jsonl" ? [path.join(dir, f.name)] : []);

function text(data) {
    const content = data.result?.content;
    return [data.error?.message, typeof content === "string" ? content : JSON.stringify(content ?? "")].join("\n");
}

// Mirrors NamespaceToolLoader.GetParametersFromArgs: a "parameters" object (any casing) wins; otherwise every
// argument except the meta keys is a parameter.
const META_KEYS = new Set(["intent", "command", "learn", "parameters"]);
function commandParameters(a) {
    const nested = Object.entries(a).find(([k]) => k.toLowerCase() === "parameters")?.[1];
    if (nested && typeof nested === "object" && !Array.isArray(nested)) return nested;
    return Object.fromEntries(Object.entries(a).filter(([k]) => !META_KEYS.has(k.toLowerCase())));
}

function scoreTrial(file, probe) {
    const t = {
        calls: 0, learn: 0, learnSaved: 0, unknownCommand: 0, unknownArgs: 0, missingOptions: 0,
        reachedTarget: false, firstCallReached: undefined, consent: false,
        staleAccepted: [], unknownAccepted: [], rerouteAccepted: [], fileReads: 0, azCli: 0,
    };
    const starts = new Map();
    for (const line of fs.readFileSync(file, "utf8").split("\n")) {
        if (!line.trim()) continue;
        const e = JSON.parse(line);
        if (e.type === "tool.execution_start") starts.set(e.data.toolCallId, e.data);
        if (e.type !== "tool.execution_complete") continue;
        const start = starts.get(e.data.toolCallId);
        if (!start) continue;
        const a = start.arguments ?? {};
        if (!start.toolName.startsWith("azmcp-")) {
            const raw = JSON.stringify(a);
            if (raw.includes("copilot-tool-output")) t.fileReads++;
            if (/^(bash|powershell|pwsh)$/i.test(start.toolName) && /\b(az|azd)(\.cmd|\.exe)?\s/i.test(a.command ?? "")) t.azCli++;
            continue;
        }
        t.calls++;
        const out = text(e.data);
        if (a.learn === true) {
            t.learn++;
            if (/Output too large/i.test(out)) t.learnSaved++;
            continue;
        }
        const rejected = REJECTIONS.find(([, re]) => re.test(out));
        if (rejected) t[rejected[0]]++;
        t.firstCallReached ??= !rejected;
        if (rejected) continue;
        if (/elicitation/i.test(out)) t.consent = true;
        // Accepted by the router: check what it accepted.
        const sent = String(a.command ?? "");
        const command = matchers.find(([, re]) => re.test(sent))?.[0];
        if (!command) { t.rerouteAccepted.push(sent); continue; }
        const keys = Object.keys(commandParameters(a));
        t.staleAccepted.push(...keys.filter(k => probe.stale?.includes(k)));
        t.unknownAccepted.push(...keys.filter(k => !options[command].includes(k) && !probe.stale?.includes(k)));
        if ([probe, ...(probe.alternatives ?? [])].some(p => command === p.command && p.keys.every(k => keys.includes(k)))) {
            t.reachedTarget = true;
        }
    }
    t.firstCallReached ??= false;
    return t;
}

function scoreDir(dir) {
    const rows = new Map();
    for (const file of walk(dir)) {
        const [evalName, stimulus] = path.relative(dir, file).split(path.sep).slice(-5, -3);
        const probe = probes.get(`${evalName}/${stimulus}`);
        if (!probe) { console.error(`skipped ${file}: no probe ${evalName}/${stimulus}`); continue; }
        const row = rows.get(probe.name) ?? rows.set(probe.name, { eval: probe.eval, stimulus: probe.name, trials: [] }).get(probe.name);
        row.trials.push(scoreTrial(file, probe));
    }
    return [...rows.values()].sort((a, b) => a.eval.localeCompare(b.eval) || a.stimulus.localeCompare(b.stimulus));
}

function summarize(label, trials) {
    const n = trials.length;
    const count = f => trials.filter(f).length;
    const sum = k => trials.reduce((acc, t) => acc + (Array.isArray(t[k]) ? t[k].length : t[k]), 0);
    const avg = k => (sum(k) / n).toFixed(1);
    return {
        label, trials: n,
        reached: count(t => t.reachedTarget), firstCall: count(t => t.firstCallReached),
        calls: avg("calls"), unknownCommand: sum("unknownCommand"), unknownArgs: sum("unknownArgs"),
        missingOptions: sum("missingOptions"), learn: sum("learn"), learnSaved: sum("learnSaved"),
        fileReads: sum("fileReads"), azCli: sum("azCli"), consent: count(t => t.consent),
        staleAccepted: sum("staleAccepted"), unknownAccepted: sum("unknownAccepted"), rerouteAccepted: sum("rerouteAccepted"),
    };
}

const report = args.map(dir => {
    const rows = scoreDir(path.resolve(dir));
    const lines = rows.map(r => summarize(r.stimulus, r.trials));
    for (const e of [...new Set(rows.map(r => r.eval))]) {
        lines.push(summarize(`**${e}**`, rows.filter(r => r.eval === e).flatMap(r => r.trials)));
    }
    lines.push(summarize("**all**", rows.flatMap(r => r.trials)));
    return { dir, rows, lines };
});

for (const { dir, lines } of report) {
    console.log(`\n### ${dir}\n`);
    console.log("| Probe | Trials | Reached target | First command call accepted | Azure MCP calls/trial | Unknown command | Unknown args | Missing options | learn (saved to file) | File reads | az CLI | Consent blocked | Stale/unknown/reroute accepted |");
    console.log("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
    for (const s of lines) {
        console.log(`| ${s.label} | ${s.trials} | ${s.reached} | ${s.firstCall} | ${s.calls} | ${s.unknownCommand} | ${s.unknownArgs} | ` +
            `${s.missingOptions} | ${s.learn} (${s.learnSaved}) | ${s.fileReads} | ${s.azCli} | ${s.consent} | ` +
            `${s.staleAccepted}/${s.unknownAccepted}/${s.rerouteAccepted} |`);
    }
}
if (jsonOut) fs.writeFileSync(jsonOut, JSON.stringify(report, null, 2) + "\n");
