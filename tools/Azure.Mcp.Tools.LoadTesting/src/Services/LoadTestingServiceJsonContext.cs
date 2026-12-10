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
#pragma warning disable MSMCPJSON001 // Azure service requests require null-valued properties; WhenWritingNull would change their wire payloads.
#pragma warning disable MSMCPJSON002 // Keep Azure service wire options independent of MCP result serialization.
internal sealed partial class LoadTestingServiceJsonContext : JsonSerializerContext;
#pragma warning restore MSMCPJSON002
#pragma warning restore MSMCPJSON001
