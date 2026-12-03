using System;
using System.Collections.Generic;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.Controls
{
    /// <summary>A selected character for the controls: what it plays (card id or animation key) and where it stands.</summary>
    public readonly struct ControlChar
    {
        public readonly int Id;
        public readonly string Key;
        public readonly float X, Y, Z;
        public readonly bool HasPosition;

        public ControlChar(int id, string key, float x, float y, float z, bool hasPosition)
        {
            Id = id; Key = key ?? ""; X = x; Y = y; Z = z; HasPosition = hasPosition;
        }
    }

    /// <summary>Which characters share one controls box (v1 behaviour, spec §7.3): the same animation or card, and — with
    /// proximity on — standing within the radius of each other (transitively). A character without a position joins
    /// the first cluster of its key. Groups and members keep the order of the input.</summary>
    public static class ControlGrouping
    {
        public static List<int[]> Build(IReadOnlyList<ControlChar> chars, bool byProximity, float radius)
        {
            int n = chars.Count;
            var parent = new int[n];
            for (int i = 0; i < n; i++) parent[i] = i;
            int Find(int i)
            {
                while (parent[i] != i) i = parent[i] = parent[parent[i]];
                return i;
            }
            void Union(int a, int b)
            {
                a = Find(a); b = Find(b);
                if (a == b) return;
                if (a < b) parent[b] = a; else parent[a] = b;
            }
            float r2 = radius * radius;
            for (int i = 0; i < n; i++)
            {
                for (int j = i + 1; j < n; j++)
                {
                    if (!string.Equals(chars[i].Key, chars[j].Key, StringComparison.Ordinal)) continue;
                    if (!byProximity) { Union(i, j); continue; }
                    if (!chars[i].HasPosition || !chars[j].HasPosition) continue;
                    float dx = chars[i].X - chars[j].X, dy = chars[i].Y - chars[j].Y, dz = chars[i].Z - chars[j].Z;
                    if (dx * dx + dy * dy + dz * dz <= r2) Union(i, j);
                }
            }
            if (byProximity)
                for (int i = 0; i < n; i++)
                {
                    if (chars[i].HasPosition) continue;
                    for (int j = 0; j < n; j++)
                        if (j != i && string.Equals(chars[i].Key, chars[j].Key, StringComparison.Ordinal)) { Union(j, i); break; }
                }
            var order = new List<int>();
            var members = new Dictionary<int, List<int>>();
            for (int i = 0; i < n; i++)
            {
                int root = Find(i);
                if (!members.TryGetValue(root, out var list)) { members[root] = list = new List<int>(); order.Add(root); }
                list.Add(chars[i].Id);
            }
            var result = new List<int[]>(order.Count);
            foreach (var root in order) result.Add(members[root].ToArray());
            return result;
        }
    }
}
