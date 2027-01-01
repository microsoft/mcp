// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.DeviceProvisioning.Models;

public record DeviceProvisioningOnboardingStatusRequest(
    string ServiceName,
    string ResourceGroup,
    string Subscription,
    string? Tenant,
    List<string> RegistrationIds,
    string? ExpectedHub);
