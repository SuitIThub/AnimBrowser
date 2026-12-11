using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Capture;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using Studio;
using UnityEngine;
#if HS2 || AI
using HS2SandboxPlugin.AnimBrowserNext.Integration.Capture;
#endif

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Live preview in the Smart Capture start view: the shot of one chosen tile exactly as the run would take
    /// it, re-rendered when a camera setting changes; previous / next steps through the tiles. The scene snapshot is
    /// taken when the preview opens and put back when it closes (or before the run starts).</summary>
    internal sealed partial class AnimController
    {
        public Texture2D? CapturePreviewImage { get; private set; }
        public string CapturePreviewCaption { get; private set; } = "";
        public bool CapturePreviewBusy { get; private set; }

        /// <summary>The preview also records the hover animation and plays it (slower: one cycle per render).</summary>
        public bool CapturePreviewAnimate
        {
            get => _previewAnimate;
            set
            {
                if (_previewAnimate == value) return;
                _previewAnimate = value;
                if (!value) W.PreviewSheets.Release();
                CapturePreviewDirty(0f);
            }
        }
        private bool _previewAnimate;

#if HS2 || AI
        private sealed class PreviewState
        {
            public AnimSceneSnapshot Snap = null!;
            public List<OCIChar> Selected = null!;
            public string SelectionKey = "";
            public List<Entry> Jobs = new List<Entry>();
            public int Index;
            public readonly MeasuredEntry Measured = new MeasuredEntry();
            public int Token;
            public float DueAt = -1f;
            public Coroutine? Routine;
        }

        private PreviewState? _preview;
        private int _previewHeartbeat;
        private float _previewHeartbeatAt;
        private const int PreviewLongSide = 384;

        public bool CapturePreviewActive => _preview != null;

        /// <summary>Called by the start view every frame it is drawn; a preview without its view is ended.</summary>
        public void CapturePreviewHeartbeat()
        {
            _previewHeartbeat = Time.frameCount;
            _previewHeartbeatAt = Time.realtimeSinceStartup;
        }

        /// <summary>Opens the preview, or updates its tiles (scope / chosen classes changed). A changed character selection
        /// starts over from a new snapshot.</summary>
        public void BeginCapturePreview(IReadOnlyList<Entry> scope, ISet<CaptureClass> chosen)
        {
            if (SmartCaptureActive || W.CaptureBusy) return;
            RefreshCharacters();
            var selected = _selectedChars.Where(c => c != null).ToList();
            string selKey = string.Join(",", selected.Select(CharKey).OrderBy(k => k, StringComparer.Ordinal).ToArray());
            if (_preview != null && _preview.SelectionKey != selKey) EndCapturePreview();
            if (selected.Count == 0)
            {
                CapturePreviewCaption = "Select the character(s) in Studio for a preview.";
                return;
            }
            if (_preview == null)
            {
                CharacterMeasure.ClearCache();
                _preview = new PreviewState
                {
                    Selected = selected,
                    SelectionKey = selKey,
                    Snap = AnimSceneSnapshot.Take(SceneCharacters(), selected, SpeedBeforePause)
                };
            }
            var p = _preview;
            string? current = p.Index < p.Jobs.Count ? p.Jobs[p.Index].Key : null;
            var plan = PlanCapture(scope);
            var byKey = scope.GroupBy(e => e.Key).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
            p.Jobs = plan.Chosen(chosen).Where(j => byKey.ContainsKey(j.Key)).Select(j => byKey[j.Key]).ToList();
            int keep = current == null ? -1 : p.Jobs.FindIndex(e => e.Key == current);
            p.Index = keep >= 0 ? keep : 0;
            CapturePreviewHeartbeat();
            CapturePreviewDirty(0f);
        }

        public void CapturePreviewStep(int delta)
        {
            var p = _preview;
            if (p == null || p.Jobs.Count == 0) return;
            p.Index = ((p.Index + delta) % p.Jobs.Count + p.Jobs.Count) % p.Jobs.Count;
            CapturePreviewDirty(0f);
        }

        /// <summary>Re-render after <paramref name="delay"/> s (sliders call this while dragging).</summary>
        public void CapturePreviewDirty(float delay = 0.25f)
        {
            if (_preview != null) _preview.DueAt = Time.realtimeSinceStartup + delay;
        }

        /// <summary>Closes the preview and puts the scene back.</summary>
        public void EndCapturePreview()
        {
            var p = _preview;
            if (p == null) return;
            _preview = null;
            p.Token++;
            if (p.Routine != null)
            {
                // stop at once: a render half-way would otherwise go on changing the scene after the restore
                try { W.StopCoroutine(p.Routine); }
                catch (Exception) { /* already finished */ }
                p.Routine = null;
            }
            CapturePreviewBusy = false;
            CapturePreviewCaption = "";
            _previewAnimate = false;
            W.PreviewSheets.Release();
            p.Snap.Restore();
            CharacterMeasure.ClearCache();
        }

        private void CapturePreviewTick(float now)
        {
            var p = _preview;
            if (p == null) return;
            // view gone (frames and time: Studio in the background runs at ~1 fps)
            if (Time.frameCount - _previewHeartbeat > 2 && now - _previewHeartbeatAt > 0.5f) { EndCapturePreview(); return; }
            if (p.DueAt < 0 || now < p.DueAt || CapturePreviewBusy) return;
            p.DueAt = -1f;
            p.Routine = W.StartCoroutine(PreviewRender(p, ++p.Token));
        }

        private IEnumerator PreviewRender(PreviewState p, int token)
        {
            if (p.Jobs.Count == 0)
            {
                CapturePreviewCaption = "Nothing to capture with these choices.";
                yield break;
            }
            CapturePreviewBusy = true;
            try
            {
                var e = p.Jobs[p.Index];
                var res = new ShotResult { WantSheet = _previewAnimate };
                IEnumerator shoot = ShootEntry(e, p.Selected, p.Snap, PreviewLongSide, false, () => _preview != p || p.Token != token, res, p.Measured);
                while (shoot.MoveNext()) yield return shoot.Current;
                if (_preview != p || p.Token != token) yield break;
                if (res.Png != null)
                {
                    if (CapturePreviewImage == null) CapturePreviewImage = new Texture2D(2, 2, TextureFormat.RGB24, false);
                    CapturePreviewImage.LoadImage(res.Png);
                }
                if (res.SheetJpg != null && res.Sheet != null)
                {
                    var sheet = new Texture2D(2, 2, TextureFormat.RGB24, false);
                    if (sheet.LoadImage(res.SheetJpg)) W.PreviewSheets.Adopt(e.Key, sheet, res.Sheet);
                    else UnityEngine.Object.Destroy(sheet);
                }
                else W.PreviewSheets.Release();
                CapturePreviewCaption = (p.Index + 1) + " / " + p.Jobs.Count + " · " + NameOf(e) + (res.Png != null ? "" : ": " + (res.Error ?? "no picture"));
            }
            finally
            {
                if (_preview == p && p.Token == token) CapturePreviewBusy = false;
            }
        }
#else
        public bool CapturePreviewActive => false;
        public void CapturePreviewHeartbeat() { }
        public void BeginCapturePreview(IReadOnlyList<Entry> scope, ISet<CaptureClass> chosen) { }
        public void CapturePreviewStep(int delta) { }
        public void CapturePreviewDirty(float delay = 0.25f) { }
        public void EndCapturePreview() { }
        private void CapturePreviewTick(float now) { }
#endif
    }
}
