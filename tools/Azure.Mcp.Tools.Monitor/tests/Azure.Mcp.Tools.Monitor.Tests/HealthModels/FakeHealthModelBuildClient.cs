// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Azure.Mcp.Tools.Monitor.Models.HealthModels;
using Azure.Mcp.Tools.Monitor.Services;
using static Azure.Mcp.Tools.Monitor.Tests.HealthModels.HealthModelBuildFixture;

namespace Azure.Mcp.Tools.Monitor.Tests.HealthModels;

/// <summary>
/// A health model held in memory, which does what the service does: a write replaces the resource, and deleting an entity
/// removes the relationships that join it. Resources named in <paramref name="refused"/> (as kind/name) are refused with a 400.
/// </summary>
internal sealed class FakeHealthModelBuildClient(Dictionary<string, JsonObject>? live = null, params string[] refused) : IHealthModelBuildClient
{
    private readonly Dictionary<string, JsonObject> _live = live ?? new(StringComparer.OrdinalIgnoreCase);

    internal Dictionary<string, JsonObject> Live => _live;

    /// <summary>Runs in place of the write of a resource, before it is stored: what a slow, failing or cancelled call does.</summary>
    internal Func<HealthModelKind, string, CancellationToken, Task>? OnPut { get; init; }

    /// <summary>Every call, as "get", "put" or "delete" and the resource's kind/name, in the order it was made.</summary>
    internal ConcurrentQueue<string> Calls { get; } = new();

    internal List<string> Made(string call) => [.. Calls.Where(entry => entry.StartsWith(call + " ", StringComparison.Ordinal)).Select(entry => entry[(call.Length + 1)..])];

    public Task<JsonObject?> GetAsync(HealthModelKind kind, string name, CancellationToken cancellationToken)
    {
        Calls.Enqueue($"get {Key(kind, name)}");
        lock (_live)
        {
            return Task.FromResult(_live.TryGetValue(Key(kind, name), out var found) ? (JsonObject?)found.DeepClone() : null);
        }
    }

    public async Task PutAsync(HealthModelKind kind, string name, JsonObject body, CancellationToken cancellationToken)
    {
        Calls.Enqueue($"put {Key(kind, name)}");
        Refuse(kind, name);
        if (OnPut is not null)
        {
            await OnPut(kind, name, cancellationToken);
        }

        lock (_live)
        {
            _live[Key(kind, name)] = AsStored(kind, name, body);
        }
    }

    public Task DeleteAsync(HealthModelKind kind, string name, CancellationToken cancellationToken)
    {
        Calls.Enqueue($"delete {Key(kind, name)}");
        Refuse(kind, name);
        lock (_live)
        {
            _live.Remove(Key(kind, name));
            if (kind == HealthModelKind.Entities)
            {
                foreach (var (key, relationship) in _live.Where(pair => pair.Key.StartsWith("relationships/", StringComparison.OrdinalIgnoreCase)).ToList())
                {
                    if (new[] { "parentEntityName", "childEntityName" }.Any(end => string.Equals(relationship["properties"]?[end]?.GetValue<string>(), name, StringComparison.OrdinalIgnoreCase)))
                    {
                        _live.Remove(key);
                    }
                }
            }
        }

        return Task.CompletedTask;
    }

    private void Refuse(HealthModelKind kind, string name)
    {
        if (refused.Contains(Key(kind, name)))
        {
            throw new RequestFailedException(400, "Invalid property", "InvalidProperty", null);
        }
    }
}
