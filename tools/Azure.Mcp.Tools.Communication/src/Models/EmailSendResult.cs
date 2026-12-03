// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Communication.Models;

/// <summary>
/// Represents the result of an email send operation.
/// </summary>
public class EmailSendResult
{
    /// <summary>
    /// The ID of the email message.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string MessageId { get; set; } = string.Empty;

    /// <summary>
    /// The status of the email send operation.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string Status { get; set; } = string.Empty;
}
