// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Concurrent;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.Mcp.Tools.Monitor.Services;
using Azure.ResourceManager.CloudHealth;
using static Azure.Mcp.Tools.Monitor.Tests.HealthModels.HealthModelBuildFixture;

namespace Azure.Mcp.Tools.Monitor.Tests.HealthModels;

/// <summary>
/// This client stores a health model in memory and reproduces service behavior. A write replaces the resource. When the client
/// deletes an entity, it also removes the entity's relationships. The client returns status 400 when
/// <paramref name="refused"/> contains the resource key.
/// </summary>
internal sealed class FakeHealthModelBuildClient(Dictionary<string, object>? live = null, params string[] refused) : IHealthModelBuildClient
{
    private readonly Dictionary<string, object> _live = live ?? new(StringComparer.Ordinal);

    internal Dictionary<string, object> Live => _live;

    /// <summary>The client calls this callback before it stores a resource. The callback can delay a write, make it fail, or cancel it.</summary>
    internal Func<HealthModelResourceType, string, CancellationToken, Task>? OnPut { get; init; }

    /// <summary>The queue records get, put, and delete operations with each resource key in call order.</summary>
    internal ConcurrentQueue<string> Calls { get; } = new();

    internal List<string> Made(string call) => [.. Calls.Where(entry => entry.StartsWith(call + " ", StringComparison.Ordinal)).Select(entry => entry[(call.Length + 1)..])];

    public Task<object?> GetAsync(HealthModelResourceType type, string name, CancellationToken cancellationToken)
    {
        Calls.Enqueue($"get {Key(type, name)}");
        lock (_live)
        {
            return Task.FromResult(_live.TryGetValue(Key(type, name), out var found) ? found : null);
        }
    }

    public async Task PutAsync(HealthModelResourceType type, string name, object data, CancellationToken cancellationToken)
    {
        Calls.Enqueue($"put {Key(type, name)}");
        Refuse(type, name);
        if (OnPut is not null)
        {
            await OnPut(type, name, cancellationToken);
        }

        lock (_live)
        {
            _live[Key(type, name)] = AsStored(type, name, data);
        }
    }

    public Task DeleteAsync(HealthModelResourceType type, string name, CancellationToken cancellationToken)
    {
        Calls.Enqueue($"delete {Key(type, name)}");
        Refuse(type, name);
        lock (_live)
        {
            _live.Remove(Key(type, name));
            if (type == HealthModelResourceType.Entities)
            {
                foreach (var (key, value) in _live.Where(pair => pair.Key.StartsWith("relationships/", StringComparison.OrdinalIgnoreCase)).ToList())
                {
                    var relationship = (HealthModelRelationshipData)value;
                    if (string.Equals(relationship.Properties?.ParentEntityName, name, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(relationship.Properties?.ChildEntityName, name, StringComparison.OrdinalIgnoreCase))
                    {
                        _live.Remove(key);
                    }
                }
            }
        }

        return Task.CompletedTask;
    }

    private void Refuse(HealthModelResourceType type, string name)
    {
        if (refused.Contains(Key(type, name)))
        {
            throw new RequestFailedException(400, "Invalid property", "InvalidProperty", null);
        }
    }
}
