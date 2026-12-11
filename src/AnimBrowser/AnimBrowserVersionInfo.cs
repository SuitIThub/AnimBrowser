namespace HS2SandboxPlugin
{
    /// <summary>
    /// Anim Browser version per game (block picked by the game's define: KKS, HS2, else AI).
    /// The build reads these lines for the DLL's file/assembly version (see Directory.Build.props).
    /// </summary>
    public static class AnimBrowserVersionInfo
    {
#if KKS
        public const string Version = "2.0.1";
        public const string StandaloneDllAssetName = "KKSSandbox.AnimBrowser.dll";
        public const string UpdateCheckUserAgent = "KKSSandbox-AnimBrowser-UpdateCheck";
#elif HS2
        public const string Version = "2.0.1";
        public const string StandaloneDllAssetName = "HS2Sandbox.AnimBrowser.dll";
        public const string UpdateCheckUserAgent = "HS2Sandbox-AnimBrowser-UpdateCheck";
#else
        public const string Version = "2.0.1";
        public const string StandaloneDllAssetName = "AISandbox.AnimBrowser.dll";
        public const string UpdateCheckUserAgent = "AISandbox-AnimBrowser-UpdateCheck";
#endif

        public const string GitHubRepo = "SuitIThub/AnimBrowser";
        /// <summary>Latest non-draft, non-pre-release release (used by the update check).</summary>
        public const string LatestReleaseApiUrl = "https://api.github.com/repos/SuitIThub/AnimBrowser/releases/latest";
        public const string LatestReleasePageUrl = "https://github.com/SuitIThub/AnimBrowser/releases/latest";
    }
}
