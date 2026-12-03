using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;
using Xunit;

namespace AnimBrowser.Tests
{
    public class CatalogSnapshotTests
    {
        internal static CatalogSnapshot Sample()
        {
            var s = new CatalogSnapshot();
            s.Groups.Add(new CatGroup { Id = 7, Name = "H\t男", Sort = 3, Order = 0 });
            s.Groups.Add(new CatGroup { Id = 8, Name = "H 女\nline", Sort = 4, Order = 1 });
            s.Categories.Add(new CatCategory { Group = 7, Id = 201, Name = "Basic \\ x", Sort = 0, Order = 0 });
            s.Categories.Add(new CatCategory { Group = 8, Id = 201, Name = "Basic", Sort = 0, Order = 0 });
            s.Anims.Add(new CatAnim { Ref = new AnimRef(7, 201, 5), Name = "Slow Loop", Sort = 2, Order = 0, MainGame = true, StudioListed = true });
            s.Anims.Add(new CatAnim { Ref = new AnimRef(7, 201, 1), Name = "Fast Loop", Sort = 1, Order = 1 });
            s.Anims.Add(new CatAnim { Ref = new AnimRef(8, 201, 5), Name = "Slow Loop", Sort = 2, Order = 0, StudioListed = true });
            s.Seal();
            return s;
        }

        [Fact]
        public void Snapshot_TsvRoundTrip()
        {
            var a = Sample();
            var b = CatalogSnapshot.FromTsv(a.ToTsv());
            Assert.Equal(a.Groups.Select(g => (g.Id, g.Name, g.Sort, g.Order)), b.Groups.Select(g => (g.Id, g.Name, g.Sort, g.Order)));
            Assert.Equal(a.Categories.Select(c => (c.Group, c.Id, c.Name, c.Sort, c.Order)), b.Categories.Select(c => (c.Group, c.Id, c.Name, c.Sort, c.Order)));
            Assert.Equal(a.Anims.Select(x => (x.Ref, x.Name, x.Sort, x.Order, x.MainGame, x.StudioListed)),
                b.Anims.Select(x => (x.Ref, x.Name, x.Sort, x.Order, x.MainGame, x.StudioListed)));
            Assert.Equal(a.Signature, b.Signature);
        }

        [Fact]
        public void Snapshot_Lookups()
        {
            var s = Sample();
            Assert.Equal("Fast Loop", s.Find(new AnimRef(7, 201, 1))!.Name);
            Assert.Null(s.Find(new AnimRef(9, 1, 1)));
            Assert.Equal(new[] { 5, 1 }, s.AnimsOf(7, 201).Select(x => x.Ref.No));
            Assert.Single(s.CategoriesOf(8));
            Assert.Equal("H 女\nline", s.GroupById(8)!.Name);
        }

        [Fact]
        public void AnimRef_KeyAndParse()
        {
            var r = new AnimRef(7, 201, 0);
            Assert.Equal("7/201/0", r.Key);
            Assert.True(AnimRef.TryParse("7/201/0", out var p));
            Assert.Equal(r, p);
            Assert.False(AnimRef.TryParse("7/201", out _));
            Assert.False(AnimRef.TryParse(null, out _));
        }

        [Fact]
        public void Signature_ChangesWhenAnimsChange()
        {
            var a = Sample();
            var b = Sample();
            b.Anims.Add(new CatAnim { Ref = new AnimRef(8, 201, 9), Name = "x" });
            b.Seal();
            Assert.NotEqual(a.Signature, b.Signature);
        }
    }
}

namespace AnimBrowser.Tests
{
    public class CatalogDumpTests
    {
        [Fact]
        public void RealDump_Loads()
        {
            var s = TestData.Hs2;
            Assert.Equal(12442, s.Anims.Count);
            Assert.Equal(914, s.Categories.Count);
            Assert.Equal(56, s.Groups.Count);
            Assert.Equal("Fast Loop", s.Find(new AnimRef(7, 201, 2))!.Name);
        }
    }
}
