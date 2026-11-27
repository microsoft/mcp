// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.Monitor.Models.HealthModels;

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>
/// What the server lets a build do: which operation on which kind of object. The server's owner sets it in the environment
/// the server starts with, so no request can widen it. Unset, a build may do everything. An owner who trusts relationship
/// deletes but not entity deletes sets "Create,Update,Delete:relationships".
/// </summary>
internal sealed record HealthModelBuildPolicy(IReadOnlySet<(HealthModelBuildOperation Operation, HealthModelKind Kind)> Allowed, string? Problem = null)
{
    internal const string Variable = "AZURE_MCP_HEALTHMODELS_BUILD_ALLOW";

    internal static HealthModelBuildPolicy FromEnvironment() => Parse(Environment.GetEnvironmentVariable(Variable));

    /// <summary>
    /// The policy of a comma-separated list. An entry is an operation, which allows it on every kind, or operation:section,
    /// which allows it on one. Names are not case sensitive. A list with an entry that cannot be read allows nothing: a typo
    /// must not let through what the owner meant to stop.
    /// </summary>
    internal static HealthModelBuildPolicy Parse(string? list)
    {
        var kinds = Enum.GetValues<HealthModelKind>();
        var allowed = new HashSet<(HealthModelBuildOperation, HealthModelKind)>();
        if (list is null)
        {
            allowed.UnionWith(Enum.GetValues<HealthModelBuildOperation>().SelectMany(operation => kinds.Select(kind => (operation, kind))));
            return new(allowed);
        }

        var unread = new List<string>();
        foreach (var entry in list.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = entry.Split(':', 2);
            if (!HealthModelBuildManifest.TryName<HealthModelBuildOperation>(parts[0], out var operation))
            {
                unread.Add(entry);
            }
            else if (parts.Length == 1)
            {
                allowed.UnionWith(kinds.Select(kind => (operation, kind)));
            }
            else if (HealthModelBuildManifest.TryName<HealthModelKind>(parts[1], out var kind))
            {
                allowed.Add((operation, kind));
            }
            else
            {
                unread.Add(entry);
            }
        }

        return unread.Count == 0
            ? new(allowed)
            : new(new HashSet<(HealthModelBuildOperation, HealthModelKind)>(), $"{Variable} has entries that cannot be read ({string.Join(", ", unread)}), so the server allows no build operation.");
    }

    /// <summary>Why the policy does not allow the operation on the kind, or null when it does.</summary>
    internal string? Refusal(HealthModelBuildOperation operation, HealthModelKind kind)
    {
        if (Problem is not null)
        {
            return Problem;
        }

        var missing = Reach(operation, kind).Where(needed => !Allowed.Contains(needed)).ToList();
        return missing.Count == 0
            ? null
            : $"{operation} {HealthModelBuildManifest.Section(kind)} is not allowed by the server ({Variable}). It needs: "
                + string.Join(", ", missing.Select(needed => $"{needed.Operation}:{HealthModelBuildManifest.Section(needed.Kind)}")) + ".";
    }

    // Everything a change does, beyond the object it names: a new model comes with its root entity, deleting a model deletes
    // every object in it, and a discovery rule creates entities and relationships of its own and takes them with it when deleted.
    private static IEnumerable<(HealthModelBuildOperation Operation, HealthModelKind Kind)> Reach(HealthModelBuildOperation operation, HealthModelKind kind) =>
        (operation, kind) switch
        {
            (HealthModelBuildOperation.Delete, HealthModelKind.HealthModel) =>
                Enum.GetValues<HealthModelKind>().Select(each => (HealthModelBuildOperation.Delete, each)),
            (HealthModelBuildOperation.Delete, HealthModelKind.DiscoveryRules) =>
                [(operation, kind), (HealthModelBuildOperation.Delete, HealthModelKind.Entities), (HealthModelBuildOperation.Delete, HealthModelKind.Relationships)],
            (HealthModelBuildOperation.Create, HealthModelKind.HealthModel) =>
                [(operation, kind), (HealthModelBuildOperation.Create, HealthModelKind.Entities)],
            (not HealthModelBuildOperation.Delete, HealthModelKind.DiscoveryRules) =>
                [(operation, kind), (HealthModelBuildOperation.Create, HealthModelKind.Entities), (HealthModelBuildOperation.Create, HealthModelKind.Relationships)],
            _ => [(operation, kind)],
        };
}
