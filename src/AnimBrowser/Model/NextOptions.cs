using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;

namespace HS2SandboxPlugin.AnimBrowserNext.Model
{
    /// <summary>Inspector tabs (spec §5).</summary>
    public static class InspectorTabs
    {
        // the Pose Browser's layout: text tabs; tag management is the "Tag categories" dialog
        public const int Selection = 0, History = 1, Controls = 2, Chars = 3, Plugins = 4;
        public const int Layout = 2;
        public static readonly string[] Names = { "Selection", "History", "Controls", "Chars", "Plugins" };

        /// <summary>Tab index saved by layout 1 (Selection, Controls, Chars, History, Tags, Plugins) → layout 2.</summary>
        public static int Migrate(int oldTab) => oldTab switch
        {
            1 => Controls,
            2 => Chars,
            3 => History,
            5 => Plugins,
            _ => Selection
        };
    }

    /// <summary>UI state of the Anim Browser (<c>anim_browser_options.json</c>). Hotkeys and general options stay in the
    /// BepInEx config.</summary>
    public sealed class NextOptions
    {
        public int Preset;
        public string AccentHex = "E0A040";
        public float UiScale = 1f;
        public float RowHeight = 150f;
        public float LeftW = 250f, RightW = 290f;
        public bool LeftCollapsed, RightCollapsed;
        public float X = 160f, Y = 90f, W = 1100f, H = 760f;
        public int InspectorTab;
        public int Sort;
        public bool OriginalView;
        public bool ShowTranslated = true;
        public bool HoverPreview = true;
        public string SelectedNode = "";
        public readonly HashSet<string> Expanded = new HashSet<string>(StringComparer.Ordinal);
        public bool StashFloating;
        public float StashX = 200f, StashY = 200f, StashW = 280f, StashH = 380f;
        public bool Minimized;
        public float LogoX = -1f, LogoY = -1f;
        public bool ControlsFloating;
        public bool StashRemoveAfterApply;
        public bool ControlsByProximity = true;
        public float ControlsX = 240f, ControlsY = 160f, ControlsW = 320f, ControlsH = 460f;

        public string ToJson()
        {
            var sb = new StringBuilder("{");
            void N(string k, double v) => sb.Append(MiniJson.Quote(k)).Append(':').Append(MiniJson.Num(v)).Append(',');
            void B(string k, bool v) => sb.Append(MiniJson.Quote(k)).Append(':').Append(v ? "true" : "false").Append(',');
            void S(string k, string v) => sb.Append(MiniJson.Quote(k)).Append(':').Append(MiniJson.Quote(v)).Append(',');
            sb.Append("\"version\":1,");
            N("preset", Preset);
            S("accent", AccentHex);
            N("uiScale", UiScale);
            N("rowHeight", RowHeight);
            N("leftW", LeftW);
            N("rightW", RightW);
            B("leftCollapsed", LeftCollapsed);
            B("rightCollapsed", RightCollapsed);
            N("x", X);
            N("y", Y);
            N("w", W);
            N("h", H);
            N("inspectorTab", InspectorTab);
            N("tabLayout", InspectorTabs.Layout);
            N("sort", Sort);
            B("originalView", OriginalView);
            B("showTranslated", ShowTranslated);
            B("hoverPreview", HoverPreview);
            S("selectedNode", SelectedNode);
            sb.Append("\"expanded\":[").Append(string.Join(",", Expanded.OrderBy(x => x, StringComparer.Ordinal).Select(MiniJson.Quote).ToArray())).Append("],");
            B("stashFloating", StashFloating);
            N("stashX", StashX);
            N("stashY", StashY);
            N("stashW", StashW);
            N("stashH", StashH);
            B("minimized", Minimized);
            N("logoX", LogoX);
            N("logoY", LogoY);
            B("controlsFloating", ControlsFloating);
            B("stashRemoveAfterApply", StashRemoveAfterApply);
            B("controlsByProximity", ControlsByProximity);
            N("controlsX", ControlsX);
            N("controlsY", ControlsY);
            N("controlsW", ControlsW);
            N("controlsH", ControlsH);
            sb.Length--;
            return sb.Append('}').ToString();
        }

