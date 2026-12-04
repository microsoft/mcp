// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fabric.Mcp.Tools.OneLake.Models;

public sealed record TableGetResult(
    string Workspace,
    string Item,
    string Namespace,
    string Table,
    JsonElement Definition,
    string RawResponse);
