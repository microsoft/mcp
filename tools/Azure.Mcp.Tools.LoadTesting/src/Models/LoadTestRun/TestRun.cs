// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.LoadTesting.Models.LoadTestRun;

public class TestRun
{
    /// <summary>
    /// Gets or sets the ID of the test configuration being executed.
    /// </summary>
    [JsonPropertyName("testId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string TestId { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the unique identifier for this test run execution.
    /// </summary>
    [JsonPropertyName("testRunId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? TestRunId { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the display name for this test run.
    /// </summary>
    [JsonPropertyName("displayName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the number of virtual users simulated during the test.
    /// </summary>
    [JsonPropertyName("virtualUsers")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? VirtualUsers { get; set; } = 0;

    /// <summary>
    /// Gets or sets the current execution status of the test run.
    /// </summary>
    [JsonPropertyName("status")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Status { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets when the test run started execution.
    /// </summary>
    [JsonPropertyName("startDateTime")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DateTimeOffset? StartDateTime { get; set; } = null;

    /// <summary>
    /// Gets or sets when the test run completed execution.
    /// </summary>
    [JsonPropertyName("endDateTime")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DateTimeOffset? EndDateTime { get; set; } = null;

    /// <summary>
    /// Gets or sets when the test run was initiated.
    /// </summary>
    [JsonPropertyName("executedDateTime")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DateTimeOffset? ExecutedDateTime { get; set; } = null;

    /// <summary>
    /// Gets or sets the Azure portal URL for viewing test results.
    /// </summary>
    [JsonPropertyName("portalUrl")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? PortalUrl { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the test execution duration in milliseconds.
    /// </summary>
    [JsonPropertyName("duration")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? Duration { get; set; } = 0;

    /// <summary>
    /// Gets or sets when the test run was created.
    /// </summary>
    [JsonPropertyName("createdDateTime")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DateTimeOffset? CreatedDateTime { get; set; } = null;

    /// <summary>
    /// Gets or sets who created the test run.
    /// </summary>
    [JsonPropertyName("createdBy")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? CreatedBy { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets when the test run was last modified.
    /// </summary>
    [JsonPropertyName("lastModifiedDateTime")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DateTimeOffset? LastModifiedDateTime { get; set; } = null;

    /// <summary>
    /// Gets or sets who last modified the test run.
    /// </summary>
    [JsonPropertyName("lastModifiedBy")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? LastModifiedBy { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the description of the test run.
    /// </summary>
    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Description { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the overall test result (PASSED, FAILED, NOT_APPLICABLE).
    /// </summary>
    [JsonPropertyName("testResult")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? TestResult { get; set; } = string.Empty;
}
