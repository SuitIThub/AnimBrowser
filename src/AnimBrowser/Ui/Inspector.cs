using HS2SandboxPlugin.AnimBrowserNext.Model;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Right column (spec §5.3), laid out as in the Pose Browser: text tabs on top, one tab's content below. Tabs other than Selection are drawn by
    /// their own partial files.</summary>
    internal sealed partial class Inspector
    {
        private readonly AnimBrowserWindow _w;

        public Inspector(AnimBrowserWindow w) => _w = w;

        private AnimController C => _w.C;

        public int Tab
        {
            get => Mathf.Clamp(C.Options.InspectorTab, 0, InspectorTabs.Names.Length - 1);
            set
            {
                C.Options.InspectorTab = value;
                C.SaveOptions();
            }
        }

        /// <summary>The selection changed: the Selection tab comes forward and edit state resets.</summary>
        public void ShowSelection()
        {
            _renaming = null;
            if (Tab != InspectorTabs.Selection) Tab = InspectorTabs.Selection;
        }

        /// <summary>As in the Pose Browser: text tabs across the top, the tab's content scrolls below.</summary>
        public void Draw(Rect r)
        {
            float rowH = Kit.T.RowH;
            int tab = Tab;
            int nt = Widgets.Tabs(new Rect(r.x, r.y, r.width, rowH), InspectorTabs.Names, tab);
            if (nt != tab) Tab = nt;
            Rect body = new Rect(r.x, r.y + rowH + Kit.S(8), r.width, r.height - rowH - Kit.S(8));
            if (nt == InspectorTabs.Selection)
            {
                DrawSelection(body);
                return;
            }
            bool drawn = false;
            switch (nt)
            {
                case InspectorTabs.History: DrawHistoryTab(body, ref drawn); break;
                case InspectorTabs.Controls: DrawControlsTab(body, ref drawn); break;
                case InspectorTabs.Chars: DrawCharsTab(body, ref drawn); break;
                case InspectorTabs.Plugins: DrawPluginsTab(body, ref drawn); break;
            }
            if (!drawn) Widgets.Empty(body, "puzzle", InspectorTabs.Names[nt] + " is not available.");
        }

        partial void DrawControlsTab(Rect body, ref bool drawn);
        partial void DrawCharsTab(Rect body, ref bool drawn);
        partial void DrawHistoryTab(Rect body, ref bool drawn);
        partial void DrawPluginsTab(Rect body, ref bool drawn);

        private readonly System.Collections.Generic.Dictionary<string, float> _tabContentH = new System.Collections.Generic.Dictionary<string, float>();

        /// <summary>Scrolls a tab's content: <paramref name="draw"/> gets the width and the start y, returns the end y.</summary>
        private void Scrolled(Rect body, string id, System.Func<float, float, float> draw)
        {
            if (!_tabContentH.TryGetValue(id, out float h)) h = 400f;
            float scroll = VirtualScroll.Begin(body, id, h);
            try
            {
                float w = VirtualScroll.ContentWidth(body, h);
                float end = draw(w, -scroll);
                _tabContentH[id] = end + scroll + Kit.S(8);
            }
            finally
            {
                VirtualScroll.End();
            }
        }
    }
}
