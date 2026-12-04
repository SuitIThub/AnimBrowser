using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.History
{
    public sealed class HistoryEntry
    {
        public AnimState State = new AnimState();
        public string Label = "";
        public long Ticks;
    }

    /// <summary>Undo/redo per character (spec §7.4), like the Pose Browser: every entry is the state after an action;
    /// the cursor marks the current one. Speed/time changes of the same animation within 1.5 s merge into one entry.</summary>
    public sealed class AnimHistory
    {
        private sealed class Track
        {
            public readonly List<HistoryEntry> Entries = new List<HistoryEntry>();
            public int Cursor = -1;
        }

        public static readonly TimeSpan MergeWindow = TimeSpan.FromSeconds(1.5);
        private readonly Dictionary<string, Track> _tracks = new Dictionary<string, Track>(StringComparer.Ordinal);

        public Func<DateTime> Clock = () => DateTime.UtcNow;

        public event Action? Changed;

        public IEnumerable<string> Characters => _tracks.Keys;

        private Track Get(string key)
        {
            if (!_tracks.TryGetValue(key, out var t)) _tracks[key] = t = new Track();
            return t;
        }

        public void Push(string charKey, AnimState state, string label)
        {
            var t = Get(charKey);
            var now = Clock();
            if (t.Cursor >= 0)
            {
                var cur = t.Entries[t.Cursor];
                if (cur.State.SameAs(state)) return;
                bool tail = t.Cursor == t.Entries.Count - 1;
                if (tail && cur.State.SameExceptSpeedTime(state) && t.Entries.Count > 1 && IsTweak(cur.Label)
                    && now - new DateTime(cur.Ticks, DateTimeKind.Utc) <= MergeWindow && IsTweak(label))
                {
                    cur.State = state.Clone();
                    cur.Ticks = now.Ticks;
                    Changed?.Invoke();
                    return;
                }
            }
            if (t.Cursor < t.Entries.Count - 1) t.Entries.RemoveRange(t.Cursor + 1, t.Entries.Count - t.Cursor - 1);
            t.Entries.Add(new HistoryEntry { State = state.Clone(), Label = label, Ticks = now.Ticks });
            t.Cursor = t.Entries.Count - 1;
            Changed?.Invoke();
        }

        private static bool IsTweak(string label) => label == "Speed" || label == "Time";

        public bool CanUndo(string key) => _tracks.TryGetValue(key, out var t) && t.Cursor > 0;
        public bool CanRedo(string key) => _tracks.TryGetValue(key, out var t) && t.Cursor < t.Entries.Count - 1;

        public AnimState? Current(string key) =>
            _tracks.TryGetValue(key, out var t) && t.Cursor >= 0 ? t.Entries[t.Cursor].State.Clone() : null;

        public int CursorOf(string key) => _tracks.TryGetValue(key, out var t) ? t.Cursor : -1;

        public AnimState? Undo(string key)
        {
            if (!CanUndo(key)) return null;
            var t = _tracks[key];
            t.Cursor--;
            Changed?.Invoke();
            return t.Entries[t.Cursor].State.Clone();
        }

        public AnimState? Redo(string key)
        {
            if (!CanRedo(key)) return null;
            var t = _tracks[key];
            t.Cursor++;
            Changed?.Invoke();
            return t.Entries[t.Cursor].State.Clone();
        }

        /// <summary>Jumps to an entry of the timeline (clicking it in the History tab).</summary>
        public AnimState? JumpTo(string key, int index)
        {
            if (!_tracks.TryGetValue(key, out var t) || index < 0 || index >= t.Entries.Count) return null;
            t.Cursor = index;
            Changed?.Invoke();
            return t.Entries[index].State.Clone();
        }

        public IReadOnlyList<HistoryEntry> Timeline(string key) =>
            _tracks.TryGetValue(key, out var t) ? t.Entries : (IReadOnlyList<HistoryEntry>)new HistoryEntry[0];

        public void Clear(string key)
        {
            if (_tracks.Remove(key)) Changed?.Invoke();
        }

        /// <summary>Keeps the newest <paramref name="max"/> entries per character.</summary>
        public void Trim(int max)
        {
            if (max < 1) max = 1;
            foreach (var t in _tracks.Values)
            {
                int drop = t.Entries.Count - max;
                if (drop <= 0) continue;
                t.Entries.RemoveRange(0, drop);
                t.Cursor = Math.Max(0, t.Cursor - drop);
            }
        }

        public string ToJson()
        {
            var sb = new StringBuilder("{\"version\": 1, \"chars\": {");
            bool first = true;
            foreach (var kv in _tracks.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                if (kv.Value.Entries.Count == 0) continue;
                sb.Append(first ? "\n  " : ",\n  ").Append(MiniJson.Quote(kv.Key)).Append(": {\"cursor\": ")
                  .Append(kv.Value.Cursor.ToString(CultureInfo.InvariantCulture)).Append(", \"entries\": [");
                for (int i = 0; i < kv.Value.Entries.Count; i++)
                {
                    var e = kv.Value.Entries[i];
                    sb.Append(i == 0 ? "\n    " : ",\n    ").Append("{\"label\": ").Append(MiniJson.Quote(e.Label))
                      .Append(", \"ticks\": ").Append(e.Ticks.ToString(CultureInfo.InvariantCulture)).Append(", \"state\": ");
                    e.State.Write(sb);
                    sb.Append('}');
                }
                sb.Append("]}");
                first = false;
            }
            return sb.Append(first ? "}}" : "\n}}").ToString();
        }

        public static AnimHistory FromJson(string? json)
        {
            var h = new AnimHistory();
            if (string.IsNullOrEmpty(json) || !MiniJson.TryParse(json!, out var parsed)) return h;
            var chars = MiniJson.Obj(MiniJson.Obj(parsed) is Dictionary<string, object?> root && root.TryGetValue("chars", out var c) ? c : null);
            if (chars == null) return h;
            foreach (var kv in chars)
            {
                var o = MiniJson.Obj(kv.Value);
                var t = new Track();
                foreach (var e in MiniJson.GetList(o, "entries").Select(MiniJson.Obj))
                {
                    if (e == null) continue;
                    long ticks = 0;
                    if (e.TryGetValue("ticks", out var tv) && tv is double dt) ticks = (long)dt;
                    t.Entries.Add(new HistoryEntry
                    {
                        Label = MiniJson.GetString(e, "label") ?? "",
                        Ticks = ticks,
                        State = AnimState.Read(MiniJson.Obj(e.TryGetValue("state", out var sv) ? sv : null))
                    });
                }
                if (t.Entries.Count == 0) continue;
                t.Cursor = Math.Max(0, Math.Min(t.Entries.Count - 1, (int)MiniJson.GetNum(o, "cursor", t.Entries.Count - 1)));
                h._tracks[kv.Key] = t;
            }
            return h;
        }
    }
}
