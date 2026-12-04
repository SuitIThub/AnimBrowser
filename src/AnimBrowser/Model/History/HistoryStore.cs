using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.History
{
    /// <summary>gzip-compressed JSON files for history and stash (anim_browser_history.gz, anim_browser_stash.gz).
    /// A file that cannot be read is moved to ".bad" for inspection and treated as empty.</summary>
    public static class HistoryStore
    {
        public const string HistoryFile = "anim_browser_history.gz";
        public const string StashFile = "anim_browser_stash.gz";

        public static string? Load(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                using var fs = File.OpenRead(path);
                using var gz = new GZipStream(fs, CompressionMode.Decompress);
                using var sr = new StreamReader(gz, new UTF8Encoding(false));
                return sr.ReadToEnd();
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)
            {
                try
                {
                    string bad = path + ".bad";
                    if (File.Exists(bad)) File.Delete(bad);
                    File.Move(path, bad);
                }
                catch (Exception)
                {
                }
                return null;
            }
        }

        public static void Save(string path, string json)
        {
            string? dir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            using (var fs = File.Create(tmp))
            using (var gz = new GZipStream(fs, CompressionLevel.Optimal))
            {
                var bytes = new UTF8Encoding(false).GetBytes(json ?? "");
                gz.Write(bytes, 0, bytes.Length);
            }
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }
    }
}
