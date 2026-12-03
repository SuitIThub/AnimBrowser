using BepInEx;
using HS2SandboxPlugin.AnimBrowserNext;
using HS2SandboxPlugin.AnimBrowserNext.Ui;
using KKAPI.Studio.UI;
using UnityEngine;

namespace HS2SandboxPlugin
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInProcess(PluginProcessTargets.StudioNeoV2)]
    public class AnimBrowserModulePlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.hs2.sandbox.animbrowser";
        public const string PluginName = "Anim Browser (HS2)";
        public const string PluginVersion = AnimBrowserVersionInfo.Version;

        private static Texture2D _icon = null!;
        private static ToolbarToggle _toolbarToggle = null!;

        private SandboxGUI? _gui;

        private void Awake()
        {
            SandboxServices.Initialize(Logger, Config);
            AnimBrowserConfig.Register(Config);
            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded");
        }

        private void Start()
        {
            _gui = gameObject.AddComponent<SandboxGUI>();
            var window = gameObject.AddComponent<AnimBrowserWindow>();
            gameObject.AddComponent<HS2SandboxPlugin.AnimBrowserNext.Integration.DevJob>();
            AnimBrowserApi.Gui = _gui;
            _gui.RegisterWindow(SandboxWindowKeys.AnimBrowser, window, initialVisible: false);

            _icon = ToolbarIconLoader.LoadPng("anim-icon.png");
            _toolbarToggle = CustomToolbarButtons.AddLeftToolbarToggle(
                _icon,
                onValueChanged: val => _gui.SetAnimBrowserVisible(val));
            _toolbarToggle.Value = _gui.IsAnimBrowserVisible;

            _gui.WindowVisibilityChanged += (key, visible) =>
            {
                if (key == SandboxWindowKeys.AnimBrowser && _toolbarToggle != null)
                    _toolbarToggle.Value = visible;
            };
        }
    }
}
