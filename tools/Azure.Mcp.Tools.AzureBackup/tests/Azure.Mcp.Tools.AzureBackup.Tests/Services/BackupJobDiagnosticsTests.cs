// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.ClientModel.Primitives;
using Azure.Mcp.Tools.AzureBackup.Services;
using Azure.ResourceManager.DataProtectionBackup;
using Azure.ResourceManager.RecoveryServicesBackup;
using Xunit;

namespace Azure.Mcp.Tools.AzureBackup.Tests.Services;

/// <summary>
/// 'job get' for a single job must surface the failure diagnostics the ARM job resource reports
/// (error details, dynamic error message, and failed tasks) for both RSV and DPP vaults.
/// </summary>
public class BackupJobDiagnosticsTests
{
    private const string Sub = "00000000-0000-0000-0000-000000000001";

    private const string FailedIaasVmJob = $$"""
        {
          "id": "/subscriptions/{{Sub}}/resourceGroups/rg1/providers/Microsoft.RecoveryServices/vaults/vault1/backupJobs/job1",
          "name": "job1",
          "type": "Microsoft.RecoveryServices/vaults/backupJobs",
          "properties": {
            "jobType": "AzureIaaSVMJob",
            "entityFriendlyName": "vm1",
            "backupManagementType": "AzureIaasVM",
            "operation": "Backup",
            "status": "Failed",
            "startTime": "2026-11-30T10:00:00Z",
            "endTime": "2026-11-30T10:05:00Z",
            "errorDetails": [
              {
                "errorCode": 400211,
                "errorTitle": "UserErrorRequestDisallowedByPolicy",
                "errorString": "Snapshot creation was disallowed by an Azure Policy assignment.",
                "recommendations": [ "Remove or exempt the policy assignment, then retry the backup." ]
              }
            ],
            "extendedInfo": {
              "tasksList": [
                { "taskId": "Take Snapshot", "status": "Failed", "startTime": "2026-11-30T10:00:00Z", "endTime": "2026-11-30T10:04:00Z", "taskExecutionDetails": "" },
                { "taskId": "Transfer data to vault", "status": "Cancelled" }
              ],
              "dynamicErrorMessage": "Policy assignment 'deny-snapshots' disallowed the request."
            }
          }
        }
        """;

    private const string WorkloadJobWithWarnings = $$"""
        {
          "id": "/subscriptions/{{Sub}}/resourceGroups/rg1/providers/Microsoft.RecoveryServices/vaults/vault1/backupJobs/job2",
          "name": "job2",
          "type": "Microsoft.RecoveryServices/vaults/backupJobs",
          "properties": {
            "jobType": "AzureWorkloadJob",
            "entityFriendlyName": "db1",
            "backupManagementType": "AzureWorkload",
            "operation": "Backup",
            "status": "CompletedWithWarnings",
            "errorDetails": [
              { "errorCode": 59012, "errorString": "Log backup completed with warnings.", "errorTitle": "", "recommendations": [ "", "Check the log chain." ] }
            ],
            "extendedInfo": {
              "tasksList": [
                { "taskId": "Transfer data to vault", "status": "CompletedWithWarnings" },
                { "taskId": "Take backup", "status": "Completed" }
              ]
            }
          }
        }
        """;

    private const string CompletedIaasVmJob = $$"""
        {
          "id": "/subscriptions/{{Sub}}/resourceGroups/rg1/providers/Microsoft.RecoveryServices/vaults/vault1/backupJobs/job3",
          "name": "job3",
          "type": "Microsoft.RecoveryServices/vaults/backupJobs",
          "properties": {
            "jobType": "AzureIaaSVMJob",
            "entityFriendlyName": "vm1",
            "operation": "Backup",
            "status": "Completed",
            "errorDetails": [],
            "extendedInfo": {
              "tasksList": [ { "taskId": "Take Snapshot", "status": "Completed" } ],
              "dynamicErrorMessage": ""
            }
          }
        }
        """;

    private const string FailedDppJob = $$"""
        {
          "id": "/subscriptions/{{Sub}}/resourceGroups/rg1/providers/Microsoft.DataProtection/backupVaults/bv1/backupJobs/job4",
          "name": "job4",
          "type": "Microsoft.DataProtection/backupVaults/backupJobs",
          "properties": {
            "activityID": "activity1",
            "backupInstanceFriendlyName": "disk1",
            "dataSourceId": "/subscriptions/{{Sub}}/resourceGroups/rg1/providers/Microsoft.Compute/disks/disk1",
            "dataSourceLocation": "eastus",
            "dataSourceName": "disk1",
            "dataSourceType": "Microsoft.Compute/disks",
            "isUserTriggered": false,
            "operation": "Backup",
            "operationCategory": "Backup",
            "progressEnabled": false,
            "sourceResourceGroup": "rg1",
            "sourceSubscriptionID": "{{Sub}}",
            "startTime": "2026-11-30T10:00:00Z",
            "status": "Failed",
            "subscriptionId": "{{Sub}}",
            "supportedActions": [],
            "vaultName": "bv1",
            "errorDetails": [
              {
                "code": "UserErrorDiskSnapshotFailed",
                "message": "Snapshot creation for the disk failed.",
                "recommendedAction": [ "Grant the vault identity the Disk Snapshot Contributor role." ]
              }
            ],
            "extendedInfo": {
              "subTasks": [
                { "taskId": 1, "taskName": "Take Snapshot", "taskStatus": "Failed" },
                { "taskId": 2, "taskName": "", "taskStatus": "Failed" },
                { "taskId": 3, "taskName": "Transfer", "taskStatus": "Succeeded" }
              ]
            }
          }
        }
        """;

