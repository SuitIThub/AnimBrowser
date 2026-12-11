using System.IO;
using HS2SandboxPlugin.AnimBrowserNext.Model;
using HS2SandboxPlugin.AnimBrowserNext.Model.Capture;
using Xunit;

namespace AnimBrowser.Tests
{
    /// <summary>Layout taken over from the Pose Browser: inspector tabs and real thumbnail aspect ratios.</summary>
    public sealed class PoseBrowserLayoutTests
    {
        [Fact]
        public void InspectorTabs_PoseBrowserOrder()
        {
            Assert.Equal(new[] { "Selection", "History", "Controls", "Chars", "Plugins" }, InspectorTabs.Names);
        }

        [Fact]
        public void Options_OldTabIndexMigrates()
        {
            // layout 1: Selection 0, Controls 1, Chars 2, History 3, Tags 4, Plugins 5
            Assert.Equal(InspectorTabs.Controls, NextOptions.FromJson("{\"inspectorTab\":1}").InspectorTab);
            Assert.Equal(InspectorTabs.Chars, NextOptions.FromJson("{\"inspectorTab\":2}").InspectorTab);
            Assert.Equal(InspectorTabs.History, NextOptions.FromJson("{\"inspectorTab\":3}").InspectorTab);
            Assert.Equal(InspectorTabs.Selection, NextOptions.FromJson("{\"inspectorTab\":4}").InspectorTab);
            Assert.Equal(InspectorTabs.Plugins, NextOptions.FromJson("{\"inspectorTab\":5}").InspectorTab);
            // saved by the new layout: kept
            var o = new NextOptions { InspectorTab = InspectorTabs.Controls };
            Assert.Equal(InspectorTabs.Controls, NextOptions.FromJson(o.ToJson()).InspectorTab);
        }

        private static byte[] Png(int w, int h)
        {
            var b = new byte[33];
            new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R' }.CopyTo(b, 0);
            b[16] = (byte)(w >> 24); b[17] = (byte)(w >> 16); b[18] = (byte)(w >> 8); b[19] = (byte)w;
            b[20] = (byte)(h >> 24); b[21] = (byte)(h >> 16); b[22] = (byte)(h >> 8); b[23] = (byte)h;
            return b;
        }

        [Fact]
        public void PngSize_ReadsTheHeader()
        {
            Assert.True(PngSize.TryRead(new MemoryStream(Png(384, 683)), out int w, out int h));
            Assert.Equal(384, w);
            Assert.Equal(683, h);
            Assert.False(PngSize.TryRead(new MemoryStream(new byte[] { 1, 2, 3 }), out _, out _));
            Assert.False(PngSize.TryRead(new MemoryStream(new byte[40]), out _, out _));
        }

        [Fact]
        public void PngSize_AspectIsClamped()
        {
            Assert.Equal(384f / 683f, PngSize.Aspect(384, 683), 3);
            Assert.Equal(PngSize.MinAspect, PngSize.Aspect(10, 1000));
            Assert.Equal(PngSize.MaxAspect, PngSize.Aspect(1000, 10));
            Assert.Equal(1f, PngSize.Aspect(0, 0));
        }
    }
}
