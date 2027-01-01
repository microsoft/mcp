// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.IoTHub.Models;

public record IoTHubRegistryStatistics(
    long DisabledDeviceCount,
    long EnabledDeviceCount,
    long TotalDeviceCount);
