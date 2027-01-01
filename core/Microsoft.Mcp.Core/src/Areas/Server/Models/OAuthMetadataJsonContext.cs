// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Microsoft.Mcp.Core.Areas.Server.Models;

/// <summary>
/// JSON serializer context for AOT-safe serialization.
/// </summary>
[JsonSerializable(typeof(OAuthProtectedResourceMetadata))]
#pragma warning disable MSMCPJSON001, MSMCPJSON002 // OAuth metadata uses a separate, explicit JSON contract.
internal partial class OAuthMetadataJsonContext : JsonSerializerContext;
#pragma warning restore MSMCPJSON001, MSMCPJSON002
