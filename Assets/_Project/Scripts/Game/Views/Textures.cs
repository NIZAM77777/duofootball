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
            int w = 512, h = 64;
            var t = New(w, h, "grass");
            var px = new Color32[w * h];
            var rng = new System.Random(3);
            for (int x = 0; x < w; x++)
            {
                bool dark = (x * stripes / w) % 2 == 0;
                Color baseC = dark ? Palette.GrassDark : Palette.Grass;
                for (int y = 0; y < h; y++)
                {
                    float n = (float)rng.NextDouble() * 0.06f - 0.03f;
                    px[y * w + x] = new Color(baseC.r + n, baseC.g + n * 1.4f, baseC.b + n, 1f);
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

        private static Texture2D _beam;

        /// <summary>A horizontal band, bright in the middle and soft at the edges (for the DUO LINK beam).</summary>
        public static Texture2D BeamTexture()
        {
            if (_beam != null) return _beam;
            int w = 8, h = 64;
            var t = New(w, h, "beam", false, TextureWrapMode.Clamp);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float d = Mathf.Abs(y / (float)(h - 1) * 2f - 1f);
                float a = Mathf.Exp(-d * d * 6f);
                for (int x = 0; x < w; x++) px[y * w + x] = new Color(1f, 1f, 1f, a);
            }
            t.SetPixels32(px);
            t.Apply(false);
            return _beam = t;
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
    }
}
