// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.DeviceProvisioning.Commands.Onboarding;
using Azure.Mcp.Tools.DeviceProvisioning.Commands.Service;
using Azure.Mcp.Tools.DeviceProvisioning.Models;

namespace Azure.Mcp.Tools.DeviceProvisioning.Commands;

[JsonSerializable(typeof(DeviceProvisioningCertificateProperties))]
[JsonSerializable(typeof(DeviceProvisioningOnboardingValidateCommand.DeviceProvisioningOnboardingValidateCommandResult))]
[JsonSerializable(typeof(DeviceProvisioningProperties))]
[JsonSerializable(typeof(DeviceProvisioningServiceDescription))]
[JsonSerializable(typeof(DeviceProvisioningServiceGetCommand.DeviceProvisioningServiceGetCommandResult))]
[JsonSerializable(typeof(LinkedIoTHubDescription))]
[JsonSerializable(typeof(List<LinkedIoTHubDescription>))]
[JsonSerializable(typeof(List<OnboardingDeviceEvidence?>))]
[JsonSerializable(typeof(List<OnboardingDeviceValidationResult>))]
[JsonSerializable(typeof(List<OnboardingValidationExecutionLimitation>))]
[JsonSerializable(typeof(List<OnboardingValidationFinding>))]
[JsonSerializable(typeof(OnboardingDeviceEvidence))]
[JsonSerializable(typeof(OnboardingDeviceManifest))]
[JsonSerializable(typeof(OnboardingDeviceValidationResult))]
[JsonSerializable(typeof(OnboardingRegistrationState))]
[JsonSerializable(typeof(OnboardingValidationExecutionLimitation))]
[JsonSerializable(typeof(OnboardingValidationFinding))]
[JsonSerializable(typeof(OnboardingValidationResult))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class DeviceProvisioningJsonContext : JsonSerializerContext
{
}
