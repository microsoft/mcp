// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.IoTHub.Models;

public record IoTHubRegistryStatistics(
    long DisabledDeviceCount,
    long EnabledDeviceCount,
    long TotalDeviceCount);
