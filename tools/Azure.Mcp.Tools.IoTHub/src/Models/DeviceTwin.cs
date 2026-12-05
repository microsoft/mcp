// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.IoTHub.Models;

public record DeviceTwin(
    string DeviceId,
    string? Etag,
    string? DeviceEtag,
    string? Status,
    string? StatusUpdateTime,
    string? ConnectionState,
    string? LastActivityTime,
    int? CloudToDeviceMessageCount,
    string? AuthenticationType,
    long? Version,
    TwinProperties? Properties,
    DeviceCapabilities? Capabilities,
    JsonElement? Tags);
