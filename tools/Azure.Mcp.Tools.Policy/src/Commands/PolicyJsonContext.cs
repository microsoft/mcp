// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.Policy.Commands.Assignment;
using Azure.Mcp.Tools.Policy.Models;

namespace Azure.Mcp.Tools.Policy.Commands;

[JsonSerializable(typeof(Dictionary<string, UserAssignedIdentityDetails>))]
[JsonSerializable(typeof(List<PolicyAssignment>))]
[JsonSerializable(typeof(ManagedIdentityInfo))]
[JsonSerializable(typeof(PolicyAssignment))]
[JsonSerializable(typeof(PolicyAssignmentListCommand.PolicyAssignmentListCommandResult))]
[JsonSerializable(typeof(PolicyDefinition))]
[JsonSerializable(typeof(UserAssignedIdentityDetails))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
public partial class PolicyJsonContext : JsonSerializerContext;
