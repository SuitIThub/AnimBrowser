using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using Xunit;

namespace AnimBrowser.Tests
{
    public class NameHintsTests
    {
        [Theory]
        [InlineData("Fast Loop", Phase.Loop, "Fast")]
        [InlineData("Insert In", Phase.In, "Insert")]
        [InlineData("Finish Out", Phase.Out, "Finish")]
        [InlineData("挿入ループ", Phase.Loop, "挿入")]
        [InlineData("Spin", Phase.None, "Spin")]
        [InlineData("Login", Phase.None, "Login")]
        public void Phase_FromNameSuffix(string name, Phase expected, string baseName)
        {
            Assert.Equal(expected, NameHints.Phase(name, out var b));
            Assert.Equal(baseName, b);
        }

        [Theory]
        [InlineData("男 正常位", Gender.Male)]
        [InlineData("女 正常位", Gender.Female)]
        [InlineData("H 男", Gender.Male)]
        [InlineData("Female Climax", Gender.Female)]
        [InlineData("Male: Stand", Gender.Male)]
        [InlineData("Cowgirl f", Gender.Female)]
        [InlineData("Cowgirl M", Gender.Male)]
        [InlineData("Manual", Gender.Unknown)]
        [InlineData("Missionary", Gender.Unknown)]
        public void Gender_FromLabel(string label, Gender expected)
        {
            Assert.Equal(expected, NameHints.Gender(label));
        }

        [Theory]
        [InlineData("Female: W Lifting", Gender.Female, 0, "W Lifting")]
        [InlineData("Male B: W Lifting", Gender.Male, 1, "W Lifting")]
        [InlineData("Female: 2 Cock Fellatio", Gender.Female, 0, "2 Cock Fellatio")]
        [InlineData("Female: Male Restrained Standing", Gender.Female, 0, "Male Restrained Standing")]
        [InlineData("３Ｐ (2) 女a", Gender.Female, 0, "３Ｐ (2)")]
        [InlineData("３Ｐ 男b", Gender.Male, 1, "３Ｐ")]
        [InlineData("PH女挿入", Gender.Female, 0, "PH挿入")]
        public void Role_ParsesLabel(string name, Gender g, int ord, string display)
        {
            var r = NameHints.Role(name);
            Assert.Equal(g, r.Gender);
            Assert.Equal(ord, r.Ordinal);
            Assert.Equal(display, r.Display);
        }

        [Fact]
        public void RoleStrip_RemovesGenderAndNumbers()
        {
            Assert.Equal("doggy", NameHints.RoleBase("Doggy 女1"));
            Assert.Equal(NameHints.RoleBase("3P Doggy (Male 2)"), NameHints.RoleBase("3P Doggy (Female)"));
        }
    }
}
