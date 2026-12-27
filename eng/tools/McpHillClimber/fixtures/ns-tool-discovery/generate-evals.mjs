// Generates the ns-command-names and ns-argument-names evals, plus commands.json (the command and option names
// that the graders and analyze.mjs check against), from `azmcp tools list` output.
// Regenerate after command or option renames (list every namespace the probes in probes.mjs use):
//   azmcp tools list --namespace monitor --namespace storage ... > tools-list.json
//   node eng/tools/McpHillClimber/fixtures/ns-tool-discovery/generate-evals.mjs tools-list.json eng/tools/McpHillClimber/evals
//
// Graders only see each call's arguments. Vally keeps the result text of successful calls only, and every
// call here fails (the resources are made up), so graders can't tell a router rejection from an Azure error.
// analyze.mjs reads the raw events to score that: first-call success, rejections, and stale names accepted.
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { STOP, esc, commandVariants, evals } from "./probes.mjs";

const [toolsListPath, outDir] = process.argv.slice(2);
const options = Object.fromEntries(JSON.parse(fs.readFileSync(toolsListPath, "utf8")).results
    .map(t => [t.command.replace(/ /g, "_"), (t.option ?? []).map(o => o.name.replace(/^--/, "")).sort()])
    .sort(([a], [b]) => a.localeCompare(b)));
const commandsInNamespace = ns => Object.keys(options).filter(c => c.split("_")[0] === ns);

const NOT_LEARN = '(?s)^(?!.*"learn"\\s*:\\s*true)';
const key = k => `"${esc(k)}"\\s*:`;
// Any JSON key other than the router's own (command, intent, learn, parameters) and the command's options.
const noOtherKeys = allowed =>
    `(?!.*"(?!(?:${["command", "intent", "learn", "parameters", ...allowed].map(esc).join("|")})"\\s*:)[^"]+"\\s*:)`;

function graders(s) {
    const targets = [s, ...(s.alternatives ?? [])];
    for (const t of targets) {
        const allowed = options[t.command];
        assert(allowed, `Unknown command ${t.command}`);
        for (const k of t.keys) assert(allowed.includes(k), `${t.command} has no option ${k}`);
        for (const k of s.stale ?? []) assert(!allowed.includes(k), `${t.command} stale option ${k} is a current option`);
    }
    const namespaces = [...new Set(targets.map(t => t.command.split("_")[0]))];
    const tool = `^azmcp-${namespaces.length > 1 ? `(?:${namespaces.map(esc).join("|")})` : esc(namespaces[0])}$`;
    // A target's required keys and allowed options. With alternatives, each branch also pins its own command,
    // case-insensitively without inline flags, so one command can't pass with another's arguments.
    const anyCase = re => re.replace(/[a-z]/g, c => `[${c}${c.toUpperCase()}]`);
    const argsPattern = t => (targets.length > 1 ? `(?=.*"command"\\s*:\\s*"${anyCase(commandVariants([t.command])[0])}")` : "") +
        t.keys.map(k => `(?=.*${key(k)})`).join("") + noOtherKeys(options[t.command]);
    const list = [
        { type: "completed" },
        // az/azd only: grep, view, and shell reads of a learn response saved to a file are fine.
        { type: "tool-calls", name: "no-az-cli", config: { disallowed: [{
            name: "(?i)^(bash|powershell|pwsh)$",
            pattern: '(?i)"command"\\s*:\\s*"(?:[^"\\\\]|\\\\.)*\\b(?:az|azd)(?:\\.cmd|\\.exe)?\\s',
        }] } },
        // A call the router accepts: the target command (or a formatting variant), every key the task needs,
        // and no option the command doesn't have.
        { type: "tool-calls", name: "reaches-current", config: { required: [{
            name: tool,
            args: { command: `(?i)^(?:${commandVariants(targets.map(t => t.command)).join("|")})$` },
            pattern: NOT_LEARN + (targets.length > 1 ? `(?:${targets.map(argsPattern).join("|")})` : argsPattern(s)),
        }] } },
        // One miss or learn call, then the working call: what a good error message or learn response should allow.
        { type: "tool-call-count", name: "bounded-retries", config: { max: 2, tools: [tool] } },
    ];
    // Grader names must be unique within a file and appear in the improver's feedback.
    return list.map(g => g.name ? { ...g, name: `${g.name}-${s.command.replace(/_/g, "-")}`.slice(0, 60) } : g);
}

