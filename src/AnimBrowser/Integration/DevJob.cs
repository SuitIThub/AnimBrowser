using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Integration
{
    /// <summary>Developer automation, inert unless <c>BepInEx/config/AnimBrowser.devjob.txt</c> exists. Runs its lines
    /// in order once the catalog is ready, then renames the file to <c>.done</c> and writes a log next to it:
    /// <c>dump-catalog &lt;path&gt;</c>, <c>open</c>, <c>wait &lt;seconds&gt;</c>, <c>quit</c>, and any command an
    /// installed handler accepts (see <see cref="Handlers"/>).</summary>
    internal sealed class DevJob : MonoBehaviour
    {
        public static readonly Dictionary<string, Func<string, string>> Handlers = new Dictionary<string, Func<string, string>>(StringComparer.OrdinalIgnoreCase);

        private static string JobPath => Path.Combine(Paths.ConfigPath, "AnimBrowser.devjob.txt");
        private readonly List<string> _lines = new List<string>();
        private readonly List<string> _log = new List<string>();
        private float _waitUntil;
        private bool _active;

        private float _pollAt;

        private void Start() => TryBegin();

        /// <summary>Picks up a job file (at start, and every 2 s later, so a running Studio takes further jobs).</summary>
        private void TryBegin()
        {
            if (!File.Exists(JobPath)) return;
            _lines.Clear();
            _log.Clear();
            foreach (var l in File.ReadAllLines(JobPath))
                if (l.Trim().Length > 0 && !l.TrimStart().StartsWith("#")) _lines.Add(l.Trim());
            File.Move(JobPath, JobPath + ".running");
            _active = true;
        }

        private void Update()
        {
            if (!_active)
            {
                if (Time.realtimeSinceStartup < _pollAt) return;
                _pollAt = Time.realtimeSinceStartup + 2f;
                try { TryBegin(); } catch (Exception) { /* next poll */ }
                return;
            }
            if (Time.realtimeSinceStartup < _waitUntil) return;
            if (!StudioCatalogReader.IsReady) return;
            if (_lines.Count == 0) { Finish(); return; }
            string line = _lines[0];
            _lines.RemoveAt(0);
            int sp = line.IndexOf(' ');
            string cmd = sp < 0 ? line : line.Substring(0, sp);
            string arg = sp < 0 ? "" : line.Substring(sp + 1).Trim();
            try
            {
                string result;
                switch (cmd.ToLowerInvariant())
                {
                    case "dump-catalog":
                        var snap = StudioCatalogReader.Read();
                        File.WriteAllText(arg, snap.ToTsv(), new System.Text.UTF8Encoding(false));
                        result = snap.Anims.Count + " anims, " + snap.Categories.Count + " categories, " + snap.Groups.Count + " groups";
                        break;
                    case "open":
                        AnimBrowserApi.SetVisible(true);
                        result = "ok";
                        break;
                    case "wait":
                        _waitUntil = Time.realtimeSinceStartup + float.Parse(arg, System.Globalization.CultureInfo.InvariantCulture);
                        result = "ok";
                        break;
                    case "quit":
                        Finish();
                        Application.Quit();
                        return;
                    default:
                        result = Handlers.TryGetValue(cmd, out var h) ? h(arg) : "unknown command";
                        break;
                }
                _log.Add(line + " -> " + result);
            }
            catch (Exception ex)
            {
                _log.Add(line + " -> ERROR " + ex);
            }
        }

        private void Finish()
        {
            _active = false;
            try
            {
                File.WriteAllLines(JobPath + ".log", _log.ToArray());
                if (File.Exists(JobPath + ".running")) File.Delete(JobPath + ".running");
            }
            catch { /* ignored */ }
        }
    }
}
