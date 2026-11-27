// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Monitor.Services;

/// <summary>
/// Lays entities out as the Designer arranges them: a tree with one row per depth, each leaf in its own column, and each
/// parent centered over the columns of the leaves below it. No I/O.
/// </summary>
internal static class HealthModelLayout
{
    internal const int Margin = 40;
    internal const int ColumnWidth = 240;
    internal const int RowHeight = 170;

    /// <summary>
    /// A position for each of <paramref name="names"/> that <paramref name="placed"/> holds none for. An entity sits in the row of
    /// its longest chain of parents, and its first parent in <paramref name="names"/> order is the one it hangs from. Children keep
    /// the order of <paramref name="names"/>, so the same input always gives the same layout. A position that would land
    /// within a column and a row of another is moved right, a column at a time, so no two entities overlap.
    /// For example, a root with two children and no grandchildren: the children take columns 0 and 1 of row 1 and the root
    /// the middle of them in row 0.
    /// </summary>
    internal static Dictionary<string, (double X, double Y)> Assign(
        IReadOnlyList<string> names,
        IEnumerable<(string Parent, string Child)> edges,
        IReadOnlyDictionary<string, (double X, double Y)> placed)
    {
        var order = names.Select((name, index) => (name, index)).ToDictionary(pair => pair.name, pair => pair.index, StringComparer.OrdinalIgnoreCase);
        var parents = names.ToDictionary(name => name, _ => new List<string>(), StringComparer.OrdinalIgnoreCase);
        var children = names.ToDictionary(name => name, _ => new List<string>(), StringComparer.OrdinalIgnoreCase);
        var hangsFrom = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (parent, child) in edges
            .Where(edge => order.ContainsKey(edge.Parent) && order.ContainsKey(edge.Child) && !string.Equals(edge.Parent, edge.Child, StringComparison.OrdinalIgnoreCase))
            .OrderBy(edge => order[edge.Parent])
            .ThenBy(edge => order[edge.Child]))
        {
            parents[child].Add(parent);
            if (hangsFrom.Add(child))
            {
                children[parent].Add(child);
            }
        }

        // Rows and columns are worked out with stacks of their own: a model may chain thousands of entities, more than the call stack holds.
        var rows = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int Row(string root)
        {
            if (rows.TryGetValue(root, out var known))
            {
                return known;
            }

            var pending = new Stack<(string Name, int Index, int Best)>();
            rows[root] = 0;
            pending.Push((root, 0, 0));
            while (pending.Count > 0)
            {
                var (name, index, best) = pending.Pop();
                var above = parents[name];
                while (index < above.Count && rows.TryGetValue(above[index], out var row))
                {
                    best = Math.Max(best, row + 1);
                    index++;
                }

                if (index < above.Count)
                {
                    pending.Push((name, index, best));
                    rows[above[index]] = 0;
                    pending.Push((above[index], 0, 0));
                }
                else
                {
                    rows[name] = best;
                }
            }

            return rows[root];
        }

        var columns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var next = 0;
        void Place(string root)
        {
            var pending = new Stack<(string Name, int Index, List<(int First, int Last)> Spans)>();
            columns[root] = -1;
            pending.Push((root, 0, new List<(int First, int Last)>()));
            while (pending.Count > 0)
            {
                var (name, index, spans) = pending.Pop();
                var below = children[name];
                while (index < below.Count && columns.ContainsKey(below[index]))
                {
                    index++;
                }

                if (index < below.Count)
                {
                    pending.Push((name, index + 1, spans));
                    columns[below[index]] = -1;
                    pending.Push((below[index], 0, new List<(int First, int Last)>()));
                    continue;
                }

                var span = spans.Count == 0 ? (First: next, Last: next++) : (spans[0].First, spans[^1].Last);
                columns[name] = span.First + span.Last;
                if (pending.Count > 0)
                {
                    pending.Peek().Spans.Add(span);
                }
            }
        }

        foreach (var name in names.Where(name => !hangsFrom.Contains(name)).Concat(names))
        {
            if (!columns.ContainsKey(name))
            {
                Place(name);
            }
        }

        var taken = placed.Values.ToList();
        var assigned = new Dictionary<string, (double X, double Y)>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in names.Where(name => !placed.ContainsKey(name)))
        {
            // A column pair is two times the column: a parent over two leaves sits half a column from each.
            var x = Margin + (ColumnWidth / 2) * columns[name];
            var y = Margin + RowHeight * Row(name);
            while (taken.Any(other => Math.Abs(other.X - x) < ColumnWidth && Math.Abs(other.Y - y) < RowHeight))
            {
                x += ColumnWidth;
            }
            taken.Add((x, y));
            assigned[name] = (x, y);
        }
        return assigned;
    }
}
