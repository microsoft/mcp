// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Core.Tests.Areas.Subscription;

public interface ITestSubscriptionService
{
    Task ExecuteAsync(string subscription, CancellationToken cancellationToken);
}
