using System;
using System.Collections;
using HS2SandboxPlugin.AnimBrowserNext.Model.Update;
using UnityEngine;
using UnityEngine.Networking;

namespace HS2SandboxPlugin.AnimBrowserNext.Integration
{
    /// <summary>Once per Studio start: asks GitHub for the latest Anim Browser release. A newer one shows the update chip
    /// in the header. Silent on any failure (offline, rate limit); can be turned off in the settings.</summary>
    internal static class UpdateCheck
    {
        public static string? AvailableVersion { get; private set; }
        public static string ReleasePage { get; private set; } = AnimBrowserVersionInfo.LatestReleasePageUrl;
        private static bool _started;

        public static void Start(MonoBehaviour host)
        {
            if (_started || AnimBrowserConfig.CheckForUpdates?.Value == false) return;
            _started = true;
            host.StartCoroutine(Run());
        }

        private static IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(8f); // let Studio finish loading first
            string? body = null;
            using (var req = UnityWebRequest.Get(AnimBrowserVersionInfo.LatestReleaseApiUrl))
            {
                req.timeout = 12;
                req.SetRequestHeader("Accept", "application/vnd.github+json");
                req.SetRequestHeader("User-Agent", AnimBrowserVersionInfo.UpdateCheckUserAgent);
                yield return req.SendWebRequest();
                try
                {
                    if (!req.isNetworkError && !req.isHttpError) body = req.downloadHandler?.text;
                }
                catch (Exception) { body = null; }
            }
            if (body == null || !LatestRelease.TryParse(body, out var version, out var page)) yield break;
            if (!LatestRelease.IsUpdate(version, AnimBrowserVersionInfo.Version)) yield break;
            AvailableVersion = version;
            ReleasePage = page;
            SandboxServices.Log.LogInfo("Anim Browser " + version + " is available (installed: " + AnimBrowserVersionInfo.Version + ")");
        }
    }
}
