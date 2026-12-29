// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Microsoft.Mcp.Core.Services.Host;

/// <summary>
/// Thrown when the server's host-access policy prohibits a tool from accessing host files,
/// environment information, or processes.
/// </summary>
/// <remarks>
/// This is a server policy denial, not an operating-system permission failure or an Azure
/// authorization failure. Command base classes map it to 403 Forbidden.
/// </remarks>
/// <param name="message">Describes the denied host operation and how to proceed.</param>
public sealed class HostAccessDeniedException(string message) : Exception(message);
