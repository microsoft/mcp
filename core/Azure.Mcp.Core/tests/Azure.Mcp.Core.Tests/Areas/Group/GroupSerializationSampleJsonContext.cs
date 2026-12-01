// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Core.Tests.Areas.Group;

[JsonSerializable(typeof(GroupSerializationSample))]
internal partial class GroupSerializationSampleJsonContext : JsonSerializerContext;
