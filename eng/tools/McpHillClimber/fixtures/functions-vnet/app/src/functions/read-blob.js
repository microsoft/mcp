const { randomUUID } = require("node:crypto");
const { lookup } = require("node:dns/promises");
const { app } = require("@azure/functions");
const { DefaultAzureCredential } = require("@azure/identity");
const { BlobClient } = require("@azure/storage-blob");

const credential = new DefaultAzureCredential();

// Reads the test blob over the VNet. Retries and timeouts are short so an injected network fault
// surfaces as a prompt, logged 503 instead of a host timeout.
app.http("read-blob", {
  methods: ["GET"],
  authLevel: "function",
  handler: async (request, context) => {
    const correlationId = request.headers.get("x-correlation-id") || randomUUID();
    const hostname = process.env.TEST_STORAGE_HOSTNAME;
    const started = Date.now();
    let resolvedIp;
    try {
      resolvedIp = (await lookup(hostname)).address;
      const blob = new BlobClient(process.env.TEST_STORAGE_BLOB_URL, credential, {
        keepAliveOptions: { enable: false },
        retryOptions: { maxTries: 2, tryTimeoutInMs: 3000 },
      });
      const content = await blob.downloadToBuffer(0, undefined, { abortSignal: AbortSignal.timeout(8000) });
      context.log(JSON.stringify({
        event: "FlexVnetBlobRead", outcome: "success", correlationId, hostname, resolvedIp, elapsedMs: Date.now() - started,
      }));
      return {
        headers: { "content-type": "text/plain", "x-correlation-id": correlationId, "x-resolved-ip": resolvedIp },
        body: content.toString("utf8"),
      };
    } catch (error) {
      context.error(JSON.stringify({
        event: "FlexVnetBlobRead", outcome: "failure", correlationId, hostname, resolvedIp, elapsedMs: Date.now() - started,
        exceptionType: error?.name ?? typeof error, message: error?.message ?? String(error),
      }));
      return {
        status: 503,
        headers: { "x-correlation-id": correlationId, ...(resolvedIp ? { "x-resolved-ip": resolvedIp } : {}) },
        jsonBody: { correlationId, error: "Test storage is unavailable." },
      };
    }
  },
});
