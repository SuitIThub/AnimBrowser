using HS2SandboxPlugin.AnimBrowserNext.Layout;
using Xunit;

namespace AnimBrowser.Tests
{
    public class SmokeTests
    {
        [Fact]
        public void RectCut_CutLeft_TakesWidth()
        {
            var b = new Box(0, 0, 100, 10);
            var left = RectCut.CutLeft(ref b, 30);
            Assert.Equal(30, left.W);
            Assert.Equal(70, b.W);
        }
    }
}