function assert(ok, message) { if (!ok) throw new Error(message); }
// YAML emitter for the plain data used here; strings are always single-quoted.
function yaml(value, indent = "") {
    const q = s => `'${String(s).replace(/'/g, "''")}'`;
    if (Array.isArray(value)) {
        return value.map(v => {
            const body = yaml(v, indent + "  ");
            return typeof v === "object" ? `${indent}- ${body.trimStart()}` : `${indent}- ${body}`;
        }).join("\n");
    }
    if (value && typeof value === "object") {
        return Object.entries(value).map(([k, v]) => {
            if (typeof v === "string" && v.includes("\n")) {
                return `${indent}${k}: |\n${v.trimEnd().split("\n").map(l => `${indent}  ${l}`).join("\n")}`;
            }
            if (v && typeof v === "object") return `${indent}${k}:\n${yaml(v, indent + "  ")}`;
            return `${indent}${k}: ${typeof v === "string" ? q(v) : v}`;
        }).join("\n");
    }
    return typeof value === "string" ? q(value) : String(value);
}

function evalFile(name, description, stimuli) {
    const doc = {
        name, description,
        defaults: { runs: 1, timeout: "5m" },
        scoring: { threshold: 1.0 },
        stimuli: stimuli.map(s => ({
            name: s.name,
            agent_environment: "${AGENT_ENVIRONMENT}",
            prompt: `${s.prompt}\n${STOP}\n`,
            graders: graders(s),
        })),
    };
    return `# Generated by eng/tools/McpHillClimber/fixtures/ns-tool-discovery/generate-evals.mjs from \`azmcp tools list\`; regenerate instead of editing graders by hand.\n${yaml(doc)}\n`;
}

const write = (file, text) => {
    fs.mkdirSync(path.dirname(file), { recursive: true });
    fs.writeFileSync(file, text);
    console.log(`wrote ${path.relative(process.cwd(), file)}`);
};
const descriptions = {
    "ns-argument-names": "Option-name probes on namespaces whose options were renamed in 0.5.3 (the \"-name\" suffixes were removed).\n" +
        "Prompts use 0.x wording such as \"table name\" and \"account name\". Resources don't exist, so a correct call\n" +
        "ends with an Azure error. Graders require a call with the current command and option names and no unknown\n" +
        "options, at most 2 calls to the target namespace, and no az CLI. Score rejections and stale names with analyze.mjs.\n",
    "ns-command-names": "Command-discovery probes on large namespaces (sreagent, azurebackup, resiliency), namespaces that are\n" +
        "probably newer than the model (managedlustre, fileshares, storagesync), and small controls. Resources don't exist,\n" +
        "so a correct call ends with an Azure error. Graders require a call with the current command name and no unknown\n" +
        "options, at most 2 calls to the target namespace, and no az CLI. Score rejections and stale names with analyze.mjs.\n",
};
for (const e of evals) {
    const group = e.name.replace(/-(dev|heldout)$/, "");
    write(path.join(outDir, group, `${e.name.endsWith("-dev") ? "dev" : "heldout"}.eval.yaml`),
        evalFile(e.name, descriptions[group], e.stimuli));
}
const namespaces = new Set(evals.flatMap(e => e.stimuli.flatMap(s => [s, ...(s.alternatives ?? [])].map(t => t.command.split("_")[0]))));
const catalog = Object.fromEntries(Object.entries(options).filter(([c]) => namespaces.has(c.split("_")[0])));
write(path.join(path.dirname(fileURLToPath(import.meta.url)), "commands.json"), JSON.stringify(catalog, null, 2) + "\n");