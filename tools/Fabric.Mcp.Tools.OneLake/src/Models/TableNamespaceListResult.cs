// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;

namespace Fabric.Mcp.Tools.OneLake.Models;

public sealed record TableNamespaceListResult(
    string Workspace,
    string Item,
    JsonElement Namespaces,
    string RawResponse);
