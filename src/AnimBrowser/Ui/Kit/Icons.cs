using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Lucide icons from the embedded atlas (<c>assets/ab-icons.png/.json</c>, built by scripts/IconAtlas).
    /// White glyphs, tinted at draw time. The atlas holds every icon pre-rendered at each pixel size the UI uses; an icon
    /// is drawn 1:1 from the block of its size, on whole screen pixels — scaling a large glyph down smears thin strokes.</summary>
    internal static class Icons
    {
        private static Texture2D? _atlas;
        private static readonly Dictionary<string, int> _index = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly HashSet<string> _warned = new HashSet<string>(StringComparer.Ordinal);
        private static (int S, int Y, int Cols)[] _blocks = new (int, int, int)[0];
        private static float _w, _h;
        private static bool _loaded;

        public static bool Has(string name)
        {
            EnsureLoaded();
            return _index.ContainsKey(name);
        }

        public static void Draw(Rect r, string name, Color tint)
        {
            if (Event.current.type != EventType.Repaint) return;
            EnsureLoaded();
            if (_atlas == null || _blocks.Length == 0) return;
            if (!_index.TryGetValue(name, out int i))
            {
                if (_warned.Add(name)) SandboxServices.Log.LogWarning("AnimBrowser: missing icon '" + name + "'");
                return;
            }
            // GUI coordinates are screen pixels here unless a GUI.matrix scales them
            float scale = Mathf.Abs(GUI.matrix.m00) > 0.0001f ? Mathf.Abs(GUI.matrix.m00) : 1f;
            float want = Mathf.Min(r.width, r.height) * scale;
            var b = Pick(Mathf.RoundToInt(want));
            float side = b.S / scale;
            // centre on the requested rect, then snap the top-left corner to a whole screen pixel
            Vector2 pos = new Vector2(r.center.x - side * 0.5f, r.center.y - side * 0.5f);
            Vector2 screen = GUIUtility.GUIToScreenPoint(pos);
            Vector2 snapped = new Vector2(Mathf.Round(screen.x), Mathf.Round(screen.y));
            pos += (snapped - screen) / scale;
            float x = (i % b.Cols) * b.S, y = b.Y + (i / b.Cols) * b.S;
            var uv = new Rect(x / _w, 1f - (y + b.S) / _h, b.S / _w, b.S / _h);
            Color prev = GUI.color;
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(new Rect(pos.x, pos.y, side, side), _atlas, uv, true);
            GUI.color = prev;
        }

        /// <summary>The block of exactly this size, else the nearest larger (else the largest).</summary>
        private static (int S, int Y, int Cols) Pick(int px)
        {
            foreach (var b in _blocks)
                if (b.S >= px) return b;
            return _blocks[_blocks.Length - 1];
        }

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                string prefix = asm.GetName().Name;
                byte[]? png = ReadResource(asm, prefix + ".ab-icons.png");
                byte[]? json = ReadResource(asm, prefix + ".ab-icons.json");
                if (png == null || json == null)
                {
                    SandboxServices.Log.LogWarning("AnimBrowser: icon atlas resources missing");
                    return;
                }
                // no mipmaps: every size is drawn 1:1; point filtering keeps the rendered pixels exactly
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                tex.LoadImage(png, true);
                _atlas = tex;
                _w = tex.width;
                _h = tex.height;
                ParseJson(System.Text.Encoding.UTF8.GetString(json));
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning("AnimBrowser: icon atlas failed: " + ex.Message);
            }
        }

        private static byte[]? ReadResource(Assembly asm, string name)
        {
            using var s = asm.GetManifestResourceStream(name);
            if (s == null) return null;
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            return ms.ToArray();
        }

        // {"width":1024,"height":2461,"sizes":[[size,y,cols],...],"icons":["name",...]}
        private static void ParseJson(string j)
        {
            var blocks = new List<(int, int, int)>();
            int si = j.IndexOf("\"sizes\":[", StringComparison.Ordinal);
            int ii = j.IndexOf("\"icons\":[", StringComparison.Ordinal);
            if (si < 0 || ii < 0) return;
            foreach (Match m in Regex.Matches(j.Substring(si, ii - si), @"\[(\d+),(\d+),(\d+)\]"))
                blocks.Add((int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)));
            blocks.Sort((a, b) => a.Item1.CompareTo(b.Item1));
            _blocks = blocks.ToArray();
            int n = 0;
            foreach (Match m in Regex.Matches(j.Substring(ii), "\"([^\"]+)\""))
            {
                if (m.Groups[1].Value == "icons") continue;
                _index[m.Groups[1].Value] = n++;
            }
        }
    }
}
