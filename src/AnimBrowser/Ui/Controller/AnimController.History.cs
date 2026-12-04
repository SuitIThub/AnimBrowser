using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Integration;
using HS2SandboxPlugin.AnimBrowserNext.Model.History;
using Studio;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>History and stash (spec §7.4): per-character undo/redo, jumping in the timeline, and a stash of states
    /// that can be put on any character again.</summary>
    internal sealed partial class AnimController
    {
        public string StateName(AnimState s)
        {
            if (s.Anim == null) return "No animation";
            var tree = Tree;
            if (tree == null) return s.Anim.Value.Key;
            if (s.CardId != null && tree.Cards.FirstOrDefault(c => c.Id == s.CardId) is { } card)
                return tree.EntryName(new Model.Library.Entry(card, null, 0)) + " · " + tree.AnimName(s.Anim.Value);
            return tree.AnimName(s.Anim.Value);
        }

        public void JumpTo(OCIChar oci, int index)
        {
            if (History.JumpTo(CharKey(oci), index) is { } s) Playback.Restore(oci, s);
        }

        /// <summary>Keeps the current state of one character in the stash.</summary>
        public void StashCharacter(OCIChar oci)
        {
            var s = Playback.Read(oci, SpeedBeforePause(oci));
            var tree = Tree;
            if (s.Anim != null && tree != null && tree.CardOf.TryGetValue(s.Anim.Value, out var card)) s.CardId = card.Id;
            Stash.Add(StudioCharacterSelection.GetDisplayName(oci) + " · " + StateName(s), s);
            StashChanged();
            Message("Kept in the stash.");
        }

        /// <summary>Puts a stashed state on the selected characters (recorded in their history).</summary>
        public void ApplyStash(StashEntry e)
        {
            if (_selectedChars.Count == 0) RefreshCharacters();
            if (_selectedChars.Count == 0)
            {
                Message("Select one or more characters in Studio first.");
                return;
            }
            var chars = _selectedChars.ToList();
            EnsureRecorded(chars);
            foreach (var c in chars) Playback.Restore(c, e.State.Clone());
            Record(chars, "Stash", e.State.CardId);
            if (e.State.Anim != null) Used(e.State.CardId ?? e.State.Anim.Value.Key);
            if (Options.StashRemoveAfterApply && !e.Pinned)
            {
                Stash.Entries.Remove(e);
                StashChanged();
            }
        }

        public void RemoveStash(StashEntry e)
        {
            Stash.Entries.Remove(e);
            StashChanged();
        }

        public void TogglePin(StashEntry e)
        {
            e.Pinned = !e.Pinned;
            StashChanged();
        }

        /// <summary>History entries of the selected characters, for the History tab.</summary>
        public List<(OCIChar Char, string Key, IReadOnlyList<HistoryEntry> Entries, int Cursor)> SelectedTimelines()
        {
            var list = new List<(OCIChar, string, IReadOnlyList<HistoryEntry>, int)>();
            foreach (var c in _selectedChars)
            {
                string k = CharKey(c);
                list.Add((c, k, History.Timeline(k), History.CursorOf(k)));
            }
            return list;
        }
    }
}
