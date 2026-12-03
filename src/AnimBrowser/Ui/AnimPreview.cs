using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Stick-figure hover preview (spec §8.3): reuses v1's off-screen preview stage. A card becomes a v1 display
    /// group (one figure per role, phases cycling), a single animation one figure. Hover is debounced so passing the
    /// mouse over tiles does not load clips.</summary>
    internal sealed class AnimPreview : IDisposable
    {
        private const float Debounce = 0.15f;
        private readonly AnimBrowserWindow _w;
        private AnimPreviewStage? _stage;
        private string _pending = "", _shown = "";
        private float _pendingSince;
        private Entry? _pendingEntry;
        private int _hoverFrame = -1;

        public AnimPreview(AnimBrowserWindow w) => _w = w;

        public Texture? Texture => _stage != null && _stage.IsActive && _stage.State == AnimPreviewStageState.Ready ? _stage.OutputTexture : null;
        public bool Loading => _stage != null && _stage.IsActive && _stage.State == AnimPreviewStageState.Loading;
        public string ShownKey => _shown;

        /// <summary>Called by a tile every frame the mouse is over it.</summary>
        public void Hover(Entry e)
        {
            if (!_w.C.Options.HoverPreview) return;
            _hoverFrame = Time.frameCount;
            if (e.Key == _pending) return;
            _pending = e.Key;
            _pendingEntry = e;
            _pendingSince = Time.realtimeSinceStartup;
        }

        public void Tick()
        {
            bool hovering = Time.frameCount - _hoverFrame <= 2;
            if (!hovering || !_w.C.Options.HoverPreview)
            {
                if (_shown.Length > 0 || _pending.Length > 0) Clear();
                return;
            }
            if (_pending != _shown && _pendingEntry is { } e && Time.realtimeSinceStartup - _pendingSince >= Debounce)
            {
                _shown = _pending;
                try
                {
                    EnsureStage();
                    _stage!.SetTarget(ToLegacy(e));
                }
                catch (Exception ex)
                {
                    SandboxServices.Log.LogWarning("AnimBrowser: hover preview failed: " + ex.Message);
                }
            }
        }

        public void Clear()
        {
            _pending = _shown = "";
            _pendingEntry = null;
            try { _stage?.ClearTarget(); }
            catch (Exception) { /* stage already gone */ }
        }

        private void EnsureStage()
        {
            if (_stage != null) return;
            var go = new GameObject("AnimBrowserNextPreview");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _stage = go.AddComponent<AnimPreviewStage>();
        }

        private AnimDisplayEntry ToLegacy(Entry e)
        {
            var c = _w.C;
            AnimGridItem Item(AnimRef r)
            {
                var a = c.Snapshot?.Find(r);
                return new AnimGridItem(r.Group, r.Category, r.No, a?.Name ?? r.Key, a?.Sort ?? 0, a?.MainGame ?? false, a?.StudioListed ?? true);
            }
            if (e.Card == null) return AnimDisplayEntry.ForSingle(Item(e.Single!.Value));
            var g = new AnimDisplayGroup { Id = e.Card.Id, Name = c.NameOf(e) };
            foreach (var m in e.Card.Members)
                g.Slots.Add(new AnimGroupSlot { Item = Item(m.Ref), Phase = (AnimPhase)(int)m.Phase, Gender = (AnimGender)(int)m.Gender, GenderOrdinal = m.Ordinal });
            var order = new[] { Phase.In, Phase.Loop, Phase.Out };
            foreach (var p in order)
                if (e.Card.Members.Any(m => m.Phase == p)) g.Phases.Add((AnimPhase)(int)p);
            g.HasPhases = g.Phases.Count > 1;
            g.MainPhase = g.Phases.Contains(AnimPhase.Loop) ? AnimPhase.Loop : g.Phases.FirstOrDefault();
            g.HasGenders = e.Card.Members.Any(m => m.Gender != Gender.Unknown);
            var seen = new HashSet<(Gender, int)>();
            foreach (var m in e.Card.Members)
                if (m.Gender != Gender.Unknown && seen.Add((m.Gender, m.Ordinal)))
                    g.GenderParticipants.Add(new AnimGroupSlot { Item = Item(m.Ref), Gender = (AnimGender)(int)m.Gender, GenderOrdinal = m.Ordinal });
            return AnimDisplayEntry.ForGroup(g);
        }

        public void Dispose()
        {
            if (_stage != null) UnityEngine.Object.Destroy(_stage.gameObject);
            _stage = null;
        }
    }
}
