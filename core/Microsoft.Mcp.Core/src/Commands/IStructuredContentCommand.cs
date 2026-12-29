// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.CommandLine;
using Microsoft.Mcp.Core.Models.Command;

namespace Microsoft.Mcp.Core.Commands;

/// <summary>
/// Opts a command into capability-negotiated, structured-only results and mandatory confirmation.
/// The result contract must admit the shared normalized error envelope as well as domain outcomes.
/// Stateless confirmation is unavailable until protected continuation support is provided.
/// </summary>
public interface IStructuredContentCommand
{
    string RequiredExtension { get; }

    int StructuredContentVersion => 1;

    /// <summary>
    /// Prepares consent from validated, resolved options and server-side identity/credentials.
    /// A null result means stateless confirmation is unavailable and must prevent dispatch.
    /// </summary>
    ValueTask<CommandConfirmation?> PrepareConfirmationAsync(
        CommandContext context, ParseResult options, CancellationToken cancellationToken)
        => ValueTask.FromResult<CommandConfirmation?>(null);
}
