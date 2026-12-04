using HS2SandboxPlugin.AnimBrowserNext.Model.Help;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>"Tag categories" dialog (⋯ menu), as in the Pose Browser: every tag by category with its use count;
    /// rename, move, delete tags; new, rename, order categories and "fits anywhere".</summary>
    internal sealed partial class Dialogs
    {
        public void ShowTagCategories()
        {
            _viewH = 200f;
            OpenCustom("Tag categories", 460, 600, DrawTagCategories);
        }

        private float DrawTagCategories(Rect body)
        {
            if (HelpButton(body, HelpTopics.Search)) return 0;
            float rowH = Kit.T.RowH;
            Rect list = new Rect(body.x, body.y, body.width, body.height - rowH - Kit.S(10));
            ScrollBody(list, "ab_cats", (w, y) =>
            {
                Gfx.Text(new Rect(0, y, w, Kit.S(44)), "Tags of one category are OR-ed, categories are AND-ed. Optional “fits anywhere”: a tile without any tag of that category then matches all of them.", Wrap(), Kit.TextDim);
                y += Kit.S(48);
                return _w.InspectorPanel.DrawTagManager(w, y);
            });
            return CloseButton(body) ? -1 : 0;
        }
    }
}
