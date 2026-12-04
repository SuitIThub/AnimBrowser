using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Plugins tab: what the Anim Browser does together with other plugins (XUnity Auto Translator).</summary>
    internal sealed partial class Inspector
    {
        partial void DrawPluginsTab(Rect body, ref bool drawn)
        {
            drawn = true;
            Scrolled(body, "ab_insp_plugins", DrawPlugins);
        }

        private float DrawPlugins(float w, float y)
        {
            float rowH = Kit.T.RowH;
            Rect helpR = new Rect(w - rowH, y, rowH, rowH);
            Widgets.Section(new Rect(0, y, helpR.x - Kit.S(4), rowH), "XUNITY AUTO TRANSLATOR");
            if (Widgets.IconButton(helpR, "circle-help", "Handbook: plugins")) _w.OpenHelp(Model.Help.HelpTopics.Plugins);
            y += rowH + Kit.S(4);
            bool has = StudioAutoTranslation.IsAvailable;
            Widgets.Label(new Rect(0, y, w, Kit.S(36)),
                has ? "Installed. Japanese animation and category names are sent to it once and kept in the browser's own cache."
                    : "Not installed. Names show as the game has them; the translation cache from earlier is still used.",
                dim: true, small: true);
            y += Kit.S(40);
            if (AnimBrowserConfig.AutoTranslate is { } at)
            {
                bool v = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Translate new names", at.Value, has,
                    has ? "Ask the translator for names that are not in the cache yet." : "Needs XUnity Auto Translator.");
                if (v != at.Value) at.Value = v;
                y += Kit.S(26);
            }
            bool shown = C.Options.ShowTranslated;
            bool s = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Show translated names", shown, true,
                "Off: the original names. Your own renames always win.");
            if (s != shown) C.SetShowTranslated(s);
            y += Kit.S(30);
            return y;
        }
    }
}
