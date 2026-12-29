// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;

namespace Microsoft.Mcp.Core.Models;

internal sealed record ProtectedContinuationPayload(DateTimeOffset ExpiresOn, JsonElement State);
