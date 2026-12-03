using System;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.Text
{
    /// <summary>One rule for every name the browser shows (spec §7.5): the user's rename, else the cached translation,
    /// else a live translation (stored once it is a real one), else the original. Translator results that just hand
    /// the source back are never stored, so a later attempt can still succeed.</summary>
    public sealed class NameResolver
    {
        private readonly TranslationCache? _cache;
        private readonly Func<string, string?>? _rename;

        /// <summary>Live translator (AutoTranslator); returns null/source while it has no result yet.</summary>
        public Func<string, string?>? Live;

        /// <summary>Off = originals everywhere (renames still apply: they are the user's own words).</summary>
        public bool ShowTranslated = true;

        /// <summary>Raised when a new translation was stored (the UI rebuilds names).</summary>
        public event Action? Learned;

        public NameResolver(TranslationCache? cache, Func<string, string?>? rename)
        {
            _cache = cache;
            _rename = rename;
        }

        public TranslationCache? Cache => _cache;

        public string Display(string? original)
        {
            string o = original ?? "";
            if (!ShowTranslated || !TranslationCache.HasCjk(o)) return o;
            if (_cache != null && _cache.TryGet(o, out var t)) return t;
            string? live = null;
            try { live = Live?.Invoke(o); }
            catch (Exception) { /* a broken translator must not break the browser */ }
            if (live == null || !TranslationCache.IsUsable(o, live)) return o;
            if (_cache == null || _cache.Put(o, live)) Learned?.Invoke();
            return live.Trim();
        }

        /// <summary>Name of a node, a card or an animation key: rename first, then <see cref="Display"/>.</summary>
        public string ForNode(string id, string? original)
        {
            string? r = _rename?.Invoke(id);
            return string.IsNullOrEmpty(r) ? Display(original) : r!;
        }
    }
}
