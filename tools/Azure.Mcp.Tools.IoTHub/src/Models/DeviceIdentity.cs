// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.IoTHub.Models;

public record DeviceIdentity(
    string DeviceId,
    string? GenerationId,
    string? Etag,
    string? ConnectionState,
    string? Status,
    string? StatusReason,
    string? ConnectionStateUpdatedTime,
    string? StatusUpdatedTime,
    string? LastActivityTime,
    int? CloudToDeviceMessageCount,
    DeviceAuthentication? Authentication,
    DeviceCapabilities? Capabilities);
