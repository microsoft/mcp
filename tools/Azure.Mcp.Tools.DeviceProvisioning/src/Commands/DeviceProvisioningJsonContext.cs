// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.DeviceProvisioning.Commands.Device;
using Azure.Mcp.Tools.DeviceProvisioning.Commands.Onboarding;
using Azure.Mcp.Tools.DeviceProvisioning.Commands.Service;
using Azure.Mcp.Tools.DeviceProvisioning.Models;

namespace Azure.Mcp.Tools.DeviceProvisioning.Commands;

[JsonSerializable(typeof(DeviceProvisioningCertificateProperties))]
[JsonSerializable(typeof(DeviceProvisioningDeviceDiagnoseCommand.DeviceProvisioningDeviceDiagnoseCommandResult))]
[JsonSerializable(typeof(DeviceProvisioningDeviceDiagnosisEscalationPackage))]
[JsonSerializable(typeof(DeviceProvisioningDeviceDiagnosisFinding))]
[JsonSerializable(typeof(DeviceProvisioningDeviceDiagnosisResult))]
[JsonSerializable(typeof(DeviceProvisioningDeviceRetryObservations))]
[JsonSerializable(typeof(DeviceProvisioningExpectedEnrollmentAssessment))]
[JsonSerializable(typeof(DeviceProvisioningOnboardingStatusCommand.DeviceProvisioningOnboardingStatusCommandResult))]
[JsonSerializable(typeof(DeviceProvisioningOnboardingValidateCommand.DeviceProvisioningOnboardingValidateCommandResult))]
[JsonSerializable(typeof(DeviceProvisioningProperties))]
[JsonSerializable(typeof(DeviceProvisioningServiceDescription))]
[JsonSerializable(typeof(DeviceProvisioningServiceGetCommand.DeviceProvisioningServiceGetCommandResult))]
[JsonSerializable(typeof(LinkedIoTHubDescription))]
[JsonSerializable(typeof(List<DeviceProvisioningDeviceDiagnosisFinding>))]
[JsonSerializable(typeof(List<LinkedIoTHubDescription>))]
[JsonSerializable(typeof(List<OnboardingDeviceEvidence?>))]
[JsonSerializable(typeof(List<OnboardingDeviceStatusResult>))]
[JsonSerializable(typeof(List<OnboardingDeviceValidationResult>))]
[JsonSerializable(typeof(List<OnboardingHubDistribution>))]
[JsonSerializable(typeof(List<OnboardingValidationExecutionLimitation>))]
[JsonSerializable(typeof(List<OnboardingValidationFinding>))]
[JsonSerializable(typeof(OnboardingDeviceEvidence))]
[JsonSerializable(typeof(OnboardingDeviceManifest))]
[JsonSerializable(typeof(OnboardingDeviceStatusResult))]
[JsonSerializable(typeof(OnboardingDeviceValidationResult))]
[JsonSerializable(typeof(OnboardingHubDistribution))]
[JsonSerializable(typeof(OnboardingRegistrationState))]
[JsonSerializable(typeof(OnboardingStatusResult))]
[JsonSerializable(typeof(OnboardingValidationExecutionLimitation))]
[JsonSerializable(typeof(OnboardingValidationFinding))]
[JsonSerializable(typeof(OnboardingValidationResult))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class DeviceProvisioningJsonContext : JsonSerializerContext
{
}
