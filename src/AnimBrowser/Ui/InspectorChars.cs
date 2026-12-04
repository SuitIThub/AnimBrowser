using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Chars tab: the character priority list (shared with the Pose Browser, v1 file). Cards give their female
    /// roles to the female slots and male roles to the male slots in this order (spec §7.2).</summary>
    internal sealed partial class Inspector
    {
        partial void DrawCharsTab(Rect body, ref bool drawn)
        {
            drawn = true;
            Scrolled(body, "ab_insp_chars", DrawChars);
        }

        private float DrawChars(float w, float y)
        {
            float rowH = Kit.T.RowH;
            var cfg = C.CharacterConfig;
            Gfx.Text(new Rect(0, y, w, Kit.S(70)),
                "Order used when a card is applied: its female roles go to the female slots, its male roles to the male slots, in this order. "
                + "Without a list the order of the Studio selection counts. A card with more roles than characters takes turns on every click.",
                Kit.Style(Kit.T.FontSizeSmall, false, TextAnchor.UpperLeft, wrap: true), Kit.TextDim);
            y += Kit.S(74);
            if (Widgets.Button(new Rect(0, y, w, rowH), "Load characters from the scene", "refresh-cw"))
            {
                cfg.LoadFromScene(StudioCharacterSelection.GetSceneCharacters());
                cfg.SaveToDisk();
            }
            y += rowH + Kit.S(8);
            var slots = cfg.Priority;
            if (slots.Count == 0)
            {
                Widgets.Label(new Rect(0, y, w, Kit.S(18)), "No characters in the list yet.", dim: true, small: true);
                return y + Kit.S(22);
            }
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                int idx = i;
                Rect row = new Rect(0, y, w, Kit.S(26));
                bool inScene = s.TryResolveInScene(out _);
                if (Event.current.type == EventType.Repaint)
                {
                    Gfx.Rect(row, Kit.CardBg, Kit.T.RadiusChip);
                    Gfx.Text(new Rect(Kit.S(8), y, Kit.S(18), row.height), (i + 1).ToString(), Kit.Small, Kit.TextDim);
                    Gfx.Text(new Rect(Kit.S(26), y, w - Kit.S(148), row.height), Kit.Fit(s.DisplayName, Kit.Body, w - Kit.S(148)), Kit.Body, inScene ? Kit.Text : Kit.TextDim);
                }
                float bx = w - Kit.S(120);
                if (Widgets.Button(new Rect(bx, y + Kit.S(2), Kit.S(26), Kit.S(22)), s.IsFemale ? "F" : "M", null, ButtonKind.Ghost, tooltip: "Switch female/male slot"))
                {
                    cfg.ToggleSlotGender(idx);
                    cfg.SaveToDisk();
                }
                if (Widgets.IconButton(new Rect(bx + Kit.S(28), y + Kit.S(2), Kit.S(22), Kit.S(22)), "arrow-up", "Earlier", enabled: i > 0)) { cfg.MoveSlot(idx, -1); cfg.SaveToDisk(); }
                if (Widgets.IconButton(new Rect(bx + Kit.S(52), y + Kit.S(2), Kit.S(22), Kit.S(22)), "arrow-down", "Later", enabled: i < slots.Count - 1)) { cfg.MoveSlot(idx, 1); cfg.SaveToDisk(); }
                if (Widgets.IconButton(new Rect(bx + Kit.S(78), y + Kit.S(2), Kit.S(22), Kit.S(22)), "x", "Remove")) { cfg.RemoveSlot(idx); cfg.SaveToDisk(); }
                y += Kit.S(28);
            }
            if (Widgets.Button(new Rect(0, y + Kit.S(4), w, rowH), "Remove characters not in the scene", "trash-2", ButtonKind.Ghost))
            {
                cfg.RemoveSlotsNotInScene();
                cfg.SaveToDisk();
            }
            return y + rowH + Kit.S(8);
        }
    }
}
