using System;
using System.Globalization;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>History tab (spec §7.4): the stash on top (unless it floats), the timeline of each selected character below.
    /// A click on a step puts the character back into that state; the ★ of a step copies it into the stash.</summary>
    internal sealed partial class Inspector
    {
        partial void DrawHistoryTab(Rect body, ref bool drawn)
        {
            drawn = true;
            Scrolled(body, "ab_insp_history", DrawHistory);
        }

        private float DrawHistory(float w, float y)
        {
            float rowH = Kit.T.RowH;
            if (!C.Options.StashFloating) y = _w.DrawStash(w, y, false) + Kit.S(10);
            else
            {
                if (Widgets.Button(new Rect(0, y, w, rowH), "Stash is in its own window — dock it here", "panel-right", ButtonKind.Ghost)) _w.SetStashFloating(false);
                y += rowH + Kit.S(10);
            }
            Widgets.Section(new Rect(0, y, w, rowH), "History");
            y += rowH;
            var timelines = C.SelectedTimelines();
            if (timelines.Count == 0)
            {
                Widgets.Label(new Rect(0, y, w, Kit.S(18)), "Select a character to see its history.", dim: true, small: true);
                return y + Kit.S(22);
            }
            foreach (var (oci, key, entries, cursor) in timelines)
            {
                Rect head = new Rect(0, y, w, rowH);
                Gfx.Text(new Rect(0, y, w - rowH, rowH), Kit.Fit(StudioCharacterSelection.GetDisplayName(oci), Kit.Body, w - rowH), Kit.Style(Kit.T.FontSize, true), Kit.Text);
                if (Widgets.IconButton(new Rect(w - rowH, y, rowH, rowH), "trash-2", "Forget this character's history", enabled: entries.Count > 0))
                {
                    C.History.Clear(key);
                    return y;
                }
                y += rowH;
                if (entries.Count == 0)
                {
                    Widgets.Label(new Rect(0, y, w, Kit.S(18)), "Nothing yet.", dim: true, small: true);
                    y += Kit.S(22);
                    continue;
                }
                float lineH = Kit.S(24);
                for (int i = entries.Count - 1; i >= 0; i--)
                {
                    var e = entries[i];
                    Rect row = new Rect(0, y, w, lineH);
                    bool cur = i == cursor, after = i > cursor;
                    bool hover = Kit.Hover(row);
                    Rect star = new Rect(w - lineH, y, lineH, lineH);
                    if (Event.current.type == EventType.Repaint)
                    {
                        if (cur) Gfx.Rect(row, Kit.Accent * new Color(1, 1, 1, 0.22f), Kit.S(4));
                        else if (hover) Gfx.Rect(row, Kit.CardHover, Kit.S(4));
                        string time = new DateTime(e.Ticks, DateTimeKind.Utc).ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);
                        Gfx.Text(new Rect(Kit.S(6), y, Kit.S(40), lineH), time, Kit.Small, Kit.TextDim);
                        float tx = Kit.S(48), tw = star.x - tx - Kit.S(4);
                        string text = e.Label + " · " + C.StateName(e.State);
                        Gfx.Text(new Rect(tx, y, tw, lineH), Kit.Fit(text, Kit.Small, tw), Kit.Small, after ? Kit.TextDim : Kit.Text);
                    }
                    if (Widgets.IconButton(star, "star", "Keep this state in the stash"))
                    {
                        C.Stash.Add(StudioCharacterSelection.GetDisplayName(oci) + " · " + C.StateName(e.State), e.State.Clone());
                        C.StashChanged();
                        C.Message("Kept in the stash.");
                    }
                    else if (Widgets.Clicked(row) && !cur)
                    {
                        C.JumpTo(oci, i);
                    }
                    if (hover) Tooltip.Set(row, C.StateName(e.State) + "\nSpeed " + e.State.Speed.ToString("0.00", CultureInfo.InvariantCulture) + (e.State.Paused ? " (paused)" : "")
                                                + "\nFK " + (e.State.Fk ? "on" : "off") + " · IK " + (e.State.Ik ? "on" : "off") + "\nClick: go back to this state");
                    y += lineH;
                }
                y += Kit.S(8);
            }
            return y;
        }
    }
}
