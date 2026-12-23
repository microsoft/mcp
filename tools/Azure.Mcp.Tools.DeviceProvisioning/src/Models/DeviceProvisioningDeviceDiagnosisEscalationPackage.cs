// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.DeviceProvisioning.Models;

public record DeviceProvisioningDeviceDiagnosisEscalationPackage(
    string ServiceName,
    string ResourceGroup,
    string Subscription,
    string RegistrationId,
    string ExpectedJourney,
    string EvidenceCompleteness,
    string Status,
    string Substatus,
    string AssignedHub,
    string? ExpectedHub,
    int? ErrorCode,
    string ErrorMessage,
    DateTimeOffset? CreatedDateTimeUtc,
    DateTimeOffset? LastUpdatedDateTimeUtc,
    List<string> ObservedCorrelationIds,
    List<string> RemainingUnknowns,
    List<string> AdditionalEvidenceToCollect);
