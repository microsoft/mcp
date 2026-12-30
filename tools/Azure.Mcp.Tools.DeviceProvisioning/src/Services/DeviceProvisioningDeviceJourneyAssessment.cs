// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.DeviceProvisioning.Services;

internal enum DeviceProvisioningDeviceJourneyConsistency
{
    NotEvaluated,
    Consistent,
    Conflict,
    Unverified
}

internal sealed record DeviceProvisioningDeviceJourneyAssessment(
    string ExpectedJourney,
    string RegistrationStatus,
    DeviceProvisioningDeviceJourneyConsistency Consistency);
