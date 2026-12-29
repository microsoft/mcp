// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;

namespace Fabric.Mcp.Tools.OneLake.Models;

public sealed record TableListResult(
    string Workspace,
    string Item,
    string Namespace,
    JsonElement Tables,
    string RawResponse);
