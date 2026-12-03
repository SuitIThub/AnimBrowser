using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.History
{
    public sealed class StashEntry
    {
        public string Name = "";
        public AnimState State = new AnimState();
        public bool Pinned;
    }

    /// <summary>States put aside on purpose (spec §7.4, like the Pose Browser's stash): newest first, pinned entries
    /// are never dropped, unpinned ones beyond <see cref="MaxUnpinned"/> fall off the end.</summary>
    public sealed class AnimStash
    {
        public readonly List<StashEntry> Entries = new List<StashEntry>();
        public int MaxUnpinned = 30;

        public StashEntry Add(string name, AnimState state)
        {
            var e = new StashEntry { Name = name, State = state.Clone() };
            Entries.Insert(0, e);
            int unpinned = 0;
            for (int i = 0; i < Entries.Count; i++)
            {
                if (Entries[i].Pinned) continue;
                if (++unpinned > MaxUnpinned) Entries.RemoveAt(i--);
            }
            return e;
        }

        public string ToJson()
        {
            var sb = new StringBuilder("{\"version\": 1, \"entries\": [");
            for (int i = 0; i < Entries.Count; i++)
            {
                var e = Entries[i];
                sb.Append(i == 0 ? "\n  " : ",\n  ").Append("{\"name\": ").Append(MiniJson.Quote(e.Name))
                  .Append(", \"pinned\": ").Append(e.Pinned ? "true" : "false").Append(", \"state\": ");
                e.State.Write(sb);
                sb.Append('}');
            }
            return sb.Append(Entries.Count > 0 ? "\n]}" : "]}").ToString();
        }

        public static AnimStash FromJson(string? json)
        {
            var s = new AnimStash();
            if (string.IsNullOrEmpty(json) || !MiniJson.TryParse(json!, out var parsed)) return s;
            foreach (var o in MiniJson.GetList(MiniJson.Obj(parsed), "entries").Select(MiniJson.Obj))
            {
                if (o == null) continue;
                s.Entries.Add(new StashEntry
                {
                    Name = MiniJson.GetString(o, "name") ?? "",
                    Pinned = MiniJson.GetBool(o, "pinned"),
                    State = AnimState.Read(MiniJson.Obj(o.TryGetValue("state", out var v) ? v : null))
                });
            }
            return s;
        }
    }
}
