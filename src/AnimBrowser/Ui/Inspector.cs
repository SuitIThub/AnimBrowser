using HS2SandboxPlugin.AnimBrowserNext.Model;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Right column (spec §5.3): icon tabs on top, one tab's content below. Tabs other than Selection are drawn by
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
            if (Tab != InspectorTabs.Selection && Tab != InspectorTabs.Tags) Tab = InspectorTabs.Selection;
        }

        public void Draw(Rect r)
        {
            var t = Kit.T;
            if (Event.current.type == EventType.Repaint) Gfx.Rect(r, Kit.PanelBg * new Color(1, 1, 1, t.PanelAlpha), t.RadiusPanel);
            Rect inner = new Rect(r.x + Kit.S(8), r.y + Kit.S(8), r.width - Kit.S(16), r.height - Kit.S(16));
            float s = t.RowH;
            int n = InspectorTabs.Names.Length;
            float w = Mathf.Min(s + Kit.S(4), (inner.width - (n - 1) * Kit.S(2)) / n);
            for (int i = 0; i < n; i++)
            {
                Rect b = new Rect(inner.x + i * (w + Kit.S(2)), inner.y, w, s);
                if (Widgets.IconButton(b, InspectorTabs.Icons[i], InspectorTabs.Names[i], Tab == i)) Tab = i;
            }
            float titleX = inner.x + n * (w + Kit.S(2)) + Kit.S(6);
            if (inner.xMax - titleX > Kit.S(40))
                Gfx.Text(new Rect(titleX, inner.y, inner.xMax - titleX, s), Kit.Fit(InspectorTabs.Names[Tab], Kit.Title, inner.xMax - titleX), Kit.Title, Kit.Text);
            Rect body = new Rect(inner.x, inner.y + s + Kit.S(8), inner.width, inner.height - s - Kit.S(8));
            if (Event.current.type == EventType.Repaint) Gfx.Line(new Rect(inner.x, body.y - Kit.S(4), inner.width, 1), Kit.Border);
            if (Tab == InspectorTabs.Selection)
            {
                DrawSelection(body);
                return;
            }
            bool drawn = false;
            switch (Tab)
            {
                case InspectorTabs.Controls: DrawControlsTab(body, ref drawn); break;
                case InspectorTabs.Chars: DrawCharsTab(body, ref drawn); break;
                case InspectorTabs.History: DrawHistoryTab(body, ref drawn); break;
                case InspectorTabs.Tags: DrawTagsTab(body, ref drawn); break;
                case InspectorTabs.Plugins: DrawPluginsTab(body, ref drawn); break;
            }
            if (!drawn) Widgets.Empty(body, InspectorTabs.Icons[Tab], InspectorTabs.Names[Tab] + " is not available yet.");
        }

        partial void DrawControlsTab(Rect body, ref bool drawn);
        partial void DrawCharsTab(Rect body, ref bool drawn);
        partial void DrawHistoryTab(Rect body, ref bool drawn);
        partial void DrawTagsTab(Rect body, ref bool drawn);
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
