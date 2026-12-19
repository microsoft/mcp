// Reports whether the trials actually exercised the code a candidate patch changed. A change no trial called cannot have
// earned the candidate's score, so it is a guess that happened to ride along with the parts that helped.

const normalize = text => String(text ?? "").toLowerCase().replace(/[^a-z0-9]/g, "");

// The repository-relative files a Git patch changes.
export const patchFiles = text => [...text.matchAll(/^diff --git a\/(\S+)/gm)].map(match => match[1]);

// Maps a changed file to the toolset and, when the file is a command or options class, the command it implements.
// Test, documentation and changelog files are not runtime code and are skipped; files outside a toolset are left
// unmapped. The command match is best effort: it relies on the {Resource}{Operation}Command naming convention.
export function changeTarget(file) {
    const toolset = file.match(/^tools\/Azure\.Mcp\.Tools\.([^/]+)\//)?.[1];
    if (/\/tests?\//i.test(file) || /\.md$/i.test(file) || file.includes("changelog-entries/")) return undefined;
    if (!toolset) return { label: "Code outside a toolset", file };
    const name = file.match(/\/(Commands|Options)\/(?:.*\/)?([^/]+?)(?:Command|Options)\.cs$/);
    const directory = file.match(/\/(?:Commands|Options)\/([^/]+)\/[^/]+$/)?.[1];
    const key = normalize(toolset);
    if (!name || /^Base/.test(name[2]) || normalize(name[2]) === key) return { label: `${toolset} toolset (shared code)`, toolset: key, file };
    let command = normalize(name[2]);
    if (directory && !command.includes(normalize(directory))) command = normalize(directory) + command;
    return { label: `${toolset} ${name[2]}`, toolset: key, command, file };
}

const callToolset = call => normalize(call.tool.split(/[_-]/)[0]);
// A call rejected for a wrong command name never reached any command's code, so it does not count as using it.
const callMatches = (target, call) => target.toolset !== undefined && call.failure?.type !== "Wrong command name" &&
    callToolset(call) === target.toolset && (!target.command || normalize(`${call.tool} ${call.command ?? ""}`).endsWith(target.command));

// For each toolset or command the patch changed: how many trials called it, how many of those calls failed, and the pass
// rate of trials that called it against trials that did not. Trials need `passed` and `toolCalls` from readTrials.
export function changeUsage(files, trials) {
    const targets = new Map();
    for (const target of files.map(changeTarget).filter(Boolean)) {
        const existing = targets.get(target.label);
        if (existing) existing.files.push(target.file);
        else targets.set(target.label, { ...target, files: [target.file] });
    }
    return [...targets.values()].map(({ file, ...target }) => {
        const callers = [], others = [];
        let calls = 0, failed = 0;
        for (const trial of trials) {
            const matching = target.toolset === undefined ? [] : (trial.toolCalls ?? []).filter(call => callMatches(target, call));
            calls += matching.length;
            failed += matching.filter(call => call.failed).length;
            (matching.length ? callers : others).push(trial);
        }
        const rate = group => group.length ? group.filter(trial => trial.passed).length / group.length : undefined;
        return { ...target, mapped: target.toolset !== undefined, trials: callers.length, calls, failed,
            passRateCalling: rate(callers), passRateOther: rate(others), total: trials.length };
    });
}

const percent = value => value === undefined ? "-" : `${(value * 100).toFixed(1)}%`;

// Renders changeUsage as a Markdown table plus a line naming the changes no trial exercised.
export function usageTable(usage) {
    if (!usage.length) return "The patch changed no runtime code.";
    const rows = usage.map(item => [item.label, item.files.length,
        item.mapped ? `${item.trials} of ${item.total}` : "not measured", item.mapped ? item.calls : "-", item.mapped ? item.failed : "-",
        item.mapped ? percent(item.passRateCalling) : "-", item.mapped ? percent(item.passRateOther) : "-"]);
    const lines = ["| Changed code | Files | Trials that called it | Calls | Failed calls | Pass rate (called) | Pass rate (didn't call) |",
        "| --- | --- | --- | --- | --- | --- | --- |", ...rows.map(row => `| ${row.join(" | ")} |`)];
    const unused = usage.filter(item => item.mapped && !item.trials);
    if (unused.length) lines.push("", `No trial called: ${unused.map(item => `\`${item.label}\``).join(", ")}. These changes could not have affected the score.`);
    return lines.join("\n");
}
