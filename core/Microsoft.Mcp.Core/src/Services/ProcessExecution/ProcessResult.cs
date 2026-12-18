// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Microsoft.Mcp.Core.Services.ProcessExecution;

public record ProcessResult(
    int ExitCode,
    string Output,
    string Error,
    string Command);
