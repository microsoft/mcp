// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.LoadTesting.Models.LoadTest;
using Azure.Mcp.Tools.LoadTesting.Models.LoadTestRun;

namespace Azure.Mcp.Tools.LoadTesting.Services;

// Keep Azure service JSON contracts independent of the MCP result serialization policy.
[JsonSerializable(typeof(Test))]
[JsonSerializable(typeof(TestRequestPayload))]
[JsonSerializable(typeof(TestRun))]
[JsonSerializable(typeof(TestRunRequest))]
#pragma warning disable MSMCPJSON001, MSMCPJSON002 // Existing JSON contract; remove when migrated.
internal sealed partial class LoadTestingServiceJsonContext : JsonSerializerContext;
#pragma warning restore MSMCPJSON001, MSMCPJSON002
