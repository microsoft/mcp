// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.DeviceProvisioning.Models;

namespace Azure.Mcp.Tools.DeviceProvisioning.Services;

internal sealed record DeviceProvisioningDeviceDiagnosisContext(
    string ResourceGroup,
    string Subscription,
    string ExpectedJourney,
    DeviceProvisioningDeviceRetryObservations? RetryObservations,
    DeviceProvisioningExpectedEnrollmentAssessment?
        ExpectedEnrollmentAssessment);
