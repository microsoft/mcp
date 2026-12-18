// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Globalization;
using Azure.Mcp.Tools.AzureBackup.Models;
using Azure.ResourceManager.DataProtectionBackup.Models;
using Azure.ResourceManager.RecoveryServicesBackup.Models;

namespace Azure.Mcp.Tools.AzureBackup.Services;

/// <summary>
/// Adds the failure diagnostics a backup job resource reports (error details, the dynamic error
/// message, and failed tasks) to a <see cref="BackupJobInfo"/> summary.
/// </summary>
internal static class BackupJobDiagnostics
{
    public static BackupJobInfo AddRsvDiagnostics(BackupJobInfo job, BackupGenericJob? properties) => properties switch
    {
        IaasVmBackupJob vm => With(
            job,
            vm.ErrorDetails?.Select(e => CreateErrorWithNumericCode(e.ErrorCode, e.ErrorTitle, e.ErrorString, e.Recommendations)),
            vm.ExtendedInfo?.DynamicErrorMessage,
            vm.ExtendedInfo?.TasksList?.Select(t => new BackupJobTaskInfo(t.TaskId, t.Status, t.StartOn, t.EndOn, t.TaskExecutionDetails))),
        IaasVmBackupJobV2 vm2 => With(
            job,
            vm2.ErrorDetails?.Select(e => CreateErrorWithNumericCode(e.ErrorCode, e.ErrorTitle, e.ErrorString, e.Recommendations)),
            vm2.ExtendedInfo?.DynamicErrorMessage,
            vm2.ExtendedInfo?.TasksList?.Select(t => new BackupJobTaskInfo(t.TaskId, t.Status, t.StartOn, t.EndOn, t.TaskExecutionDetails))),
        WorkloadBackupJob workload => With(
            job,
            workload.ErrorDetails?.Select(e => CreateErrorWithNumericCode(e.ErrorCode, e.ErrorTitle, e.ErrorString, e.Recommendations)),
            workload.ExtendedInfo?.DynamicErrorMessage,
            workload.ExtendedInfo?.TasksList?.Select(t => new BackupJobTaskInfo(t.TaskId, t.Status))),
        StorageBackupJob storage => With(
            job,
            storage.ErrorDetails?.Select(e => CreateErrorWithNumericCode(e.ErrorCode, null, e.ErrorString, e.Recommendations)),
            storage.ExtendedInfo?.DynamicErrorMessage,
            storage.ExtendedInfo?.TasksList?.Select(t => new BackupJobTaskInfo(t.TaskId, t.Status))),
        DpmBackupJob dpm => With(
            job,
            dpm.ErrorDetails?.Select(e => CreateError(null, null, e.ErrorString, e.Recommendations)),
            dpm.ExtendedInfo?.DynamicErrorMessage,
            dpm.ExtendedInfo?.TasksList?.Select(t => new BackupJobTaskInfo(t.TaskId, t.Status, t.StartOn, t.EndOn))),
        MabBackupJob mab => With(
            job,
            mab.ErrorDetails?.Select(e => CreateError(null, null, e.ErrorString, e.Recommendations)),
            mab.ExtendedInfo?.DynamicErrorMessage,
            mab.ExtendedInfo?.TasksList?.Select(t => new BackupJobTaskInfo(t.TaskId, t.Status, t.StartOn, t.EndOn))),
        VaultBackupJob vault => With(
            job,
            vault.ErrorDetails?.Select(e => CreateErrorWithNumericCode(e.ErrorCode, null, e.ErrorString, e.Recommendations)),
            null,
            null),
        _ => job
    };

    public static BackupJobInfo AddDppDiagnostics(BackupJobInfo job, DataProtectionBackupJobProperties? properties)
    {
        if (properties is null)
        {
            return job;
        }

        var errors = properties.JobErrorDetails?.Select(e => CreateError(e.Code, null, e.Message, e.RecommendedAction));

        return With(
            job,
            errors,
            null,
            properties.ExtendedInfo?.SubTasks?.Select(t => new BackupJobTaskInfo(
                string.IsNullOrEmpty(t.TaskName) ? t.TaskId.ToString(CultureInfo.InvariantCulture) : t.TaskName,
                t.TaskStatus)));
    }

    internal static bool IsFailedTaskStatus(string? status) =>
        !string.IsNullOrEmpty(status)
        && (status.Contains("Fail", StringComparison.OrdinalIgnoreCase)
            || status.Contains("Warning", StringComparison.OrdinalIgnoreCase));

    private static BackupJobInfo With(
        BackupJobInfo job,
        IEnumerable<BackupJobErrorInfo?>? errors,
        string? dynamicErrorMessage,
        IEnumerable<BackupJobTaskInfo>? tasks)
    {
        var errorList = errors?.OfType<BackupJobErrorInfo>().ToList();
        var failedTasks = tasks?.Where(t => IsFailedTaskStatus(t.Status)).ToList();

        return job with
        {
            ErrorDetails = errorList is { Count: > 0 } ? errorList : null,
            DynamicErrorMessage = string.IsNullOrWhiteSpace(dynamicErrorMessage) ? null : dynamicErrorMessage,
            FailedTasks = failedTasks is { Count: > 0 } ? failedTasks : null
        };
    }

    private static BackupJobErrorInfo? CreateErrorWithNumericCode(int? code, string? title, string? message, IEnumerable<string>? recommendations) =>
        CreateError(code?.ToString(CultureInfo.InvariantCulture), title, message, recommendations);

    private static BackupJobErrorInfo? CreateError(string? code, string? title, string? message, IEnumerable<string>? recommendations)
    {
        var recommendationList = recommendations?.Where(r => !string.IsNullOrWhiteSpace(r)).ToList();
        var error = new BackupJobErrorInfo(
            NullIfWhiteSpace(code),
            NullIfWhiteSpace(title),
            NullIfWhiteSpace(message),
            recommendationList is { Count: > 0 } ? recommendationList : null);

        return error.ErrorCode is null && error.ErrorTitle is null && error.ErrorString is null && error.Recommendations is null
            ? null
            : error;
    }

    private static string? NullIfWhiteSpace(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