        public static NextOptions FromJson(string? json)
        {
            var o = new NextOptions();
            if (json == null || !MiniJson.TryParse(json, out var root) || !(MiniJson.Obj(root) is { } d)) return o;
            float F(string k, float def) => (float)MiniJson.GetNum(d, k, def);
            o.Preset = (int)MiniJson.GetNum(d, "preset", 0);
            if (o.Preset < 0 || o.Preset > 2) o.Preset = 0;
            string? acc = MiniJson.GetString(d, "accent");
            if (acc != null && acc.Length == 6) o.AccentHex = acc;
            o.UiScale = Clamp(F("uiScale", o.UiScale), 0.5f, 3f);
            o.RowHeight = Clamp(F("rowHeight", o.RowHeight), 60f, 480f);
            o.LeftW = Clamp(F("leftW", o.LeftW), 140f, 800f);
            o.RightW = Clamp(F("rightW", o.RightW), 180f, 900f);
            o.LeftCollapsed = MiniJson.GetBool(d, "leftCollapsed");
            o.RightCollapsed = MiniJson.GetBool(d, "rightCollapsed");
            o.X = F("x", o.X);
            o.Y = F("y", o.Y);
            o.W = Clamp(F("w", o.W), 300f, 10000f);
            o.H = Clamp(F("h", o.H), 240f, 10000f);
            o.InspectorTab = (int)MiniJson.GetNum(d, "inspectorTab", 0);
            if ((int)MiniJson.GetNum(d, "tabLayout", 1) < InspectorTabs.Layout) o.InspectorTab = InspectorTabs.Migrate(o.InspectorTab);
            if (o.InspectorTab < 0 || o.InspectorTab >= InspectorTabs.Names.Length) o.InspectorTab = InspectorTabs.Selection;
            o.Sort = (int)MiniJson.GetNum(d, "sort", 0);
            if (!Enum.IsDefined(typeof(SortMode), o.Sort)) o.Sort = (int)SortMode.Mod;
            o.OriginalView = MiniJson.GetBool(d, "originalView");
            o.ShowTranslated = MiniJson.GetBool(d, "showTranslated", true);
            o.HoverPreview = MiniJson.GetBool(d, "hoverPreview", true);
            o.SelectedNode = MiniJson.GetString(d, "selectedNode") ?? "";
            foreach (var x in MiniJson.GetList(d, "expanded").OfType<string>()) o.Expanded.Add(x);
            o.StashFloating = MiniJson.GetBool(d, "stashFloating");
            o.StashX = F("stashX", o.StashX);
            o.StashY = F("stashY", o.StashY);
            o.StashW = Clamp(F("stashW", o.StashW), 200f, 2000f);
            o.StashH = Clamp(F("stashH", o.StashH), 200f, 3000f);
            o.Minimized = MiniJson.GetBool(d, "minimized");
            o.LogoX = F("logoX", -1f);
            o.LogoY = F("logoY", -1f);
            o.ControlsFloating = MiniJson.GetBool(d, "controlsFloating");
            o.StashRemoveAfterApply = MiniJson.GetBool(d, "stashRemoveAfterApply");
            o.ControlsByProximity = MiniJson.GetBool(d, "controlsByProximity", true);
            o.ControlsX = F("controlsX", o.ControlsX);
            o.ControlsY = F("controlsY", o.ControlsY);
            o.ControlsW = Clamp(F("controlsW", o.ControlsW), 200f, 2000f);
            o.ControlsH = Clamp(F("controlsH", o.ControlsH), 200f, 3000f);
            return o;
        }

        private static float Clamp(float v, float min, float max) => float.IsNaN(v) ? min : v < min ? min : v > max ? max : v;
    }
}
