// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Identity;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tools.AzureBackup.Models;
using Azure.Mcp.Tools.AzureBackup.Services;
using Azure.Mcp.Tools.AzureBackup.Services.Policy;
using Microsoft.Extensions.Logging;
using Microsoft.Mcp.Core.Commands;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Azure.Mcp.Tools.AzureBackup.Tests.Services;

public class AzureBackupServiceTests
{
    private readonly IRsvBackupOperations _rsvOps;
    private readonly IDppBackupOperations _dppOps;
    private readonly IAzureService _azureService;
    private readonly ILogger<AzureBackupService> _logger;
    private readonly AzureBackupService _service;

    public AzureBackupServiceTests()
    {
        _rsvOps = Substitute.For<IRsvBackupOperations>();
        _dppOps = Substitute.For<IDppBackupOperations>();
        _azureService = Substitute.For<IAzureService>();
        _logger = Substitute.For<ILogger<AzureBackupService>>();
        _service = new AzureBackupService(_rsvOps, _dppOps, _azureService, _logger);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateVaultAsync_ForwardsPublicAccessChoiceToRsv(bool publicAccess)
    {
        await _service.CreateVaultAsync("vault", "rg", "22222222-2222-2222-2222-222222222222", "rsv", "eastus", null, null, null, publicAccess, CancellationToken.None);

        await _rsvOps.Received(1).CreateVaultAsync("vault", "rg", "22222222-2222-2222-2222-222222222222", "eastus", null, null, null, publicAccess, CancellationToken.None);
        Assert.Empty(_dppOps.ReceivedCalls());
    }

    [Fact]
    public async Task CreateVaultAsync_RejectsPublicAccessForDppBeforeNetworkCalls()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _service.CreateVaultAsync("vault", "rg", "22222222-2222-2222-2222-222222222222", "dpp", "eastus", null, null, null, true, CancellationToken.None));
        Assert.Empty(_azureService.ReceivedCalls());
        Assert.Empty(_dppOps.ReceivedCalls());
        Assert.Empty(_rsvOps.ReceivedCalls());
    }

    #region ResolveVaultType - Auto-detection fallback

    [Fact]
    public async Task GetVaultAsync_RsvNotFound_FallsThroughToDpp()
    {
        // RSV returns 404 -> should try DPP
        var expectedVault = new BackupVaultInfo(null, "myVault", "DPP", "eastus", "rg", null, null, null, null, null, null, null, null, null);
        _rsvOps.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(404, "Not found"));
        _dppOps.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(expectedVault);

        var result = await _service.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", vaultType: null, tenant: null, cancellationToken: CancellationToken.None);

        Assert.Equal("DPP", result.VaultType);
        await _rsvOps.Received(1).GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>());
        await _dppOps.Received(1).GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetVaultAsync_RsvForbidden_FallsThroughToDpp()
    {
        // RSV returns 403 -> should try DPP (not propagate immediately)
        var expectedVault = new BackupVaultInfo(null, "myVault", "DPP", "eastus", "rg", null, null, null, null, null, null, null, null, null);
        _rsvOps.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(403, "Forbidden"));
        _dppOps.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(expectedVault);

        var result = await _service.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", vaultType: null, tenant: null, cancellationToken: CancellationToken.None);

        Assert.Equal("DPP", result.VaultType);
    }

    [Fact]
    public async Task GetVaultAsync_RsvUnauthorized_FallsThroughToDpp()
    {
        // RSV returns 401 -> should try DPP
        var expectedVault = new BackupVaultInfo(null, "myVault", "DPP", "eastus", "rg", null, null, null, null, null, null, null, null, null);
        _rsvOps.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(401, "Unauthorized"));
        _dppOps.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(expectedVault);

        var result = await _service.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", vaultType: null, tenant: null, cancellationToken: CancellationToken.None);

        Assert.Equal("DPP", result.VaultType);
    }

    [Fact]
    public async Task GetVaultAsync_BothStacksFail_ThrowsKeyNotFoundException()
    {
        // Both RSV and DPP return 404
        _rsvOps.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(404, "Not found"));
        _dppOps.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(404, "Not found"));

        var ex = await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            _service.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", vaultType: null, tenant: null, cancellationToken: CancellationToken.None));

        Assert.Contains("myVault", ex.Message);
        Assert.Contains("--vault-type", ex.Message);
    }

    [Fact]
    public async Task GetVaultAsync_BothStacksForbidden_ThrowsUnauthorizedAccessException()
    {
        // Both RSV and DPP return 403 -> should throw UnauthorizedAccessException (not KeyNotFoundException)
        _rsvOps.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(403, "Forbidden"));
        _dppOps.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(403, "Forbidden"));

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _service.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", vaultType: null, tenant: null, cancellationToken: CancellationToken.None));

        Assert.Contains("Authorization failed", ex.Message);
        Assert.Contains("RBAC permissions", ex.Message);
    }

    [Fact]
    public async Task GetVaultAsync_BothStacksUnauthorized_ThrowsUnauthorizedAccessException()
    {
        // Both RSV and DPP return 401 -> should throw UnauthorizedAccessException
        _rsvOps.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(401, "Unauthorized"));
        _dppOps.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(401, "Unauthorized"));

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _service.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", vaultType: null, tenant: null, cancellationToken: CancellationToken.None));

        Assert.Contains("Authorization failed", ex.Message);
    }

    [Theory]
    [InlineData(404, 403, 403)]
    [InlineData(404, 401, 401)]
    [InlineData(403, 404, 403)]
    [InlineData(401, 404, 401)]
    [InlineData(403, 401, 401)]
    [InlineData(401, 403, 401)]
    [InlineData(403, 403, 403)]
    public async Task ListJobsAsync_VaultDetectionDenied_KeepsAzureAuthStatus(int rsvStatus, int dppStatus, int expectedStatus)
    {
        // Vault detection must not turn a denied probe into a 500 (status lost in the wrapper) or into a definitive
        // "not found" when the other probe returns 404.
        _rsvOps.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(rsvStatus, $"RSV {rsvStatus}"));
        _dppOps.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(dppStatus, $"DPP {dppStatus}"));

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _service.ListJobsAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", vaultType: null, tenant: null, cancellationToken: CancellationToken.None));

        var inner = Assert.IsType<RequestFailedException>(ex.InnerException);
        Assert.Equal(expectedStatus, inner.Status);
        Assert.Contains("--vault-type", ex.Message);
        await _rsvOps.DidNotReceive().ListJobsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        await _dppOps.DidNotReceive().ListJobsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ListJobsAsync_RsvDeniedDppNotFound_DoesNotReportVaultAsMissing()
    {
        _rsvOps.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(403, "Forbidden"));
        _dppOps.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(404, "Not found"));

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _service.ListJobsAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", vaultType: null, tenant: null, cancellationToken: CancellationToken.None));

        Assert.Contains("could not be determined whether the vault exists", ex.Message);
    }

    [Theory]
    [InlineData(403, 404, 403)]
    [InlineData(401, 404, 401)]
    [InlineData(404, 403, 403)]
    [InlineData(403, 401, 401)]
    public async Task GetVaultAsync_AutoDetectDenied_KeepsAzureAuthStatus(int rsvStatus, int dppStatus, int expectedStatus)
    {
        _rsvOps.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>(), expand: Arg.Any<VaultExpand>())
            .ThrowsAsync(new RequestFailedException(rsvStatus, $"RSV {rsvStatus}"));
        _dppOps.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>(), expand: Arg.Any<VaultExpand>())
            .ThrowsAsync(new RequestFailedException(dppStatus, $"DPP {dppStatus}"));

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _service.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", vaultType: null, tenant: null, cancellationToken: CancellationToken.None));

        Assert.Equal(expectedStatus, Assert.IsType<RequestFailedException>(ex.InnerException).Status);
    }

    [Fact]
    public async Task GetVaultAsync_RsvSucceeds_DoesNotCallDpp()
    {
        var expectedVault = new BackupVaultInfo(null, "myVault", "RSV", "eastus", "rg", null, null, null, null, null, null, null, null, null);
        _rsvOps.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(expectedVault);

        var result = await _service.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", vaultType: null, tenant: null, cancellationToken: CancellationToken.None);

        Assert.Equal("RSV", result.VaultType);
        await _dppOps.DidNotReceive().GetVaultAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetVaultAsync_ExplicitRsvVaultType_CallsOnlyRsv()
    {
        var expectedVault = new BackupVaultInfo(null, "myVault", "RSV", "eastus", "rg", null, null, null, null, null, null, null, null, null);
        _rsvOps.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(expectedVault);

        var result = await _service.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", vaultType: "rsv", tenant: null, cancellationToken: CancellationToken.None);

        Assert.Equal("RSV", result.VaultType);
        await _dppOps.DidNotReceive().GetVaultAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetVaultAsync_ExplicitDppVaultType_CallsOnlyDpp()
    {
        var expectedVault = new BackupVaultInfo(null, "myVault", "DPP", "eastus", "rg", null, null, null, null, null, null, null, null, null);
        _dppOps.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(expectedVault);

        var result = await _service.GetVaultAsync("myVault", "rg", "22222222-2222-2222-2222-222222222222", vaultType: "dpp", tenant: null, cancellationToken: CancellationToken.None);

        Assert.Equal("DPP", result.VaultType);
        await _rsvOps.DidNotReceive().GetVaultAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), cancellationToken: Arg.Any<CancellationToken>());
    }

    #endregion

    #region ListVaults - Partial failure

    [Fact]
    public async Task ListVaultsAsync_BothSucceed_ReturnsMergedResults()
    {
        var rsvVaults = new List<BackupVaultInfo>
        {
            new(null, "rsvVault1", "RSV", "eastus", "rg", null, null, null, null, null, null, null, null, null)
        };
        var dppVaults = new List<BackupVaultInfo>
        {
            new(null, "dppVault1", "DPP", "eastus", "rg", null, null, null, null, null, null, null, null, null)
        };
        _rsvOps.ListVaultsAsync("22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>()).Returns(rsvVaults);
        _dppOps.ListVaultsAsync("22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>()).Returns(dppVaults);

        var result = await _service.ListVaultsAsync("22222222-2222-2222-2222-222222222222", resourceGroup: null, vaultType: null, tenant: null, cancellationToken: CancellationToken.None);

        Assert.Equal(2, result.Count);
        Assert.Contains(result, v => v.Name == "rsvVault1");
        Assert.Contains(result, v => v.Name == "dppVault1");
    }

    [Fact]
    public async Task ListVaultsAsync_RsvFails_ReturnsDppOnly()
    {
        _rsvOps.ListVaultsAsync("22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(403, "Forbidden"));
        var dppVaults = new List<BackupVaultInfo>
        {
            new(null, "dppVault1", "DPP", "eastus", "rg", null, null, null, null, null, null, null, null, null)
        };
        _dppOps.ListVaultsAsync("22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>()).Returns(dppVaults);

        var result = await _service.ListVaultsAsync("22222222-2222-2222-2222-222222222222", resourceGroup: null, vaultType: null, tenant: null, cancellationToken: CancellationToken.None);

        Assert.Single(result);
        Assert.Equal("dppVault1", result[0].Name);
    }

    [Fact]
    public async Task ListVaultsAsync_DppFails_ReturnsRsvOnly()
    {
        var rsvVaults = new List<BackupVaultInfo>
        {
            new(null, "rsvVault1", "RSV", "eastus", "rg", null, null, null, null, null, null, null, null, null)
        };
        _rsvOps.ListVaultsAsync("22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>()).Returns(rsvVaults);
        _dppOps.ListVaultsAsync("22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(500, "Internal error"));

        var result = await _service.ListVaultsAsync("22222222-2222-2222-2222-222222222222", resourceGroup: null, vaultType: null, tenant: null, cancellationToken: CancellationToken.None);

        Assert.Single(result);
        Assert.Equal("rsvVault1", result[0].Name);
    }

    [Fact]
    public async Task ListVaultsAsync_BothFailWithRequestFailedException_ThrowsRequestFailedException()
    {
        // NEW-1: both inner messages are preserved in the combined message.
        // NEW-5: when both inners are RequestFailedException, the wrapper itself is a
        // RequestFailedException so the command-layer error mapper classifies the failure
        // as an Azure service error (with the original HTTP status code) rather than as
        // an MCP-side bug.
        _rsvOps.ListVaultsAsync("22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(403, "RSV error"));
        _dppOps.ListVaultsAsync("22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(403, "DPP error"));

        var ex = await Assert.ThrowsAsync<RequestFailedException>(() =>
            _service.ListVaultsAsync("22222222-2222-2222-2222-222222222222", resourceGroup: null, vaultType: null, tenant: null, cancellationToken: CancellationToken.None));

        Assert.Equal(403, ex.Status);
        Assert.Contains("RSV error", ex.Message);
        Assert.Contains("DPP error", ex.Message);
        Assert.IsType<RequestFailedException>(ex.InnerException);
    }

    [Fact]
    public async Task ListVaultsAsync_BothFailWithRequestFailedException_PrefersNonZeroStatus()
    {
        // NEW-5: when the RSV RequestFailedException carries a 0 status (e.g. transport-level
        // failure with no HTTP status), prefer the DPP status so the user still sees a
        // useful HTTP code.
        _rsvOps.ListVaultsAsync("22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(0, "RSV transport error"));
        _dppOps.ListVaultsAsync("22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(503, "DPP throttled"));

        var ex = await Assert.ThrowsAsync<RequestFailedException>(() =>
            _service.ListVaultsAsync("22222222-2222-2222-2222-222222222222", resourceGroup: null, vaultType: null, tenant: null, cancellationToken: CancellationToken.None));

        Assert.Equal(503, ex.Status);
    }

    [Fact]
    public async Task ListVaultsAsync_BothFailWithRequestFailedException_StatusAndErrorCodePairedFromSameSource()
    {
        // NEW-5: Status and ErrorCode must come from the same exception so callers
        // never see a mismatched (Status, ErrorCode) pair. Here RSV has Status=0 with
        // its own ErrorCode; the wrapper should take both fields from DPP (the source
        // of the non-zero Status).
        _rsvOps.ListVaultsAsync("22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(0, "RSV transport error", "RsvOnlyCode", null));
        _dppOps.ListVaultsAsync("22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(503, "DPP throttled", "DppThrottled", null));

        var ex = await Assert.ThrowsAsync<RequestFailedException>(() =>
            _service.ListVaultsAsync("22222222-2222-2222-2222-222222222222", resourceGroup: null, vaultType: null, tenant: null, cancellationToken: CancellationToken.None));

        Assert.Equal(503, ex.Status);
        Assert.Equal("DppThrottled", ex.ErrorCode);
    }

    [Fact]
    public async Task ListVaultsAsync_BothFailWithDifferentExceptions_ThrowsRequestFailedWithBothMessages()
    {
        // NEW-1: when the two backend failures are not directly comparable we still
        // surface a single exception whose Message mentions both inner messages so the
        // caller has actionable context.
        // BUG-A (Aug 2026 report) update: as long as EITHER side is a
        // RequestFailedException, prefer that type so the classifier buckets the
        // failure as an Azure service error (not an MCP-side bug).
        _rsvOps.ListVaultsAsync("22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(403, "RSV forbidden"));
        _dppOps.ListVaultsAsync("22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("DPP network issue"));

        var ex = await Assert.ThrowsAsync<RequestFailedException>(() =>
            _service.ListVaultsAsync("22222222-2222-2222-2222-222222222222", resourceGroup: null, vaultType: null, tenant: null, cancellationToken: CancellationToken.None));

        Assert.Equal(403, ex.Status);
        Assert.Contains("RSV forbidden", ex.Message);
        Assert.Contains("DPP network issue", ex.Message);
    }

    [Fact]
    public async Task ListVaultsAsync_CancellationRequested_ThrowsOperationCanceled()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        _rsvOps.ListVaultsAsync("22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException(cts.Token));
        _dppOps.ListVaultsAsync("22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException(cts.Token));

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            _service.ListVaultsAsync("22222222-2222-2222-2222-222222222222", resourceGroup: null, vaultType: null, tenant: null, cancellationToken: cts.Token));
    }

    #endregion

    #region ListProtectableItems - vault-type validation

    [Fact]
    public async Task ListProtectableItemsAsync_DppVaultType_ThrowsArgumentException()
    {
        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.ListProtectableItemsAsync("vault", "rg", "22222222-2222-2222-2222-222222222222", workloadType: null, vaultType: "dpp", tenant: null, cancellationToken: CancellationToken.None));

        Assert.Contains("RSV", ex.Message);
    }

    [Fact]
    public async Task ListProtectableItemsAsync_RsvVaultType_DelegatesToRsv()
    {
        var expected = new List<ProtectableItemInfo> { new("item1", "SQL", null, null, null, null, null, null, null) };
        _rsvOps.ListProtectableItemsAsync("vault", "rg", "22222222-2222-2222-2222-222222222222", workloadType: null, tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(expected);

        var result = await _service.ListProtectableItemsAsync("vault", "rg", "22222222-2222-2222-2222-222222222222", workloadType: null, vaultType: "rsv", tenant: null, cancellationToken: CancellationToken.None);

        Assert.Single(result);
    }

    [Fact]
    public async Task ListProtectableItemsAsync_NoVaultType_DelegatesToRsv()
    {
        // When no vault type specified, service auto-detects by probing RSV first
        _rsvOps.GetVaultAsync("vault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(new BackupVaultInfo(null, "vault", "RSV", "eastus", "rg", null, null, null, null, null, null, null, null, null));

        var expected = new List<ProtectableItemInfo> { new("item1", "SQL", null, null, null, null, null, null, null) };
        _rsvOps.ListProtectableItemsAsync("vault", "rg", "22222222-2222-2222-2222-222222222222", workloadType: null, tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(expected);

        var result = await _service.ListProtectableItemsAsync("vault", "rg", "22222222-2222-2222-2222-222222222222", workloadType: null, vaultType: null, tenant: null, cancellationToken: CancellationToken.None);

        Assert.Single(result);
    }

    [Fact]
    public async Task ListProtectableItemsAsync_NoVaultType_DppVault_ThrowsArgumentException()
    {
        // When no vault type specified and vault is DPP, service should throw helpful error
        _rsvOps.GetVaultAsync("vault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(404, "Not found"));
        _dppOps.GetVaultAsync("vault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(new BackupVaultInfo(null, "vault", "DPP", "eastus", "rg", null, null, null, null, null, null, null, null, null));

        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.ListProtectableItemsAsync("vault", "rg", "22222222-2222-2222-2222-222222222222", workloadType: null, vaultType: null, tenant: null, cancellationToken: CancellationToken.None));

        Assert.Contains("DPP", ex.Message);
        Assert.Contains("Protectable item discovery is only supported", ex.Message);
    }

    #endregion

    #region CreatePolicy

    [Fact]
    public async Task CreatePolicyAsync_Succeeds()
    {
        var baseResult = new OperationResult("Succeeded", null, "Policy 'p' created in vault 'v'.");
        _rsvOps.GetVaultAsync("v", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(new BackupVaultInfo(null, "v", "RSV", "eastus", "rg", null, null, null, null, null, null, null, null, null));
        _rsvOps.CreatePolicyAsync(
            Arg.Is<PolicyCreateRequest>(r => r.Policy == "p" && r.WorkloadType == "VM" && r.DailyRetentionDays == "30"),
            "v", "rg", "22222222-2222-2222-2222-222222222222",
            tenant: Arg.Any<string?>(), cancellationToken: Arg.Any<CancellationToken>())
            .Returns(baseResult);

        var request = new PolicyCreateRequest
        {
            Policy = "p",
            WorkloadType = "VM",
            DailyRetentionDays = "30",
        };

        var result = await _service.CreatePolicyAsync(
            request,
            "v", "rg", "22222222-2222-2222-2222-222222222222",
            vaultType: null, tenant: null, cancellationToken: CancellationToken.None);

        Assert.Equal("Succeeded", result.Status);
    }

    #endregion

    #region VaultTypeResolver edge cases

    [Fact]
    public void VaultTypeResolver_InvalidType_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => VaultTypeResolver.ValidateVaultType("invalid"));
        Assert.Throws<ArgumentException>(() => VaultTypeResolver.ValidateVaultType(""));
        Assert.Throws<ArgumentException>(() => VaultTypeResolver.ValidateVaultType(null));
    }

    [Fact]
    public void VaultTypeResolver_IsVaultTypeSpecified_InvalidType_Throws()
    {
        Assert.Throws<ArgumentException>(() => VaultTypeResolver.IsVaultTypeSpecified("invalid"));
    }

    [Theory]
    [InlineData("rsv", true)]
    [InlineData("RSV", true)]
    [InlineData("dpp", false)]
    public void VaultTypeResolver_IsRsv_ReturnsExpected(string vaultType, bool expected)
    {
        Assert.Equal(expected, VaultTypeResolver.IsRsv(vaultType));
    }

    [Theory]
    [InlineData("dpp", true)]
    [InlineData("DPP", true)]
    [InlineData("rsv", false)]
    public void VaultTypeResolver_IsDpp_ReturnsExpected(string vaultType, bool expected)
    {
        Assert.Equal(expected, VaultTypeResolver.IsDpp(vaultType));
    }

    #endregion

    #region ConfigureImmutability - State normalization and payload

    [Theory]
    [InlineData(AzureBackupImmutabilityState.Enabled, AzureBackupImmutabilityState.Unlocked)]
    [InlineData(AzureBackupImmutabilityState.Unlocked, AzureBackupImmutabilityState.Unlocked)]
    [InlineData(AzureBackupImmutabilityState.Disabled, AzureBackupImmutabilityState.Disabled)]
    [InlineData(AzureBackupImmutabilityState.Locked, AzureBackupImmutabilityState.Locked)]
    public async Task ConfigureImmutabilityAsync_NormalizesEnabledAliasToUnlocked(AzureBackupImmutabilityState inputState, AzureBackupImmutabilityState expectedNormalized)
    {
        _rsvOps.GetVaultAsync("vault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(new BackupVaultInfo(null, "vault", "RSV", null, "rg", null, null, null, null, null, null, null, null, null));
        _rsvOps.ConfigureImmutabilityAsync(
                "vault", "rg", "22222222-2222-2222-2222-222222222222",
                expectedNormalized, AzureBackupImmutabilityType.AsPerPolicy,
                Arg.Any<int?>(), tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(new OperationResult("Succeeded", null, "Done"));

        var result = await _service.ConfigureImmutabilityAsync(
            "vault", "rg", "22222222-2222-2222-2222-222222222222",
            inputState, AzureBackupImmutabilityType.AsPerPolicy,
            immutabilityDurationDays: null, vaultType: null, tenant: null, cancellationToken: CancellationToken.None);

        Assert.Equal("Succeeded", result.Status);
        await _rsvOps.Received(1).ConfigureImmutabilityAsync(
            "vault", "rg", "22222222-2222-2222-2222-222222222222",
            expectedNormalized, AzureBackupImmutabilityType.AsPerPolicy,
            Arg.Any<int?>(), tenant: null, cancellationToken: Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(29)]
    [InlineData(36136)]
    public async Task ConfigureImmutabilityAsync_TimeBased_InvalidDuration_Throws(int? duration)
    {
        _rsvOps.GetVaultAsync("vault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(new BackupVaultInfo(null, "vault", "RSV", null, "rg", null, null, null, null, null, null, null, null, null));

        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.ConfigureImmutabilityAsync(
                "vault", "rg", "22222222-2222-2222-2222-222222222222",
                AzureBackupImmutabilityState.Unlocked, AzureBackupImmutabilityType.TimeBased,
                immutabilityDurationDays: duration, vaultType: null, tenant: null, cancellationToken: CancellationToken.None));

        Assert.Contains("immutabilityDurationDays", ex.Message);
    }

    #endregion

    #region ConfigureSoftDelete - retention required

    [Theory]
    [InlineData(13)]
    [InlineData(181)]
    public async Task ConfigureSoftDeleteAsync_InvalidRetention_Throws(int retention)
    {
        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.ConfigureSoftDeleteAsync(
                "vault", "rg", "22222222-2222-2222-2222-222222222222",
                AzureBackupSoftDeleteState.On, retention, vaultType: null, tenant: null, cancellationToken: CancellationToken.None));

        Assert.Contains("soft-delete-retention-days", ex.Message);
    }

    [Fact]
    public async Task ConfigureSoftDeleteAsync_ValidRetention_ForwardsToRsv()
    {
        _rsvOps.GetVaultAsync("vault", "rg", "22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(new BackupVaultInfo(null, "vault", "RSV", null, "rg", null, null, null, null, null, null, null, null, null));
        _rsvOps.ConfigureSoftDeleteAsync(
                "vault", "rg", "22222222-2222-2222-2222-222222222222",
                AzureBackupSoftDeleteState.On, 30, tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(new OperationResult("Succeeded", null, "Done"));

        var result = await _service.ConfigureSoftDeleteAsync(
            "vault", "rg", "22222222-2222-2222-2222-222222222222",
            AzureBackupSoftDeleteState.On, 30, vaultType: null, tenant: null, cancellationToken: CancellationToken.None);

        Assert.Equal("Succeeded", result.Status);
        await _rsvOps.Received(1).ConfigureSoftDeleteAsync(
            "vault", "rg", "22222222-2222-2222-2222-222222222222",
            AzureBackupSoftDeleteState.On, 30, tenant: null, cancellationToken: Arg.Any<CancellationToken>());
    }

    #endregion

    #region ListVaults - Resource group filtering

    [Fact]
    public async Task ListVaultsAsync_WithResourceGroup_FiltersResults()
    {
        var rsvVaults = new List<BackupVaultInfo>
        {
            new(null, "vault1", "RSV", "eastus", "rg1", null, null, null, null, null, null, null, null, null),
            new(null, "vault2", "RSV", "eastus", "rg2", null, null, null, null, null, null, null, null, null)
        };
        var dppVaults = new List<BackupVaultInfo>
        {
            new(null, "vault3", "DPP", "eastus", "rg1", null, null, null, null, null, null, null, null, null)
        };
        _rsvOps.ListVaultsAsync("22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>()).Returns(rsvVaults);
        _dppOps.ListVaultsAsync("22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>()).Returns(dppVaults);

        var result = await _service.ListVaultsAsync("22222222-2222-2222-2222-222222222222", resourceGroup: "rg1", vaultType: null, tenant: null, cancellationToken: CancellationToken.None);

        Assert.Equal(2, result.Count);
        Assert.All(result, v => Assert.Equal("rg1", v.ResourceGroup, ignoreCase: true));
    }

    [Fact]
    public async Task ListVaultsAsync_WithResourceGroup_CaseInsensitive()
    {
        var rsvVaults = new List<BackupVaultInfo>
        {
            new(null, "vault1", "RSV", "eastus", "MyRG", null, null, null, null, null, null, null, null, null)
        };
        _rsvOps.ListVaultsAsync("22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>()).Returns(rsvVaults);
        _dppOps.ListVaultsAsync("22222222-2222-2222-2222-222222222222", tenant: null, cancellationToken: Arg.Any<CancellationToken>()).Returns(new List<BackupVaultInfo>());

        var result = await _service.ListVaultsAsync("22222222-2222-2222-2222-222222222222", resourceGroup: "myrg", vaultType: null, tenant: null, cancellationToken: CancellationToken.None);

        Assert.Single(result);
        Assert.Equal("vault1", result[0].Name);
    }

    #endregion

    #region NEW-3: subscription name -> GUID resolution

    [Fact]
    public async Task ListVaultsAsync_WhenSubscriptionIsName_ResolvesToGuidBeforeCallingOps()
    {
        // NEW-3: --subscription accepts a subscription NAME (not GUID). The service
        // must resolve the name to a GUID before passing it to RSV/DPP ops, which
        // pass it to ResourceIdentifier and otherwise crash with FormatException.
        const string name = "My Production Sub";
        const string resolvedId = "33333333-3333-3333-3333-333333333333";

        var subData = ResourceManager.Models.ResourceManagerModelFactory.SubscriptionData(
            id: new Azure.Core.ResourceIdentifier($"/subscriptions/{resolvedId}"),
            subscriptionId: resolvedId,
            displayName: name,
            tenantId: null,
            state: ResourceManager.Resources.Models.SubscriptionState.Enabled);
        var subResource = Substitute.For<ResourceManager.Resources.SubscriptionResource>();
        subResource.Data.Returns(subData);
        _azureService.GetSubscription(name, null, Arg.Any<CancellationToken>()).Returns(subResource);

        _rsvOps.ListVaultsAsync(resolvedId, tenant: null, cancellationToken: Arg.Any<CancellationToken>()).Returns([]);
        _dppOps.ListVaultsAsync(resolvedId, tenant: null, cancellationToken: Arg.Any<CancellationToken>()).Returns([]);

        await _service.ListVaultsAsync(name, resourceGroup: null, vaultType: null, tenant: null, cancellationToken: CancellationToken.None);

        // Ops must have been called with the resolved GUID, NOT the original name.
        await _rsvOps.Received(1).ListVaultsAsync(resolvedId, tenant: null, cancellationToken: Arg.Any<CancellationToken>());
        await _dppOps.Received(1).ListVaultsAsync(resolvedId, tenant: null, cancellationToken: Arg.Any<CancellationToken>());
        await _rsvOps.DidNotReceive().ListVaultsAsync(name, Arg.Any<string?>(), cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ListVaultsAsync_WhenSubscriptionIsGuid_DoesNotCallAzureService()
    {
        // NEW-3: GUID short-circuit - ResolveSubscriptionIdAsync must NOT call out
        // to IAzureService when the value already parses as a Guid.
        const string guid = "44444444-4444-4444-4444-444444444444";

        _rsvOps.ListVaultsAsync(guid, tenant: null, cancellationToken: Arg.Any<CancellationToken>()).Returns([]);
        _dppOps.ListVaultsAsync(guid, tenant: null, cancellationToken: Arg.Any<CancellationToken>()).Returns([]);

        await _service.ListVaultsAsync(guid, resourceGroup: null, vaultType: null, tenant: null, cancellationToken: CancellationToken.None);

        await _azureService.DidNotReceive().GetSubscription(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    #endregion

    #region Selective Disk Backup - IaaS-VM-only routing enforcement

    // Selective disk backup (--disk-list-setting, --disks-list, --exclude-all-data-disks) applies
    // ONLY to RSV IaaS VM protected items. It must NOT apply to:
    //   - DPP (Backup vault) workloads (AzureDisk, AzureBlob, AKS, PostgreSQL Flexible, etc.)
    //   - RSV in-guest workloads (SQL in IaaS VM, SAP HANA in IaaS VM, SAP ASE in IaaS VM)
    //   - RSV Azure File Share
    // The RSV in-guest workload rejection is enforced deeper in RsvBackupOperations.ProtectItemAsync
    // (verified there via RsvDatasourceRegistry); the DPP rejection is enforced at this routing layer.
    // See https://learn.microsoft.com/azure/backup/selective-disk-backup-restore.

    private const string SelectiveSub = "33333333-3333-3333-3333-333333333333";
    private const string SelectiveVmId = "/subscriptions/33333333-3333-3333-3333-333333333333/resourceGroups/rg/providers/Microsoft.Compute/virtualMachines/vm1";

    [Fact]
    public async Task ProtectItemAsync_DppVault_WithDiskExclusion_ThrowsAndDoesNotCallOps()
    {
        // Selective disk backup is a Recovery Services vault (RSV) IaaS VM concept only. If the
        // caller supplies disk-exclusion options against a DPP (Backup vault) datasource we must
        // fail fast at the routing layer BEFORE hitting DPP ops.
        var spec = new DiskExclusionSpec("exclude", "1,2", ExcludeAllDataDisks: false);

        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.ProtectItemAsync(
                "vault", "rg", SelectiveSub, SelectiveVmId, "policy",
                vaultType: "DPP",
                containerName: null, datasourceType: "AzureDisk",
                aksLabelSelectors: null, aksIncludeClusterScopeResources: null,
                aksSnapshotResourceGroup: null,
                diskExclusion: spec, tenant: null, cancellationToken: CancellationToken.None));

        Assert.Contains("Selective disk backup", ex.Message);
        Assert.Contains("RSV", ex.Message);
        await _rsvOps.DidNotReceiveWithAnyArgs().ProtectItemAsync(
            default!, default!, default!, default!, default!, default, default, default, default, Arg.Any<CancellationToken>());
        await _dppOps.DidNotReceiveWithAnyArgs().ProtectItemAsync(
            default!, default!, default!, default!, default!, default, default, default, default, default, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProtectItemAsync_DppVault_NoDiskExclusion_RoutesToDppOps()
    {
        // Baseline: DPP without disk-exclusion must NOT be affected by the new guard - it should
        // still route to the DPP ops implementation as before.
        var expected = new ProtectResult("Succeeded", "vm1", null, "Protected", "ProtectionConfigured", null);
        _dppOps.ProtectItemAsync(
            "vault", "rg", SelectiveSub, SelectiveVmId, "policy",
            "AzureDisk", null, null, null, null,
            Arg.Any<CancellationToken>())
            .Returns(expected);

        var result = await _service.ProtectItemAsync(
            "vault", "rg", SelectiveSub, SelectiveVmId, "policy",
            vaultType: "DPP",
            containerName: null, datasourceType: "AzureDisk",
            aksLabelSelectors: null, aksIncludeClusterScopeResources: null,
            aksSnapshotResourceGroup: null,
            diskExclusion: null, tenant: null, cancellationToken: CancellationToken.None);

        Assert.Equal("Succeeded", result.Status);
        await _rsvOps.DidNotReceiveWithAnyArgs().ProtectItemAsync(
            default!, default!, default!, default!, default!, default, default, default, default, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProtectItemAsync_RsvVault_WithDiskExclusion_RoutesToRsvOpsAndPassesSpecThrough()
    {
        // RSV routing should hand the DiskExclusionSpec through untouched to the RSV ops layer.
        // The workload-type gating (IaaS VM vs SQL/SAPHANA/SAPASE/AzureFileShare) is enforced
        // inside RsvBackupOperations.ProtectItemAsync using RsvDatasourceRegistry - covered by
        // build-time defense in depth, plus the RsvDatasourceRegistryTests coverage of aliases.
        DiskExclusionSpec? capturedSpec = null;
        var expected = new ProtectResult("Completed", "vm1", "job-1", "Protected");
        _rsvOps.ProtectItemAsync(
            "vault", "rg", SelectiveSub, SelectiveVmId, "policy",
            Arg.Any<string?>(), Arg.Any<string?>(),
            Arg.Do<DiskExclusionSpec?>(s => capturedSpec = s),
            Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(expected);

        var spec = new DiskExclusionSpec("include", "0,1", ExcludeAllDataDisks: false);

        var result = await _service.ProtectItemAsync(
            "vault", "rg", SelectiveSub, SelectiveVmId, "policy",
            vaultType: "RSV",
            containerName: null, datasourceType: "AzureVM",
            aksLabelSelectors: null, aksIncludeClusterScopeResources: null,
            aksSnapshotResourceGroup: null,
            diskExclusion: spec, tenant: null, cancellationToken: CancellationToken.None);

        Assert.Equal("Completed", result.Status);
        Assert.NotNull(capturedSpec);
        Assert.Equal("include", capturedSpec!.Setting);
        Assert.Equal("0,1", capturedSpec.DiskLunsCsv);
        Assert.False(capturedSpec.ExcludeAllDataDisks);
        await _dppOps.DidNotReceiveWithAnyArgs().ProtectItemAsync(
            default!, default!, default!, default!, default!, default, default, default, default, default, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateProtectionAsync_DppVault_ThrowsNotSupportedAndDoesNotCallOps()
    {
        // 'update-protection' is a VM-only operation. DPP backup instances are immutable in this
        // respect - callers must delete and recreate. Reject at the routing layer.
        var spec = new DiskExclusionSpec("include", "0", ExcludeAllDataDisks: false);

        var ex = await Assert.ThrowsAsync<NotSupportedException>(() =>
            _service.UpdateProtectionAsync(
                "vault", "rg", SelectiveSub, SelectiveVmId,
                policyName: null, diskExclusion: spec,
                vaultType: "DPP", containerName: null, tenant: null,
                cancellationToken: CancellationToken.None));

        Assert.Contains("update-protection", ex.Message);
        Assert.Contains("RSV", ex.Message);
        await _rsvOps.DidNotReceiveWithAnyArgs().UpdateProtectionAsync(
            default!, default!, default!, default!, default, default, default, default, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateProtectionAsync_RsvVault_RoutesToRsvOpsWithPolicyAndSpec()
    {
        DiskExclusionSpec? capturedSpec = null;
        string? capturedPolicy = null;
        var expected = new ProtectResult("Completed", "vm1", "job-2", "Updated");
        _rsvOps.UpdateProtectionAsync(
            "vault", "rg", SelectiveSub, SelectiveVmId,
            Arg.Do<string?>(p => capturedPolicy = p),
            Arg.Do<DiskExclusionSpec?>(s => capturedSpec = s),
            Arg.Any<string?>(), Arg.Any<string?>(),
            Arg.Any<CancellationToken>())
            .Returns(expected);

        var spec = new DiskExclusionSpec("resetexclusionsettings", null, ExcludeAllDataDisks: false);

        var result = await _service.UpdateProtectionAsync(
            "vault", "rg", SelectiveSub, SelectiveVmId,
            policyName: "new-policy", diskExclusion: spec,
            vaultType: "RSV", containerName: null, tenant: null,
            cancellationToken: CancellationToken.None);

        Assert.Equal("Completed", result.Status);
        Assert.Equal("new-policy", capturedPolicy);
        Assert.NotNull(capturedSpec);
        Assert.Equal("resetexclusionsettings", capturedSpec!.Setting);
    }

    #endregion
    #region Bug regressions (Aug 2026 report)

    // ------------------------------------------------------------------
    // BUG-A: BuildBothVaultListingsFailedException must prefer a
    // RequestFailedException whenever EITHER side is an RFE, not only
    // when both sides are. Real telemetry showed RSV returning a clean
    // 422 while DPP raised a non-Azure exception; the old code fell
    // through to InvalidOperationException and the classifier bucketed
    // the failure as an MCP-side bug.
    // ------------------------------------------------------------------

    [Fact]
    public async Task ListVaultsAsync_RsvRfeDppGeneric_ThrowsRequestFailedException_BugA()
    {
        const string sub = "22222222-2222-2222-2222-222222222222";
        _rsvOps.ListVaultsAsync(sub, tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(422, "Subscription in bad state", "SubscriptionInBadState", null));
        _dppOps.ListVaultsAsync(sub, tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("DPP-side non-Azure error"));

        var ex = await Assert.ThrowsAsync<RequestFailedException>(() =>
            _service.ListVaultsAsync(sub, resourceGroup: null, vaultType: null, tenant: null, cancellationToken: CancellationToken.None));

        Assert.Equal(422, ex.Status);
        Assert.Equal("SubscriptionInBadState", ex.ErrorCode);
        Assert.Contains("Subscription in bad state", ex.Message);
        Assert.Contains("DPP-side non-Azure error", ex.Message);
    }

    [Fact]
    public async Task ListVaultsAsync_RsvGenericDppRfe_ThrowsRequestFailedException_BugA()
    {
        const string sub = "22222222-2222-2222-2222-222222222222";
        _rsvOps.ListVaultsAsync(sub, tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new FormatException("RSV SDK deserialization error"));
        _dppOps.ListVaultsAsync(sub, tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(429, "Throttled", "TooManyRequests", null));

        var ex = await Assert.ThrowsAsync<RequestFailedException>(() =>
            _service.ListVaultsAsync(sub, resourceGroup: null, vaultType: null, tenant: null, cancellationToken: CancellationToken.None));

        Assert.Equal(429, ex.Status);
        Assert.Equal("TooManyRequests", ex.ErrorCode);
        Assert.Contains("Throttled", ex.Message);
        Assert.Contains("RSV SDK deserialization error", ex.Message);
    }

    [Fact]
    public async Task ListVaultsAsync_BothNonRfe_StillThrowsInvalidOperationException()
    {
        // When neither side is a RequestFailedException we still fall through to
        // InvalidOperationException, matching pre-existing behavior for genuine
        // non-Azure failure combinations.
        const string sub = "22222222-2222-2222-2222-222222222222";
        _rsvOps.ListVaultsAsync(sub, tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new FormatException("RSV SDK error"));
        _dppOps.ListVaultsAsync(sub, tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("DPP SDK error"));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.ListVaultsAsync(sub, resourceGroup: null, vaultType: null, tenant: null, cancellationToken: CancellationToken.None));

        Assert.Contains("RSV SDK error", ex.Message);
        Assert.Contains("DPP SDK error", ex.Message);
    }

    // ------------------------------------------------------------------
    // NEW-7 regression: when both vault listings fail without a
    // RequestFailedException, sign-in failures and same-type failures must
    // surface unchanged instead of becoming InvalidOperationException (422).
    // ------------------------------------------------------------------

    [Fact]
    public async Task ListVaultsAsync_BothFailWithCredentialUnavailable_RethrowsCredentialUnavailable_New7()
    {
        const string sub = "22222222-2222-2222-2222-222222222222";
        var rsvError = new CredentialUnavailableException("RSV: no credential available");
        _rsvOps.ListVaultsAsync(sub, tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(rsvError);
        _dppOps.ListVaultsAsync(sub, tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new CredentialUnavailableException("DPP: no credential available"));

        var ex = await Assert.ThrowsAsync<CredentialUnavailableException>(() =>
            _service.ListVaultsAsync(sub, resourceGroup: null, vaultType: null, tenant: null, cancellationToken: CancellationToken.None));

        Assert.Same(rsvError, ex);
    }

    [Fact]
    public async Task ListVaultsAsync_DppAuthFailedRsvGeneric_RethrowsAuthenticationFailed_New7()
    {
        const string sub = "22222222-2222-2222-2222-222222222222";
        var dppError = new AuthenticationFailedException("DPP: token request failed");
        _rsvOps.ListVaultsAsync(sub, tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("RSV: generic failure"));
        _dppOps.ListVaultsAsync(sub, tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(dppError);

        var ex = await Assert.ThrowsAsync<AuthenticationFailedException>(() =>
            _service.ListVaultsAsync(sub, resourceGroup: null, vaultType: null, tenant: null, cancellationToken: CancellationToken.None));

        Assert.Same(dppError, ex);
    }

    [Fact]
    public async Task ListVaultsAsync_RfeTakesPrecedenceOverAuthFailure_New7()
    {
        const string sub = "22222222-2222-2222-2222-222222222222";
        _rsvOps.ListVaultsAsync(sub, tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new CredentialUnavailableException("RSV: no credential available"));
        _dppOps.ListVaultsAsync(sub, tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(403, "Forbidden", "AuthorizationFailed", null));

        var ex = await Assert.ThrowsAsync<RequestFailedException>(() =>
            _service.ListVaultsAsync(sub, resourceGroup: null, vaultType: null, tenant: null, cancellationToken: CancellationToken.None));

        Assert.Equal(403, ex.Status);
    }

    [Fact]
    public async Task ListVaultsAsync_BothFailWithSameExceptionType_RethrowsOriginal_New7()
    {
        const string sub = "22222222-2222-2222-2222-222222222222";
        var rsvError = new HttpRequestException("RSV: connection reset");
        _rsvOps.ListVaultsAsync(sub, tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(rsvError);
        _dppOps.ListVaultsAsync(sub, tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("DPP: connection reset"));

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() =>
            _service.ListVaultsAsync(sub, resourceGroup: null, vaultType: null, tenant: null, cancellationToken: CancellationToken.None));

        Assert.Same(rsvError, ex);
    }

    [Fact]
    public async Task FindUnprotectedResourcesAsync_BothVaultListingsFailWithCredentialUnavailable_RethrowsCredentialUnavailable_New7()
    {
        const string sub = "22222222-2222-2222-2222-222222222222";
        _rsvOps.ListVaultsAsync(sub, tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new CredentialUnavailableException("RSV: no credential available"));
        _dppOps.ListVaultsAsync(sub, tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new CredentialUnavailableException("DPP: no credential available"));

        await Assert.ThrowsAsync<CredentialUnavailableException>(() =>
            _service.FindUnprotectedResourcesAsync(sub, resourceTypeFilter: null, resourceGroup: null, tagFilter: null, tenant: null, cancellationToken: CancellationToken.None));
    }

    // ------------------------------------------------------------------
    // NEW-6 regression: a full ARM job resource ID must be reduced to the job
    // name before reaching the SDK, and can identify the vault type.
    // ------------------------------------------------------------------

    [Fact]
    public async Task GetJobAsync_FullRsvJobId_PassesJobNameToRsvOps_New6()
    {
        const string sub = "22222222-2222-2222-2222-222222222222";
        const string jobGuid = "9f1c2a3b-0000-4000-8000-123456789abc";
        var jobId = $"/subscriptions/{sub}/resourceGroups/rg/providers/Microsoft.RecoveryServices/vaults/vault/backupJobs/{jobGuid}";
        _rsvOps.GetJobAsync("vault", "rg", sub, jobGuid, null, Arg.Any<CancellationToken>())
            .Returns(new BackupJobInfo(jobId, jobGuid, "rsv", "Backup", "Completed", null, null, "VM", "vm1"));

        var job = await _service.GetJobAsync("vault", "rg", sub, jobId, vaultType: null, tenant: null, TestContext.Current.CancellationToken);

        Assert.Equal(jobGuid, job.Name);
        await _rsvOps.Received(1).GetJobAsync("vault", "rg", sub, jobGuid, null, Arg.Any<CancellationToken>());
        Assert.Single(_rsvOps.ReceivedCalls());
        Assert.Empty(_dppOps.ReceivedCalls());
    }

    [Fact]
    public async Task GetJobAsync_FullDppJobId_InfersDppVaultType_New6()
    {
        const string sub = "22222222-2222-2222-2222-222222222222";
        const string jobGuid = "9f1c2a3b-0000-4000-8000-123456789abc";
        var jobId = $"/subscriptions/{sub}/resourceGroups/rg/providers/Microsoft.DataProtection/backupVaults/vault/backupJobs/{jobGuid}";
        _dppOps.GetJobAsync("vault", "rg", sub, jobGuid, null, Arg.Any<CancellationToken>())
            .Returns(new BackupJobInfo(jobId, jobGuid, "dpp", "Backup", "Completed", null, null, "Disk", "disk1"));

        await _service.GetJobAsync("vault", "rg", sub, jobId, vaultType: null, tenant: null, TestContext.Current.CancellationToken);

        await _dppOps.Received(1).GetJobAsync("vault", "rg", sub, jobGuid, null, Arg.Any<CancellationToken>());
        Assert.Single(_dppOps.ReceivedCalls());
        Assert.Empty(_rsvOps.ReceivedCalls());
    }

    [Fact]
    public async Task GetJobAsync_MalformedJobId_ThrowsValidationErrorWithoutCallingAzure_New6()
    {
        const string sub = "22222222-2222-2222-2222-222222222222";

        var ex = await Assert.ThrowsAsync<CommandValidationException>(() =>
            _service.GetJobAsync("vault", "rg", sub, "a/b/c", vaultType: "rsv", tenant: null, TestContext.Current.CancellationToken));

        Assert.Contains("--job must be", ex.Message);
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, ex.StatusCode);
        Assert.Equal(BackupJobIdParser.InvalidFormatMessage, ex.TelemetrySafeMessage);
        Assert.Empty(_rsvOps.ReceivedCalls());
        Assert.Empty(_dppOps.ReceivedCalls());
    }

    [Fact]
    public async Task GetJobAsync_FullJobIdFromOtherSubscription_ThrowsWithoutCallingOps_New6()
    {
        // The job ID belongs to a different subscription than the one --subscription resolves to.
        const string name = "My Production Sub";
        const string resolvedId = "33333333-3333-3333-3333-333333333333";
        const string jobSubscription = "22222222-2222-2222-2222-222222222222";
        var subData = ResourceManager.Models.ResourceManagerModelFactory.SubscriptionData(
            id: new Azure.Core.ResourceIdentifier($"/subscriptions/{resolvedId}"),
            subscriptionId: resolvedId,
            displayName: name,
            tenantId: null,
            state: ResourceManager.Resources.Models.SubscriptionState.Enabled);
        var subResource = Substitute.For<ResourceManager.Resources.SubscriptionResource>();
        subResource.Data.Returns(subData);
        _azureService.GetSubscription(name, null, Arg.Any<CancellationToken>()).Returns(subResource);
        var jobId = $"/subscriptions/{jobSubscription}/resourceGroups/rg/providers/Microsoft.RecoveryServices/vaults/vault/backupJobs/9f1c2a3b-0000-4000-8000-123456789abc";

        var ex = await Assert.ThrowsAsync<CommandValidationException>(() =>
            _service.GetJobAsync("vault", "rg", name, jobId, vaultType: null, tenant: null, TestContext.Current.CancellationToken));

        Assert.Contains(jobSubscription, ex.Message);
        Assert.Contains(resolvedId, ex.Message);
        Assert.Equal(BackupJobIdParser.SubscriptionMismatchTelemetryMessage, ex.TelemetrySafeMessage);
        Assert.Empty(_rsvOps.ReceivedCalls());
        Assert.Empty(_dppOps.ReceivedCalls());
    }

    // ------------------------------------------------------------------
    // BUG-1 regression: MapArmResourceTypeToBackupDataSourceType must
    // return null (not throw ArgumentNullException) for DPP-only ARM
    // types. Pinned via GetBackupStatusAsync end-to-end: an unmapped
    // ARM type must route to the DPP status path instead of throwing.
    // ------------------------------------------------------------------

    [Fact]
    public async Task GetBackupStatusAsync_DppOnlyResourceType_DoesNotThrow_Bug1Regression()
    {
        const string sub = "22222222-2222-2222-2222-222222222222";
        _dppOps.ListVaultsAsync(sub, tenant: null, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(new List<BackupVaultInfo>());

        var diskId = $"/subscriptions/{sub}/resourceGroups/rg/providers/Microsoft.Compute/disks/mydisk";
        var result = await _service.GetBackupStatusAsync(
            diskId, sub, location: "eastus", tenant: null, cancellationToken: CancellationToken.None);

        Assert.Equal("NotProtected", result.ProtectionStatus);
        Assert.Equal(diskId, result.DatasourceId);
        await _dppOps.Received(1).ListVaultsAsync(sub, tenant: null, cancellationToken: Arg.Any<CancellationToken>());
    }

    // ------------------------------------------------------------------
    // BUG-3: ValidateAndParseResourceTypeFilter now throws
    // RequestFailedException(400) instead of ArgumentException. Workload
    // aliases like "mssql" are detected explicitly with a hint pointing
    // to vault-discovery. Validation runs fail-fast before any Azure
    // calls.
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("mssql")]
    [InlineData("MSSQL")]
    [InlineData("sql")]
    [InlineData("sqldatabase")]
    [InlineData("saphana")]
    [InlineData("sapase")]
    [InlineData("azurefiles")]
    [InlineData("fileshare")]
    public async Task FindUnprotectedResourcesAsync_WorkloadAliasFilter_ThrowsRequestFailed400_Bug3(string alias)
    {
        const string sub = "22222222-2222-2222-2222-222222222222";

        var ex = await Assert.ThrowsAsync<RequestFailedException>(() =>
            _service.FindUnprotectedResourcesAsync(sub, resourceTypeFilter: alias,
                resourceGroup: null, tagFilter: null, tenant: null, cancellationToken: CancellationToken.None));

        Assert.Equal(400, ex.Status);
        Assert.Equal("InvalidWorkloadAliasInResourceTypeFilter", ex.ErrorCode);
        Assert.Contains("workload", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("discoverySource", ex.Message);

        // Fail-fast: no vault listing calls should have been issued.
        await _rsvOps.DidNotReceive().ListVaultsAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        await _dppOps.DidNotReceive().ListVaultsAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("badformat")]
    [InlineData("Microsoft.Foo")]      // missing the /resource part
    [InlineData("microsoft/compute")]  // slash in wrong place
    public async Task FindUnprotectedResourcesAsync_MalformedFilter_ThrowsRequestFailed400_Bug3(string bad)
    {
        const string sub = "22222222-2222-2222-2222-222222222222";

        var ex = await Assert.ThrowsAsync<RequestFailedException>(() =>
            _service.FindUnprotectedResourcesAsync(sub, resourceTypeFilter: bad,
                resourceGroup: null, tagFilter: null, tenant: null, cancellationToken: CancellationToken.None));

        Assert.Equal(400, ex.Status);
        Assert.Equal("InvalidResourceTypeFilter", ex.ErrorCode);
        Assert.Contains(bad, ex.Message);

        await _rsvOps.DidNotReceive().ListVaultsAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        await _dppOps.DidNotReceive().ListVaultsAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    #endregion
}
