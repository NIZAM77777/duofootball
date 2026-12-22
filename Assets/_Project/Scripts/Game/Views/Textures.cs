using UnityEngine;

namespace MFR.Game
{
    /// <summary>Procedurally generated textures and sprites (no imported art needed).</summary>
    public static class Textures
    {
        private static Texture2D _grass, _ball, _net, _circle, _rounded, _ring, _soft;
        private static Sprite _circleSprite, _roundedSprite, _ringSprite, _softSprite;

        private static Texture2D New(int w, int h, string name, bool mip = true, TextureWrapMode wrap = TextureWrapMode.Repeat)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, mip) { name = name, wrapMode = wrap, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
        }

        /// <summary>Mown grass: alternating stripes across the pitch length plus a little noise.</summary>
        public static Texture2D Grass(int stripes = 10)
        {
            if (_grass != null) return _grass;
            const int s = 512, cells = 24;
            var t = New(s, s, "grass");
            var px = new Color32[s * s];
            var rng = new System.Random(3);
            // Soft patches (smoothed random values) so the turf is not one flat tone, a fine grain on top, and
            // faint bands across the stripes like a pitch mown both ways.
            var patch = new float[(cells + 1) * (cells + 1)];
            for (int i = 0; i < patch.Length; i++) patch[i] = (float)rng.NextDouble();
            for (int y = 0; y < s; y++)
            {
                float fy = y / (float)s * cells;
                int y0 = (int)fy;
                float ty = fy - y0;
                ty = ty * ty * (3f - 2f * ty);
                float band = (y * 8 / s) % 2 == 0 ? 0.012f : -0.012f;
                for (int x = 0; x < s; x++)
                {
                    float fx = x / (float)s * cells;
                    int x0 = (int)fx;
                    float tx = fx - x0;
                    tx = tx * tx * (3f - 2f * tx);
                    int i = y0 * (cells + 1) + x0;
                    float soft = Mathf.Lerp(Mathf.Lerp(patch[i], patch[i + 1], tx), Mathf.Lerp(patch[i + cells + 1], patch[i + cells + 2], tx), ty);
                    Color baseC = (x * stripes / s) % 2 == 0 ? Palette.GrassDark : Palette.Grass;
                    float n = ((float)rng.NextDouble() - 0.5f) * 0.05f + (soft - 0.5f) * 0.05f + band;
                    px[y * s + x] = new Color(baseC.r + n, baseC.g + n * 1.4f, baseC.b + n, 1f);
                }
            }
            t.SetPixels32(px);
            t.Apply(true);
            return _grass = t;
        }

        /// <summary>White ball with dark cartoon patches.</summary>
        public static Texture2D Ball()
        {
            if (_ball != null) return _ball;
            int s = 256;
            var t = New(s, s / 2, "ball", true, TextureWrapMode.Clamp);
            var px = new Color32[s * s / 2];
            var spots = new[] { new Vector2(0.1f, 0.5f), new Vector2(0.35f, 0.25f), new Vector2(0.35f, 0.78f), new Vector2(0.6f, 0.5f), new Vector2(0.85f, 0.22f), new Vector2(0.85f, 0.8f), new Vector2(0.5f, 0.02f), new Vector2(0.5f, 0.98f) };
            for (int y = 0; y < s / 2; y++)
            for (int x = 0; x < s; x++)
            {
                var uv = new Vector2(x / (float)s, y / (float)(s / 2));
                Color c = Color.white;
                foreach (var sp in spots)
                {
                    var d = uv - sp;
                    d.x = Mathf.Repeat(d.x + 0.5f, 1f) - 0.5f;
                    if (new Vector2(d.x, d.y * 0.6f).magnitude < 0.075f) c = Palette.Ink;
                }
                px[y * s + x] = c;
            }
            t.SetPixels32(px);
            t.Apply(true);
            return _ball = t;
        }

