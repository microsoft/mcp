// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.DeviceProvisioning.Models;

public record DeviceProvisioningDeviceRetryObservations(
    int? ObservedAttemptCount,
    DateTimeOffset? FirstObservedAttemptUtc,
    DateTimeOffset? LastObservedAttemptUtc,
    string ObservedDeviceError);
