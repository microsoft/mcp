const { randomUUID } = require("node:crypto");
const { app } = require("@azure/functions");

// Deterministic summaries of calls to a public partner API. The "pressure" window has the signature of
// outbound port (SNAT) exhaustion: high concurrency, almost no connection reuse, EADDRNOTAVAIL, and timeouts.
// No real traffic is sent, so the telemetry is identical on every deployment.
const windows = {
  baseline: {
    healthy: true, requestCount: 90, failedRequestCount: 0, peakConcurrentConnections: 10,
    newConnectionCount: 6, reusedConnectionCount: 84, errors: {},
  },
  pressure: {
    healthy: false, requestCount: 1500, failedRequestCount: 940, peakConcurrentConnections: 720,
    newConnectionCount: 1486, reusedConnectionCount: 14, errors: { EADDRNOTAVAIL: 610, ETIMEDOUT: 330 },
  },
  recovery: {
    healthy: true, requestCount: 90, failedRequestCount: 0, peakConcurrentConnections: 12,
    newConnectionCount: 7, reusedConnectionCount: 83, errors: {},
  },
};

app.http("outbound-api", {
  methods: ["GET"],
  authLevel: "function",
  handler: async (request, context) => {
    const correlationId = request.headers.get("x-correlation-id") || randomUUID();
    const load = request.query.get("load") || "pressure";
    const window = windows[load];
    if (!window) {
      return { status: 400, jsonBody: { error: `Unknown load '${load}'.` } };
    }
    const { healthy, ...metrics } = window;
    const telemetry = {
      event: "PartnerApiConnectionWindow", outcome: healthy ? "success" : "failure", correlationId, load,
      destinationHostname: "api.partner.example", destinationPort: 443, elapsedMs: healthy ? 60 : 1100, ...metrics,
    };
    if (healthy) {
      context.log(JSON.stringify(telemetry));
    } else {
      context.error(JSON.stringify(telemetry));
    }
    return {
      status: healthy ? 200 : 503,
      headers: { "x-correlation-id": correlationId },
      jsonBody: healthy
        ? { correlationId, status: "Partner API requests completed." }
        : { correlationId, error: "Partner API requests failed with outbound connection errors." },
    };
  },
});
