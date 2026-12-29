const { app } = require("@azure/functions");

app.http("health", {
  methods: ["GET"],
  authLevel: "function",
  handler: async () => ({ jsonBody: { status: "healthy", timestamp: new Date().toISOString() } }),
});
