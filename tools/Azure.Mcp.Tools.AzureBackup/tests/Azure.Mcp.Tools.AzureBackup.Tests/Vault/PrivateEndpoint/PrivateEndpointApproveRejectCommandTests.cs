// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using Azure;
using Azure.Mcp.Tests.Commands;
using Azure.Mcp.Tools.AzureBackup.Commands.Vault.PrivateEndpoint;
using Azure.Mcp.Tools.AzureBackup.Models;
using Azure.Mcp.Tools.AzureBackup.Services;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Azure.Mcp.Tools.AzureBackup.Tests.Vault.PrivateEndpoint;

public class PrivateEndpointApproveRejectCommandTests : SubscriptionCommandUnitTestsBase<PrivateEndpointApproveRejectCommand, IAzureBackupService>
{
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task ExecuteAsync_VaultDetectionDenied_ReturnsAzureAuthStatus(HttpStatusCode status)
    {
        // Vault-type detection wraps the denied Azure probe; the command must report its 401/403, not a blanket 403.
        Service.SetPrivateEndpointConnectionStateAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<PrivateEndpointConnectionAction>(), Arg.Any<string?>(),
            Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new UnauthorizedAccessException(
                "Authorization failed for vault 'v'.",
                new RequestFailedException((int)status, "denied")));

        var response = await ExecuteCommandAsync(
            "--subscription", "sub",
            "--vault", "v",
            "--resource-group", "rg",
            "--private-endpoint-name", "pec-1",
            "--action", "approve");

        Assert.Equal(status, response.Status);
    }

    [Fact]
    public async Task ExecuteAsync_PlainUnauthorizedAccess_ReturnsForbidden()
    {
        Service.SetPrivateEndpointConnectionStateAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<PrivateEndpointConnectionAction>(), Arg.Any<string?>(),
            Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new UnauthorizedAccessException("denied"));

        var response = await ExecuteCommandAsync(
            "--subscription", "sub",
            "--vault", "v",
            "--resource-group", "rg",
            "--private-endpoint-name", "pec-1",
            "--action", "approve");

        Assert.Equal(HttpStatusCode.Forbidden, response.Status);
    }

}
