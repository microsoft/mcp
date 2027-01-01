// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Core.Options;
using Microsoft.Mcp.Core.Options;

namespace Azure.Mcp.Core.Tests.Areas.Subscription;

public sealed class TestSubscriptionOptions : ISubscriptionOption
{
    [Option(Description = "Test subscription.")]
    public string? Subscription { get; set; }

    [Option(Description = "Test tenant.")]
    public string? Tenant { get; set; }
}
