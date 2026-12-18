// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Microsoft.Mcp.Core.Areas.Server.Commands;

[JsonSerializable(typeof(ServerInfoCommand.ServiceInfoCommandResult))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
#pragma warning disable MSMCPJSON001, MSMCPJSON002 // This separate context preserves its existing null-handling contract.
internal partial class ServerInfoJsonContext : JsonSerializerContext;
#pragma warning restore MSMCPJSON001, MSMCPJSON002
