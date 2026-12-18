// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.IoTHub.Models;

public record DeviceListResult(
    List<DeviceIdentity> Devices,
    bool Truncated);
