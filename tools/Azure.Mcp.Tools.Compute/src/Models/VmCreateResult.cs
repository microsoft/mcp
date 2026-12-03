// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Compute.Models;

public sealed record VmCreateResult(
    [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string Name,
    [property: JsonPropertyName("id"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Id,
    [property: JsonPropertyName("location"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Location,
    [property: JsonPropertyName("vmSize"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? VmSize,
    [property: JsonPropertyName("provisioningState"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? ProvisioningState,
    [property: JsonPropertyName("osType"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? OsType,
    [property: JsonPropertyName("publicIpAddress"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? PublicIpAddress,
    [property: JsonPropertyName("privateIpAddress"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? PrivateIpAddress,
    [property: JsonPropertyName("zones"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyList<string>? Zones,
    [property: JsonPropertyName("tags"), JsonIgnore(Condition = JsonIgnoreCondition.Never)] IReadOnlyDictionary<string, string>? Tags);

/// <summary>
/// Requirements for Windows VMs:
/// - Computer name cannot be more than 15 characters long
/// - Computer name cannot be entirely numeric
/// - Computer name cannot contain the following characters: ` ~ ! @ # $ % ^ &amp; * ( ) = + _ [ ] { } \ | ; : . ' " , &lt; &gt; / ?
/// </summary>
public static class VmRequirements
{
    public const string WindowsComputerName = "Windows computer name cannot be more than 15 characters long, be entirely numeric, or contain special characters (` ~ ! @ # $ % ^ & * ( ) = + _ [ ] { } \\ | ; : . ' \" , < > / ?).";
}
