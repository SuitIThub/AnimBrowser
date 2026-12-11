using System;
using System.Collections.Generic;
using System.IO;
using HS2SandboxPlugin.AnimBrowserNext.Model.Capture;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using UnityEngine;
using HS2SandboxPlugin;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Plays a tile's hover animation (spec 2026-12-04). Only the hovered tile's sheet is loaded; the current
    /// frame is copied into one small render texture when it changes, so drawing it is an ordinary rounded picture.
    /// Tiles without a usable sheet are remembered until <see cref="Forget"/>, so a hover costs no file check per frame.</summary>
    internal sealed class SheetPlayer
    {
        private string? _key;
        private Texture2D? _sheet;
        private SheetMeta? _meta;
        private Texture2D? _frame;
        private int _shown = -1, _lastFrame = -10;
        private float _start;
        private readonly HashSet<string> _none = new HashSet<string>();

        /// <summary>The current frame of <paramref name="e"/>'s hover animation, or null when it has none.</summary>
        public Texture? Frame(Entry e)
        {
            if (_none.Contains(e.Key)) return null;
            if (_key != e.Key && !Load(e)) return null;
            return Current();
        }

        /// <summary>Takes over a sheet recorded in memory (the Smart capture preview); the player destroys it.</summary>
        public void Adopt(string key, Texture2D sheet, SheetMeta meta)
        {
            Release();
            _key = key;
            _sheet = sheet;
            _meta = meta;
            _start = Time.unscaledTime;
        }

        public bool Loaded => _sheet != null && _meta != null;

        /// <summary>The current frame of the loaded sheet.</summary>
        public Texture? Current()
        {
            if (_sheet == null || _meta == null) return null;
            if (Time.frameCount - _lastFrame > 2) _start = Time.unscaledTime; // a new hover starts at the beginning
            _lastFrame = Time.frameCount;
            int i = _meta.FrameAt(Time.unscaledTime - _start);
            if (i != _shown || _frame == null)
            {
                // a plain texture like the tile pictures: a render texture is drawn with another colour space by
                // the UI (darker, more saturated) and a blit filters the frame once more
                if (_frame == null)
                    _frame = new Texture2D(_meta.FrameW, _meta.FrameH, TextureFormat.RGB24, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                int c = i % _meta.Cols, r = i / _meta.Cols;
                _frame.SetPixels(_sheet.GetPixels(c * _meta.FrameW, (_meta.Rows - 1 - r) * _meta.FrameH, _meta.FrameW, _meta.FrameH));
                _frame.Apply(false);
                _shown = i;
            }
            return _frame;
        }

        public bool Has(Entry e) => !_none.Contains(e.Key) && (_key == e.Key ? _sheet != null : File.Exists(ThumbPaths.SheetMetaPathFor(e)));

        public void Forget(string key)
        {
            _none.Remove(key);
            if (_key == key) Release();
        }

        public void ForgetAll()
        {
            _none.Clear();
            Release();
        }

        private bool Load(Entry e)
        {
            Release();
            _key = e.Key;
            try
            {
                string metaPath = ThumbPaths.SheetMetaPathFor(e), path = ThumbPaths.SheetPathFor(e);
                if (!File.Exists(metaPath) || !File.Exists(path)) { _none.Add(e.Key); return false; }
                var meta = SheetMeta.Parse(File.ReadAllText(metaPath));
                if (meta == null) { _none.Add(e.Key); return false; }
                var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (!tex.LoadImage(File.ReadAllBytes(path)) || tex.width < meta.Cols * meta.FrameW || tex.height < meta.Rows * meta.FrameH)
                {
                    UnityEngine.Object.Destroy(tex);
                    _none.Add(e.Key);
                    return false;
                }
                tex.wrapMode = TextureWrapMode.Clamp;
                _sheet = tex;
                _meta = meta;
                _shown = -1;
                _start = Time.unscaledTime;
                return true;
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning("AnimBrowser: hover animation of " + e.Key + ": " + ex.Message);
                _none.Add(e.Key);
                return false;
            }
        }

        public void Release()
        {
            if (_frame != null) { UnityEngine.Object.Destroy(_frame); _frame = null; }
            _shown = -1;
            if (_sheet != null) UnityEngine.Object.Destroy(_sheet);
            _sheet = null;
            _meta = null;
            _key = null;
        }
    }
}
