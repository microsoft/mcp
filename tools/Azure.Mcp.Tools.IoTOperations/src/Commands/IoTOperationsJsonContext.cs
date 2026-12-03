// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.IoTOperations.Commands.Instance;
using Azure.Mcp.Tools.IoTOperations.Models;

namespace Azure.Mcp.Tools.IoTOperations.Commands;

[JsonSerializable(typeof(InstanceGetCommand.InstanceGetCommandResult))]
[JsonSerializable(typeof(InstanceListCommand.InstanceListCommandResult))]
[JsonSerializable(typeof(IoTOperationsInstanceInfo))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class IoTOperationsJsonContext : JsonSerializerContext;
