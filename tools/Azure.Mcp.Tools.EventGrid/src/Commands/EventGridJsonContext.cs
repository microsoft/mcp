// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;
using Azure.Mcp.Tools.EventGrid.Commands.Events;
using Azure.Mcp.Tools.EventGrid.Commands.Subscription;
using Azure.Mcp.Tools.EventGrid.Commands.Topic;
using Azure.Mcp.Tools.EventGrid.Models;

namespace Azure.Mcp.Tools.EventGrid.Commands;

// JsonSerializable attributes for all types used in EventGrid command responses and event serialization
[JsonSerializable(typeof(CloudEvent))]
[JsonSerializable(typeof(CustomEvent))]
[JsonSerializable(typeof(EventGridEventInput))]
[JsonSerializable(typeof(EventGridEventSchema))]
[JsonSerializable(typeof(EventGridPublishCommand.EventGridPublishCommandResult))]
[JsonSerializable(typeof(EventGridSubscriptionInfo))]
[JsonSerializable(typeof(EventGridTopicInfo))] // For individual event serialization to EventGrid
[JsonSerializable(typeof(EventPublishResult))] // For CloudEvent schema input deserialization
[JsonSerializable(typeof(SubscriptionListCommand.SubscriptionListCommandResult))] // For EventGrid schema input deserialization
[JsonSerializable(typeof(TopicListCommand.TopicListCommandResult))] // For custom event schema input deserialization
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class EventGridJsonContext : JsonSerializerContext;
