// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.DeviceProvisioning.Models;

public record OnboardingDeviceStatusResult(
    string RegistrationId,
    string Status,
    string AssignedHub,
    string DeviceId,
    string Substatus,
    int? ErrorCode,
    string ErrorMessage,
    DateTimeOffset? CreatedDateTimeUtc,
    DateTimeOffset? LastUpdatedDateTimeUtc,
    bool? ExpectedHubMatch,
    string RecommendedAction,
    string? Limitation = null,
    string? LimitationReason = null);
