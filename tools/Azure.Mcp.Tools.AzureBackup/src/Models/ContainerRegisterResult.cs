// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.AzureBackup.Models;

public sealed record ContainerRegisterResult(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] RegisteredContainerInfo Container,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool AlreadyRegistered,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] string Message);
