// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

import fs from "node:fs";
import path from "node:path";
import { spawn, execFileSync } from "node:child_process";

// `npm run` starts scripts in this package's directory and records where npm was invoked in INIT_CWD.
export function invocationDirectory() {
    return process.env.INIT_CWD || process.cwd();
}

// Resolves a path argument against the directory the user ran the command from.
export function resolveArgumentPath(value) {
    return path.resolve(invocationDirectory(), value);
}

// Pass trim: false for patches: a final blank context line (" ") is part of the diff.
export function git(directory, args, { trim = true } = {}) {
    // core.longpaths lets worktrees nested under .work check out the repo's deepest files on Windows.
    const output = execFileSync("git", ["--no-pager", "-c", "core.longpaths=true", "-C", directory, ...args], {
        encoding: "utf8", stdio: ["ignore", "pipe", "pipe"], windowsHide: true,
    });
    return trim ? output.trimEnd() : output;
}

// Thrown when the user stops the run (Ctrl+C or SIGTERM), so callers can stop instead of treating it as a failed step.
export class RunInterruptedError extends Error {}

function stopTree(child) {
    if (process.platform === "win32") {
        // Stop descendants first, including agents/servers launched by a CLI shim.
        execFileSync("pwsh", ["-NoProfile", "-NonInteractive", "-CommandWithArgs", `
            function Stop-Tree([int] $ProcessId) {
                Get-CimInstance Win32_Process -Filter "ParentProcessId = $ProcessId" |
                    ForEach-Object { Stop-Tree $_.ProcessId }
                Stop-Process -Id $ProcessId -Force -ErrorAction SilentlyContinue
            }
            Stop-Tree ([int] $args[0])
        `, String(child.pid)], { stdio: "ignore", windowsHide: true });
    } else {
        try { process.kill(-child.pid, "SIGKILL"); }
        catch (error) { if (error.code !== "ESRCH") throw error; }
    }
}

export async function runProcess(command, args, { cwd, env = {}, log, stdin, stdout, deadline, allowFailure = false } = {}) {
    const remaining = deadline - Date.now();
    if (!(remaining > 0)) throw new Error("Run deadline exceeded.");
    const descriptor = fs.openSync(log, "wx");
    // Machine-readable stdout (for example JSONL) must not be interleaved with diagnostics.
    const output = stdout ? fs.openSync(stdout, "wx") : descriptor;
    const input = stdin ? fs.openSync(stdin, "r") : "ignore";
    // PowerShell passes argument data to Windows npm/copilot shims without cmd.exe interpolation.
    // Splat a variable: `@(...)` would pass every argument as one array that the shim joins into a single string.
    const shim = process.platform === "win32" && /^(npm|copilot)$/.test(command);
    const executable = shim ? "pwsh" : command;
    const arguments_ = shim
        ? ["-NoProfile", "-NonInteractive", "-CommandWithArgs",
            "$command, $rest = $args; & $command @rest; exit $LASTEXITCODE", command, ...args]
        : args;
    try {
        await new Promise((resolve, reject) => {
            const child = spawn(executable, arguments_, {
                cwd, env: { ...process.env, ...env }, stdio: [input, output, descriptor],
                windowsHide: true, detached: process.platform !== "win32",
            });
            let stopped;
            const terminate = reason => {
                stopped ??= reason;
                try { stopTree(child); }
                catch { child.kill("SIGKILL"); }
            };
            const expire = () => terminate("deadline");
            const interrupt = () => terminate("interrupted");
            const timer = setTimeout(expire, Math.min(remaining, 2_147_483_647));
            process.once("SIGINT", interrupt);
            process.once("SIGTERM", interrupt);
            const cleanup = () => {
                clearTimeout(timer);
                process.removeListener("SIGINT", interrupt);
                process.removeListener("SIGTERM", interrupt);
            };
            child.once("error", error => { cleanup(); reject(error); });
            child.once("close", code => {
                cleanup();
                if (stopped === "interrupted") reject(new RunInterruptedError(`Run interrupted. See ${log}`));
                else if (stopped) reject(new Error(`Run deadline exceeded. See ${log}`));
                else if (code !== 0 && !allowFailure) reject(new Error(`${command} exited ${code}. See ${log}`));
                else resolve();
            });
        });
    } finally {
        if (output !== descriptor) fs.closeSync(output);
        fs.closeSync(descriptor);
        if (input !== "ignore") fs.closeSync(input);
    }
}
