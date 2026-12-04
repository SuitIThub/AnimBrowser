using System.Text;
using SkiaSharp;
using Svg.Skia;

// --png <in.svg> <out.png> <size>: renders one 100×100-viewBox SVG (logo, toolbar icon) and exits.
if (args.Length == 4 && args[0] == "--png")
{
    int px = int.Parse(args[3]);
    using var one = new SKSvg();
    one.Load(args[1]);
    if (one.Picture == null) throw new Exception("could not render " + args[1]);
    using var ob = new SKBitmap(px, px, SKColorType.Rgba8888, SKAlphaType.Premul);
    using (var oc = new SKCanvas(ob))
    {
        oc.Clear(SKColors.Transparent);
        float w = one.Picture.CullRect.Width > 0 ? one.Picture.CullRect.Width : 100f;
        oc.Scale(px / w);
        oc.DrawPicture(one.Picture);
    }
    using var data = ob.Encode(SKEncodedImageFormat.Png, 100);
    File.WriteAllBytes(args[2], data.ToArray());
    return;
}

// Renders white-stroke Lucide icons into a power-of-two grid atlas (cell = 64 px) for AnimBrowser Next.

string here = AppContext.BaseDirectory;
string root = FindRepoRoot(here);
string toolDir = Path.Combine(root, "scripts", "IconAtlas");
string[] names = File.ReadAllLines(Path.Combine(toolDir, "icons.txt"))
    .Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")).Distinct().ToArray();

// One block per pixel size the UI draws at (10..32 every pixel, then a few larger), each icon rendered 1:1 at that size:
// a 64 px glyph shrunk to 14 px on the GPU smears the thin Lucide strokes, whatever the filtering.
int[] sizes = Enumerable.Range(10, 23).Concat(new[] { 36, 40, 44, 48, 56, 64 }).ToArray();
const int Width = 1024;
var svgs = new SKSvg[names.Length];
for (int i = 0; i < names.Length; i++)
{
    string svgText = File.ReadAllText(Path.Combine(toolDir, "svg", names[i] + ".svg")).Replace("currentColor", "#ffffff");
    svgs[i] = new SKSvg();
    using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(svgText)))
        svgs[i].Load(ms);
    if (svgs[i].Picture == null) throw new Exception("could not render " + names[i]);
}
var blocks = new List<(int S, int Y, int Cols)>();
int height = 0;
foreach (int sz in sizes)
{
    int c = Width / sz;
    blocks.Add((sz, height, c));
    height += (names.Length + c - 1) / c * sz;
}
using var bmp = new SKBitmap(Width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
using var canvas = new SKCanvas(bmp);
canvas.Clear(SKColors.Transparent);
foreach (var (sz, y0, c) in blocks)
{
    float pad = sz / 16f; // same share as before: 4 px of a 64 px cell
    float scale = (sz - 2 * pad) / 24f; // Lucide viewBox is 24
    for (int i = 0; i < names.Length; i++)
    {
        canvas.Save();
        canvas.Translate((i % c) * sz + pad, y0 + (i / c) * sz + pad);
        canvas.Scale(scale);
        canvas.DrawPicture(svgs[i].Picture);
        canvas.Restore();
    }
}
var json = new StringBuilder();
json.Append("{\"width\":").Append(Width).Append(",\"height\":").Append(height).Append(",\"sizes\":[");
json.Append(string.Join(",", blocks.Select(bl => "[" + bl.S + "," + bl.Y + "," + bl.Cols + "]")));
json.Append("],\"icons\":[").Append(string.Join(",", names.Select(n => "\"" + n + "\""))).Append("]}");
string assets = Path.Combine(root, "assets");
using (var img = SKImage.FromBitmap(bmp))
using (var data = img.Encode(SKEncodedImageFormat.Png, 100))
using (var fs = File.Create(Path.Combine(assets, "ab-icons.png")))
    data.SaveTo(fs);
File.WriteAllText(Path.Combine(assets, "ab-icons.json"), json.ToString());
Console.WriteLine($"atlas {Width}x{height}, {names.Length} icons, {sizes.Length} sizes");

static string FindRepoRoot(string start)
{
    var d = new DirectoryInfo(start);
    while (d != null && !File.Exists(Path.Combine(d.FullName, "AnimBrowser.sln"))) d = d.Parent;
    return d?.FullName ?? throw new Exception("repo root not found");
}