        /// <summary>A transparent net grid.</summary>
        public static Texture2D Net()
        {
            if (_net != null) return _net;
            int s = 32;
            var t = New(s, s, "net");
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                bool line = x < 2 || y < 2;
                px[y * s + x] = line ? new Color(1f, 1f, 1f, 0.9f) : new Color(1f, 1f, 1f, 0f);
            }
            t.SetPixels32(px);
            t.Apply(true);
            return _net = t;
        }

        private static Texture2D Circle(int s, float inner, string name, float softness)
        {
            var t = New(s, s, name, false, TextureWrapMode.Clamp);
            var px = new Color32[s * s];
            float c = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = new Vector2(x - c, y - c).magnitude / c;
                float a = Mathf.Clamp01((1f - d) * s * 0.5f / softness);
                if (inner > 0f) a *= Mathf.Clamp01((d - inner) * s * 0.5f / softness);
                px[y * s + x] = new Color(1f, 1f, 1f, a);
            }
            t.SetPixels32(px);
            t.Apply(false);
            return t;
        }

        public static Sprite CircleSprite()
        {
            if (_circleSprite != null) return _circleSprite;
            _circle = Circle(128, 0f, "circle", 1.5f);
            return _circleSprite = Sprite.Create(_circle, new Rect(0, 0, 128, 128), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite RingSprite()
        {
            if (_ringSprite != null) return _ringSprite;
            _ring = Circle(128, 0.86f, "ring", 1.5f);
            return _ringSprite = Sprite.Create(_ring, new Rect(0, 0, 128, 128), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite SoftSprite()
        {
            if (_softSprite != null) return _softSprite;
            _soft = Circle(64, 0f, "soft", 32f);
            return _softSprite = Sprite.Create(_soft, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Texture2D _crowdDots;

        /// <summary>Rows of little heads and shirts: the far crowd, until the painted one arrives.</summary>
        public static Texture2D CrowdDots()
        {
            if (_crowdDots != null) return _crowdDots;
            const int s = 256, cols = 16, rows = 8;
            var t = New(s, s, "crowd-dots");
            var px = new Color32[s * s];
            var rng = new System.Random(11);
            var shirts = new[] { Palette.Blue, Palette.Red, Color.white, Palette.Gold, new Color(0.3f, 0.85f, 0.45f), new Color(0.2f, 0.22f, 0.3f) };
            var back = new Color(0.07f, 0.09f, 0.16f);
            for (int i = 0; i < px.Length; i++) px[i] = back;
            int cw = s / cols, ch = s / rows;
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                var shirt = shirts[rng.Next(shirts.Length)] * (0.7f + (float)rng.NextDouble() * 0.3f);
                var skin = Palette.Skin[rng.Next(Palette.Skin.Length)];
                int ox = c * cw + rng.Next(-1, 2), oy = r * ch;
                for (int y = 0; y < ch; y++)
                for (int x = 0; x < cw; x++)
                {
                    float u = (x + 0.5f) / cw - 0.5f, v = (y + 0.5f) / ch;
                    bool head = new Vector2(u * 1.1f, (v - 0.78f) * 1.0f * ch / cw).magnitude < 0.24f;
                    bool body = v < 0.62f && Mathf.Abs(u) < 0.36f - Mathf.Max(0f, v - 0.45f);
                    if (!head && !body) continue;
                    int X = ((ox + x) % s + s) % s, Y = oy + y;
                    var col = head ? skin : shirt;
                    col.a = 1f;
                    px[Y * s + X] = col;
                }
            }
            t.SetPixels32(px);
            t.Apply(true);
            return _crowdDots = t;
        }

        public static Texture2D SoftTexture()
        {
            SoftSprite();
            return _soft;
        }

        /// <summary>A rounded rectangle, 9-sliced.</summary>
        public static Sprite RoundedSprite()
        {
            if (_roundedSprite != null) return _roundedSprite;
            int s = 64, r = 20;
            var t = New(s, s, "rounded", false, TextureWrapMode.Clamp);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = Mathf.Max(0, Mathf.Max(r - x, x - (s - 1 - r)));
                float dy = Mathf.Max(0, Mathf.Max(r - y, y - (s - 1 - r)));
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.5f));
            }
            t.SetPixels32(px);
            t.Apply(false);
            _rounded = t;
            return _roundedSprite = Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        }

        private static Sprite _arrowSprite, _vignetteSprite;

        /// <summary>A chunky pointer aimed straight down, white with a dark edge: tint it, spin it.</summary>
        public static Sprite ArrowSprite()
        {
            if (_arrowSprite != null) return _arrowSprite;
            int s = 64;
            var t = New(s, s, "arrow", false, TextureWrapMode.Clamp);
            var px = new Color32[s * s];
            float mid = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float v = (y - 4f) / (s - 10f); // 0 at the tip, 1 at the flat top
                float side = (v * (s * 0.5f - 4f) - Mathf.Abs(x - mid)) * 0.887f; // distance in from a slanted side
                float inside = v < 0f ? -1f : Mathf.Min(side, (s - 6f) - y);
                float c = Mathf.Lerp(0.1f, 1f, Mathf.SmoothStep(0f, 1f, inside / 6f));
                px[y * s + x] = new Color(c, c, c, Mathf.Clamp01(inside + 0.5f));
            }
            t.SetPixels32(px);
            t.Apply(false);
            return _arrowSprite = Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Clear in the middle, darkening into the corners: laid over the picture it draws the eye inward.</summary>
        public static Sprite VignetteSprite()
        {
            if (_vignetteSprite != null) return _vignetteSprite;
            int s = 128;
            var t = New(s, s, "vignette", false, TextureWrapMode.Clamp);
            var px = new Color32[s * s];
            float mid = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = new Vector2(x - mid, y - mid).magnitude / mid; // 1 at the middle of an edge, 1.41 in a corner
                px[y * s + x] = new Color(1f, 1f, 1f, Mathf.SmoothStep(0.6f, 1.42f, d));
            }
            t.SetPixels32(px);
            t.Apply(false);
            return _vignetteSprite = Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite _glossySprite;

        /// <summary>
        /// Rounded rectangle with a soft top-to-bottom shade and a thin bright rim at the top: tinted, it reads as a
        /// chunky, lit game button. Sliced, so it scales to any size.
        /// </summary>
        public static Sprite GlossySprite()
        {
            if (_glossySprite != null) return _glossySprite;
            int w = 64, h = 96, r = 22;
            var t = New(w, h, "glossy", false, TextureWrapMode.Clamp);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = Mathf.Max(0, Mathf.Max(r - x, x - (w - 1 - r)));
                float dy = Mathf.Max(0, Mathf.Max(r - y, y - (h - 1 - r)));
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(r - d + 0.5f);
                float v = y / (float)(h - 1); // 0 bottom, 1 top
                float shade = Mathf.Lerp(0.80f, 1f, Mathf.SmoothStep(0f, 1f, v));
                // A bright rim just inside the top edge.
                float rim = Mathf.Clamp01(1f - Mathf.Abs((h - 1 - y) - 3f) / 2.5f) * 0.18f * (d < r - 2 ? 1f : 0f);
                float c = Mathf.Clamp01(shade + rim);
                px[y * w + x] = new Color(c, c, c, a);
            }
            t.SetPixels32(px);
            t.Apply(false);
            return _glossySprite = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        }
    }
}
