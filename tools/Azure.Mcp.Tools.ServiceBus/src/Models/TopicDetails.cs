// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.ServiceBus.Models.Utilities;
using Azure.Messaging.ServiceBus.Administration;

namespace Azure.Mcp.Tools.ServiceBus.Models;

public class TopicDetails
{
    public TimeSpan DefaultMessageTimeToLive { get; set; }
    public bool EnablePartitioning { get; set; }
    public long? MaxMessageSizeInKilobytes { get; set; }
    public long MaxSizeInMegabytes { get; set; }
    public string? Name { get; set; }
    public long ScheduledMessageCount { get; set; }
    public long SizeInBytes { get; set; }
    public int SubscriptionCount { get; set; }
    [JsonPropertyName("status")]
    [JsonConverter(typeof(EntityStatusConverter))]
    public EntityStatus Status { get; set; }
}
