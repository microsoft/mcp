// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.LoadTesting.Commands.LoadTest;
using Azure.Mcp.Tools.LoadTesting.Commands.LoadTestResource;
using Azure.Mcp.Tools.LoadTesting.Commands.LoadTestRun;

namespace Azure.Mcp.Tools.LoadTesting.Tests;

// Mirrors the pre-migration LoadTestJsonContext (no generation options) to verify result output is unchanged.
[JsonSerializable(typeof(TestCreateCommand.TestCreateCommandResult))]
[JsonSerializable(typeof(TestGetCommand.TestGetCommandResult))]
[JsonSerializable(typeof(TestResourceCreateCommand.TestResourceCreateCommandResult))]
[JsonSerializable(typeof(TestResourceListCommand.TestResourceListCommandResult))]
[JsonSerializable(typeof(TestRunCreateOrUpdateCommand.TestRunCreateOrUpdateCommandResult))]
[JsonSerializable(typeof(TestRunGetCommand.TestRunGetCommandResult))]
internal sealed partial class LegacyLoadTestJsonContext : JsonSerializerContext;