    [Fact]
    public void RsvMapToJobInfo_FailedIaasVmJob_IncludesDiagnostics()
    {
        var job = RsvBackupOperations.MapToJobInfo(ReadRsvJob(FailedIaasVmJob), includeDiagnostics: true);

        Assert.Equal("Failed", job.Status);
        Assert.Equal("vm1", job.DatasourceName);
        var error = Assert.Single(job.ErrorDetails!);
        Assert.Equal("400211", error.ErrorCode);
        Assert.Equal("UserErrorRequestDisallowedByPolicy", error.ErrorTitle);
        Assert.Equal("Snapshot creation was disallowed by an Azure Policy assignment.", error.ErrorString);
        Assert.Equal(["Remove or exempt the policy assignment, then retry the backup."], error.Recommendations);
        Assert.Equal("Policy assignment 'deny-snapshots' disallowed the request.", job.DynamicErrorMessage);

        var task = Assert.Single(job.FailedTasks!);
        Assert.Equal("Take Snapshot", task.Name);
        Assert.Equal("Failed", task.Status);
        Assert.Equal(DateTimeOffset.Parse("2026-11-30T10:00:00Z"), task.StartTime);
        Assert.Equal(DateTimeOffset.Parse("2026-11-30T10:04:00Z"), task.EndTime);
    }

    [Fact]
    public void RsvMapToJobInfo_WithoutDiagnostics_KeepsSummaryOnly()
    {
        var job = RsvBackupOperations.MapToJobInfo(ReadRsvJob(FailedIaasVmJob));

        Assert.Equal("Failed", job.Status);
        Assert.Null(job.ErrorDetails);
        Assert.Null(job.DynamicErrorMessage);
        Assert.Null(job.FailedTasks);
    }

    [Fact]
    public void RsvMapToJobInfo_WorkloadJobWithWarnings_IncludesWarningTasksAndDropsEmptyValues()
    {
        var job = RsvBackupOperations.MapToJobInfo(ReadRsvJob(WorkloadJobWithWarnings), includeDiagnostics: true);

        var error = Assert.Single(job.ErrorDetails!);
        Assert.Equal("59012", error.ErrorCode);
        Assert.Null(error.ErrorTitle);
        Assert.Equal(["Check the log chain."], error.Recommendations);
        Assert.Null(job.DynamicErrorMessage);
        var task = Assert.Single(job.FailedTasks!);
        Assert.Equal("Transfer data to vault", task.Name);
        Assert.Equal("CompletedWithWarnings", task.Status);
    }

    [Fact]
    public void RsvMapToJobInfo_CompletedJob_HasNoDiagnostics()
    {
        var job = RsvBackupOperations.MapToJobInfo(ReadRsvJob(CompletedIaasVmJob), includeDiagnostics: true);

        Assert.Equal("Completed", job.Status);
        Assert.Null(job.ErrorDetails);
        Assert.Null(job.DynamicErrorMessage);
        Assert.Null(job.FailedTasks);
    }

    [Fact]
    public void DppMapToJobInfo_FailedJob_IncludesDiagnostics()
    {
        var job = DppBackupOperations.MapToJobInfo(ReadDppJob(FailedDppJob), includeDiagnostics: true);

        Assert.Equal("Failed", job.Status);
        Assert.Equal("disk1", job.DatasourceName);
        var error = Assert.Single(job.ErrorDetails!);
        Assert.Equal("UserErrorDiskSnapshotFailed", error.ErrorCode);
        Assert.Null(error.ErrorTitle);
        Assert.Equal("Snapshot creation for the disk failed.", error.ErrorString);
        Assert.Equal(["Grant the vault identity the Disk Snapshot Contributor role."], error.Recommendations);
        Assert.Null(job.DynamicErrorMessage);
        // A sub-task without a name falls back to its numeric task ID.
        Assert.Equal(["Take Snapshot", "2"], job.FailedTasks!.Select(t => t.Name));
    }

    [Fact]
    public void DppMapToJobInfo_WithoutDiagnostics_KeepsSummaryOnly()
    {
        var job = DppBackupOperations.MapToJobInfo(ReadDppJob(FailedDppJob));

        Assert.Null(job.ErrorDetails);
        Assert.Null(job.FailedTasks);
    }

    [Theory]
    [InlineData("Failed", true)]
    [InlineData("failed", true)]
    [InlineData("PartiallyFailed", true)]
    [InlineData("CompletedWithWarnings", true)]
    [InlineData("Completed", false)]
    [InlineData("Succeeded", false)]
    [InlineData("InProgress", false)]
    [InlineData("Cancelled", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsFailedTaskStatus_MatchesFailuresAndWarnings(string? status, bool expected)
    {
        Assert.Equal(expected, BackupJobDiagnostics.IsFailedTaskStatus(status));
    }

    private static BackupJobData ReadRsvJob(string json) =>
        ModelReaderWriter.Read<BackupJobData>(
            BinaryData.FromString(json),
            new ModelReaderWriterOptions("J"),
            AzureResourceManagerRecoveryServicesBackupContext.Default)!;

    private static DataProtectionBackupJobData ReadDppJob(string json) =>
        ModelReaderWriter.Read<DataProtectionBackupJobData>(
            BinaryData.FromString(json),
            new ModelReaderWriterOptions("J"),
            AzureResourceManagerDataProtectionBackupContext.Default)!;
}
