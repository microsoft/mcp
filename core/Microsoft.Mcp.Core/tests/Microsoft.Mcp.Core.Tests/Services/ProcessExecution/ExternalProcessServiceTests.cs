// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Mcp.Core.Services.ProcessExecution;
using Xunit;

namespace Microsoft.Mcp.Core.Tests.Services.ProcessExecution;

public sealed class ExternalProcessServiceTests()
{
    [Fact]
    public void ParseJsonOutput_PreservesPlainOutputPropertyName()
    {
        var service = new ExternalProcessService(NullLogger<ExternalProcessService>.Instance);
        var result = new ProcessResult(0, "plain output", string.Empty, "command");

        var json = service.ParseJsonOutput(result);

        Assert.Equal("plain output", json.GetProperty("output").GetString());
    }
}
