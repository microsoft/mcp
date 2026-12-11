import assert from "node:assert/strict";
import test from "node:test";
import { classifyFailure, sanitize } from "./summarize.mjs";

test("classifyFailure groups MCP and service errors", () => {
    assert.deepEqual(classifyFailure("The command 'log query' is not available for the 'monitor' tool"),
        { type: "Wrong command name", detail: "log query" });
    assert.deepEqual(classifyFailure("Request rejected due to unknown arguments: resource-group, table-name"),
        { type: "Arguments that don't exist", detail: "resource-group, table-name" });
    assert.deepEqual(classifyFailure("Missing Required options: --table - Review the tool description"),
        { type: "Missing required option", detail: "--table" });
    assert.equal(classifyFailure('{"status":400,"message":"Log Analytics rejected the KQL query"}').type, "Query rejected by the service (400)");
    assert.equal(classifyFailure('{"status":400,"message":"Suspicious boolean tautology pattern"}').type, "Rejected by input validation (400)");
    assert.equal(classifyFailure('{"status":403}').type, "Authentication or authorization (403)");
    assert.equal(classifyFailure('{"status":503}').type, "Server error (503)");
    assert.equal(classifyFailure("The operation timed out").type, "Timeout");
});

test("sanitize removes local paths, redacted values and optionally GUIDs", () => {
    const text = String.raw`See C:\runs\abc\iteration-2\tests.log in C:/repo/tools; rg prefix_rg-lab; sub 11111111-2222-3333-4444-555555555555`;
    const options = { runDirectory: String.raw`C:\runs\abc`, repo: String.raw`C:\repo`, redact: ["prefix_rg-lab"] };
    assert.equal(sanitize(text, options), String.raw`See <run>\iteration-2\tests.log in <repo>/tools; rg <redacted>; sub <guid>`);
    assert.match(sanitize(text, { ...options, replaceIds: false }), /11111111-2222-3333-4444-555555555555/);
});
