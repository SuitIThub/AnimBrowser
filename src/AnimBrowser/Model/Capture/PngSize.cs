using System;
using System.IO;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.Capture
{
    /// <summary>Width and height from a PNG's IHDR (the first 24 bytes), for the gallery's real aspect ratios.</summary>
    public static class PngSize
    {
        public const float MinAspect = 0.4f, MaxAspect = 2.5f;

        public static bool TryRead(Stream s, out int width, out int height)
        {
            width = height = 0;
            var b = new byte[24];
            int n = 0;
            try
            {
                while (n < 24)
                {
                    int r = s.Read(b, n, 24 - n);
                    if (r <= 0) break;
                    n += r;
                }
            }
            catch (Exception)
            {
                return false;
            }
            if (n < 24 || b[0] != 0x89 || b[1] != 0x50 || b[2] != 0x4E || b[3] != 0x47 || b[12] != 'I' || b[13] != 'H' || b[14] != 'D' || b[15] != 'R')
                return false;
            width = (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19];
            height = (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23];
            return width > 0 && height > 0;
        }

        /// <summary>width / height, kept in a range a justified row can show; 1 for an unknown size.</summary>
        public static float Aspect(int width, int height)
        {
            if (width <= 0 || height <= 0) return 1f;
            float a = width / (float)height;
            return a < MinAspect ? MinAspect : a > MaxAspect ? MaxAspect : a;
        }
    }
}
