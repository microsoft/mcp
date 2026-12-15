// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Redis.Commands;
using Azure.Mcp.Tools.Redis.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Areas;
using Microsoft.Mcp.Core.Commands;

namespace Azure.Mcp.Tools.Redis;

public class RedisSetup : IAreaSetup
{
    public string Name => "redis";

    public string Title => "Azure Redis";

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IRedisService, RedisService>();

        services.AddSingleton<ResourceListCommand>();
        services.AddSingleton<ResourceCreateCommand>();
    }

    public CommandGroup RegisterCommands(IServiceProvider serviceProvider)
    {
        var redis = new CommandGroup(Name,
            "Azure Redis: list resources, databases, and data access policies for Azure Managed Redis and legacy Azure " +
            "Cache for Redis, and create Azure Managed Redis resources.",
            Title);

        redis.AddCommand<ResourceListCommand>(serviceProvider);
        redis.AddCommand<ResourceCreateCommand>(serviceProvider);

        return redis;
    }
}
