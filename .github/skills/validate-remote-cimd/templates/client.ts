// Minimal MCP client that signs in with a Microsoft Entra Client ID Metadata Document (CIMD)
// and calls a remote Azure MCP Server over Streamable HTTP.
import http from "node:http";
import { exec } from "node:child_process";
import { Client } from "@modelcontextprotocol/sdk/client/index.js";
import { StreamableHTTPClientTransport } from "@modelcontextprotocol/sdk/client/streamableHttp.js";
import { UnauthorizedError, type OAuthClientProvider } from "@modelcontextprotocol/sdk/client/auth.js";
import type { OAuthClientInformationMixed, OAuthClientMetadata, OAuthTokens } from "@modelcontextprotocol/sdk/shared/auth.js";

function requireEnv(name: string): string {
  const value = process.env[name];
  if (!value) throw new Error(`Set the ${name} environment variable.`);
  return value;
}

const SERVER_URL = requireEnv("MCP_SERVER_URL"); // https://<app-fqdn>/mcp
const CIMD_URL = requireEnv("CIMD_URL");         // https://gist.githubusercontent.com/<user>/<gist-id>/raw/client.json
const REDIRECT_URL = process.env.REDIRECT_URL ?? "http://localhost:8090/callback"; // identical to client.json
const redirect = new URL(REDIRECT_URL);

class CimdProvider implements OAuthClientProvider {
  // The SDK sends this URL as client_id when the authorization server advertises
  // client_id_metadata_document_supported; otherwise it falls back to dynamic registration.
  clientMetadataUrl = CIMD_URL;
  private info?: OAuthClientInformationMixed;
  private savedTokens?: OAuthTokens;
  private verifier = "";
  get redirectUrl() { return REDIRECT_URL; }
  get clientMetadata(): OAuthClientMetadata {
    return {
      client_name: "Azure MCP CIMD test client",
      redirect_uris: [REDIRECT_URL],
      grant_types: ["authorization_code", "refresh_token"],
      response_types: ["code"],
      token_endpoint_auth_method: "none",
    };
  }
  clientInformation() { return this.info; }
  saveClientInformation(i: OAuthClientInformationMixed) { this.info = i; }
  tokens() { return this.savedTokens; }
  saveTokens(t: OAuthTokens) { this.savedTokens = t; }
  saveCodeVerifier(v: string) { this.verifier = v; }
  codeVerifier() { return this.verifier; }
  redirectToAuthorization(url: URL) {
    console.log(`\nAuthorize URL:\n${url.href}\n`);
    const cmd = process.platform === "win32" ? `start "" "${url.href}"`
      : process.platform === "darwin" ? `open "${url.href}"` : `xdg-open "${url.href}"`;
    exec(cmd);
  }
}

function waitForCode(): Promise<string> {
  return new Promise((resolve, reject) => {
    const srv = http.createServer((req, res) => {
      const u = new URL(req.url ?? "/", REDIRECT_URL);
      if (u.pathname !== redirect.pathname) { res.writeHead(404).end(); return; }
      const code = u.searchParams.get("code");
      const err = `${u.searchParams.get("error")}: ${u.searchParams.get("error_description")}`;
      res.setHeader("Content-Type", "text/plain; charset=utf-8");
      res.end(code ? "Signed in. You can close this tab." : "Sign-in failed. You can close this tab and check the client logs.");
      srv.close();
      code ? resolve(code) : reject(new Error(err));
    }).listen(Number(redirect.port));
  });
}

const provider = new CimdProvider();
const codePromise = waitForCode();
const client = new Client({ name: "cimd-test-client", version: "0.1.0" });
let transport = new StreamableHTTPClientTransport(new URL(SERVER_URL), { authProvider: provider });
try {
  await client.connect(transport);
} catch (e) {
  if (!(e instanceof UnauthorizedError)) throw e;
  await transport.finishAuth(await codePromise);
  transport = new StreamableHTTPClientTransport(new URL(SERVER_URL), { authProvider: provider });
  await client.connect(transport);
}

const at = provider.tokens()!.access_token;
const c = JSON.parse(Buffer.from(at.split(".")[1], "base64url").toString());
console.log("token:", { aud: c.aud, scp: c.scp, ver: c.ver, iss: c.iss, azp: c.azp });

const { tools } = await client.listTools();
console.log("tools:", tools.map(t => t.name));
if (process.env.TOOL) {
  const tool = tools.find(t => t.name === process.env.TOOL);
  if (!tool) throw new Error(`Tool '${process.env.TOOL}' was not returned by tools/list.`);
  console.log("input schema:", JSON.stringify(tool.inputSchema));
  const result = await client.callTool({ name: tool.name, arguments: JSON.parse(process.env.TOOL_ARGS ?? "{}") });
  console.log(JSON.stringify(result, null, 2));
}
await client.close();
process.exit(0);
