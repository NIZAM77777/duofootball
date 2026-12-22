using System.Collections.Generic;
using MFR.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MFR.Game
{
    /// <summary>
    /// A floodlit arena at dusk: lower stands with a bouncing 3D crowd on three sides, a packed upper tier wrapped
    /// round them under a lit canopy, corner floodlight towers, a scoreboard and the evening sky.
    /// </summary>
    public static class StadiumBuilder
    {
        public sealed class Result
        {
            public GameObject Root;
            public CrowdAnimator Crowd;
            public Text ScoreboardText;
            public Text ScoreboardClock;
        }

        private const float BowlDepth = 14f, BowlLow = 6.6f, BowlHigh = 17.5f;

        public static Result Build(MatchConfig c, Transform parent = null)
        {
            var res = new Result();
            var root = new GameObject("Stadium");
            if (parent != null) root.transform.SetParent(parent, false);
            res.Root = root;
            var t = root.transform;
            float hl = c.PitchLength * 0.5f, hw = c.PitchWidth * 0.5f;

            var crowd = root.AddComponent<CrowdAnimator>();
            res.Crowd = crowd;
            var concrete = Mat.Lit(Palette.Concrete, 0.15f);
            var seatA = Mat.Lit(new Color(0.2f, 0.32f, 0.6f), 0.3f);
            var seatB = Mat.Lit(new Color(0.85f, 0.3f, 0.3f), 0.3f);

            // Lower stands: along the far touchline (+Z) and behind each goal.
            BuildStand(t, crowd, new Vector3(0f, 0f, hw + 2.2f), 0f, c.PitchLength + 8f, 7, concrete, seatA, 1.0f);
            BuildStand(t, crowd, new Vector3(-(hl + 3.6f), 0f, 0f), -90f, c.PitchWidth - 2f, 6, concrete, seatB, 0.95f);
            BuildStand(t, crowd, new Vector3(hl + 3.6f, 0f, 0f), 90f, c.PitchWidth - 2f, 6, concrete, seatB, 0.95f);

            BuildBowl(t, hl, hw);

            // Floodlight towers at the four corners.
            var steel = Mat.Lit(new Color(0.35f, 0.37f, 0.42f), 0.5f);
            var lamp = Mat.Emissive(Color.white, new Color(2.2f, 2.1f, 1.8f));
            var glow = GlowMaterial(new Color(1f, 0.96f, 0.82f, 0.55f));
            foreach (var corner in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
            {
                var basePos = new Vector3(corner.x * (hl + 6f), 0f, corner.y * (hw + 7f));
                Shapes.Pole(t, basePos, 0.3f, 17f, steel, "Floodlight");
                var head = Shapes.Box(t, basePos + new Vector3(0, 17.6f, 0), new Vector3(3.2f, 1.8f, 0.4f), steel, "LampHead");
                head.transform.LookAt(new Vector3(0, 0, 0));
                var face = Shapes.Box(head.transform, new Vector3(0, 0, 0.55f), new Vector3(0.9f, 0.85f, 0.5f), lamp, "Lamps");
                face.transform.localScale = new Vector3(0.92f, 0.85f, 0.4f);
                Glow(t, basePos + new Vector3(0, 17.6f, 0) - new Vector3(corner.x, 0, corner.y).normalized * 0.6f, 11f, glow);
            }

            // Scoreboard: a big screen set into the far upper tier.
            var boardPos = new Vector3(0, 11.6f, hw + 15.4f);
            var board = Shapes.Box(t, boardPos, new Vector3(11f, 3.8f, 0.5f), Mat.Lit(Palette.Ink, 0.3f), "Scoreboard");
            Shapes.Box(t, boardPos + new Vector3(0, 0, 0.1f), new Vector3(11.5f, 4.3f, 0.4f), steel, "ScoreboardFrame");
            var canvas = Ui.WorldCanvas("ScoreboardText", board.transform.parent);
            var facing = Quaternion.LookRotation(Vector3.forward);
            var front = board.transform.position - new Vector3(0, 0, 0.27f);
            res.ScoreboardText = Ui.WorldText(canvas, "BLUE 0 - 0 RED", front + new Vector3(0, 0.65f, 0), facing, 10.2f, 1.8f, Palette.Gold, 96);
            res.ScoreboardClock = Ui.WorldText(canvas, "03:00", front + new Vector3(0, -1.05f, 0), facing, 7f, 1.3f, Color.white, 80);

            crowd.Finish();
            BuildSurroundings(t);
            return res;
        }

        // ------------------------------------------------------------------ upper tier

        /// <summary>
        /// The upper tier: a sloping bank of fans wrapped round the far side and both ends, standing on a dark wall
        /// with a ribbon of light, topped by a canopy carrying the floodlights.
        /// </summary>
        private static void BuildBowl(Transform parent, float hl, float hw)
        {
            var bowl = new GameObject("UpperTier").transform;
            bowl.SetParent(parent, false);
            float x = hl + 11f, z = hw + 11f, cut = 7.5f;
            var inner = new[]
            {
                new Vector2(-x, -(hw + 3f)), new Vector2(-x, z - cut), new Vector2(-(x - cut), z),
                new Vector2(x - cut, z), new Vector2(x, z - cut), new Vector2(x, -(hw + 3f)),
            };
            var outer = Offset(inner, BowlDepth);

            // The fans. The picture repeats every 8 m along the tier and every 8 rows up it.
            var fans = new Material(GameAssets.Instance.Unlit) { name = "upper-crowd" };
            fans.SetTexture("_BaseMap", Textures.CrowdDots());
            fans.SetColor("_BaseColor", new Color(0.8f, 0.82f, 0.9f));
            fans.SetFloat("_Cull", 0f);
            ContentPack.Bind(fans, "crowd");
            float slope = Mathf.Sqrt(BowlDepth * BowlDepth + (BowlHigh - BowlLow) * (BowlHigh - BowlLow));
            Shapes.MeshObject("Fans", bowl, Strip(inner, BowlLow, outer, BowlHigh, 8f, slope / 0.95f / 8f, false), fans);

            // The wall the tier stands on, with a ribbon of light along its top.
            var wall = Mat.Lit(new Color(0.09f, 0.12f, 0.22f), 0.2f);
            Shapes.MeshObject("Fascia", bowl, Strip(inner, 0f, inner, BowlLow, 0f, 1f, true), wall);
            var ribbonIn = Offset(inner, -0.06f);
            Shapes.MeshObject("Ribbon", bowl, Strip(ribbonIn, BowlLow - 1.0f, ribbonIn, BowlLow - 0.25f, 0f, 1f, true),
                Mat.Emissive(new Color(0.1f, 0.3f, 0.9f), new Color(0.25f, 0.7f, 2.4f)));
            Shapes.MeshObject("RibbonGold", bowl, Strip(ribbonIn, BowlLow - 0.22f, ribbonIn, BowlLow - 0.08f, 0f, 1f, true),
                Mat.Emissive(Palette.Gold, new Color(2.2f, 1.7f, 0.4f)));

            // Back wall and canopy.
            var dark = new Material(GameAssets.Instance.Unlit) { name = "canopy" };
            dark.SetColor("_BaseColor", new Color(0.07f, 0.09f, 0.16f));
            dark.SetFloat("_Cull", 0f);
            Shapes.MeshObject("BackWall", bowl, Strip(outer, BowlHigh, outer, BowlHigh + 3.4f, 0f, 1f, false), dark);
            var lip = Offset(inner, BowlDepth - 9f);
            var roof = new Material(GameAssets.Instance.Unlit) { name = "canopy-roof" };
            roof.SetColor("_BaseColor", new Color(0.14f, 0.17f, 0.27f));
            roof.SetFloat("_Cull", 0f);
            Shapes.MeshObject("Canopy", bowl, Strip(lip, BowlHigh + 2.3f, outer, BowlHigh + 3.4f, 0f, 1f, false), roof);
            var edge = Mat.Lit(new Color(0.8f, 0.83f, 0.9f), 0.5f);
            Shapes.MeshObject("CanopyEdge", bowl, Strip(lip, BowlHigh + 2.0f, lip, BowlHigh + 2.45f, 0f, 1f, true), edge);

            // Floodlights hung under the front of the canopy.
            var lamp = Mat.Emissive(Color.white, new Color(2.4f, 2.3f, 2.0f));
            var glow = GlowMaterial(new Color(1f, 0.97f, 0.86f, 0.42f));
            for (int i = 0; i < lip.Length - 1; i++)
            {
                Vector2 a = lip[i], b = lip[i + 1];
                float len = (b - a).magnitude;
                int count = Mathf.Max(1, Mathf.RoundToInt(len / 7f));
                var dir = (b - a) / len;
                for (int k = 0; k < count; k++)
                {
                    var p = Vector2.Lerp(a, b, (k + 0.5f) / count);
                    var pos = new Vector3(p.x, BowlHigh + 1.75f, p.y);
                    var bar = Shapes.Box(bowl, pos, new Vector3(2.6f, 0.45f, 0.35f), lamp, "Lamp");
                    bar.transform.localRotation = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y)) * Quaternion.Euler(0, 90f, 0);
                    Glow(bowl, pos + new Vector3(dir.y, 0f, -dir.x) * 0.3f, 6.5f, glow);
                }
            }
        }

        /// <summary>A soft additive halo round a light, turned to face the middle of the pitch.</summary>
        private static void Glow(Transform parent, Vector3 pos, float size, Material mat)
        {
            var go = Shapes.MeshObject("Glow", parent, GlowQuad(), mat);
            go.transform.localPosition = pos;
            go.transform.localScale = Vector3.one * size;
            go.transform.rotation = Quaternion.LookRotation((pos - new Vector3(0f, 2f, -6f)).normalized);
        }

        private static Mesh _glowQuad;

        private static Mesh GlowQuad()
        {
            if (_glowQuad != null) return _glowQuad;
            var m = new Mesh { name = "GlowQuad" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(0.5f, -0.5f, 0) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return _glowQuad = m;
        }

        private static Material GlowMaterial(Color c)
        {
            var m = new Material(GameAssets.Instance.ParticleAdditive) { name = "glow" };
            m.SetTexture("_BaseMap", Textures.SoftTexture());
            m.SetColor("_BaseColor", c);
            return m;
        }

        /// <summary>Moves a line of points sideways by <paramref name="d"/> metres (to its left), keeping corners sharp.</summary>
        private static Vector2[] Offset(Vector2[] line, float d)
        {
            var result = new Vector2[line.Length];
            for (int i = 0; i < line.Length; i++)
            {
                Vector2 n1 = i > 0 ? Left(line[i] - line[i - 1]) : Left(line[1] - line[0]);
                Vector2 n2 = i < line.Length - 1 ? Left(line[i + 1] - line[i]) : n1;
                var mitre = (n1 + n2) / (1f + Vector2.Dot(n1, n2));
                result[i] = line[i] + mitre * d;
            }
            return result;
        }

        private static Vector2 Left(Vector2 dir)
        {
            dir.Normalize();
            return new Vector2(-dir.y, dir.x);
        }

        /// <summary>
        /// A band of quads between two lines of ground-plan points, the first at height <paramref name="ya"/>, the
        /// second at <paramref name="yb"/>. U runs along the band (one repeat every <paramref name="uMetres"/>, or
        /// once per piece if that is 0), V across it.
        /// </summary>
        private static Mesh Strip(Vector2[] a, float ya, Vector2[] b, float yb, float uMetres, float vTiles, bool bothSides)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            float run = 0f;
            for (int i = 0; i < a.Length - 1; i++)
            {
                float len = (a[i + 1] - a[i]).magnitude;
                float u0 = uMetres > 0f ? run / uMetres : 0f, u1 = uMetres > 0f ? (run + len) / uMetres : 1f;
                run += len;
                for (int side = 0; side < (bothSides ? 2 : 1); side++)
                {
                    int k = v.Count;
                    v.Add(new Vector3(a[i].x, ya, a[i].y));
                    v.Add(new Vector3(a[i + 1].x, ya, a[i + 1].y));
                    v.Add(new Vector3(b[i + 1].x, yb, b[i + 1].y));
                    v.Add(new Vector3(b[i].x, yb, b[i].y));
                    uv.Add(new Vector2(u0, 0f)); uv.Add(new Vector2(u1, 0f)); uv.Add(new Vector2(u1, vTiles)); uv.Add(new Vector2(u0, vTiles));
                    if (side == 0) tris.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                    else tris.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
                }
            }
            var m = new Mesh { name = "Strip" };
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ sky and land

        /// <summary>The world beyond the stands: dark parkland out to the horizon under the evening sky.</summary>
        private static void BuildSurroundings(Transform t)
        {
            var land = Shapes.MeshObject("Parkland", t, Shapes.FlatQuad(720f, 720f), Mat.Lit(new Color(0.05f, 0.1f, 0.08f), 0.02f));
            land.transform.localPosition = new Vector3(0f, -0.1f, 0f);

            var sky = new Material(GameAssets.Instance.Unlit) { name = "sky" };
            sky.SetTexture("_BaseMap", SkyGradient());
            sky.SetColor("_BaseColor", Color.white);
            sky.SetFloat("_Cull", 0f);
            ContentPack.Bind(sky, "sky");
            var dome = Shapes.MeshObject("Sky", t, SkyDome(350f), sky);
            dome.GetComponent<MeshRenderer>().receiveShadows = false;
        }

        private static Texture2D _skyGradient;

        /// <summary>A plain dusk gradient: what the sky looks like until the painted one arrives.</summary>
        private static Texture2D SkyGradient()
        {
            if (_skyGradient != null) return _skyGradient;
            const int h = 64;
            var tex = new Texture2D(2, h, TextureFormat.RGBA32, false) { name = "sky", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var ground = new Color(0.03f, 0.05f, 0.09f);
            var low = new Color(0.2f, 0.33f, 0.62f);
            var mid = new Color(0.04f, 0.1f, 0.3f);
            var top = new Color(0.015f, 0.03f, 0.105f);
            var px = new Color32[2 * h];
            for (int y = 0; y < h; y++)
            {
                float elev = -9f + y / (float)(h - 1) * 99f;
                Color c = elev < 0f ? Color.Lerp(ground, low, Mathf.InverseLerp(-1.2f, 0f, elev))
                    : elev < 22f ? Color.Lerp(low, mid, Mathf.SmoothStep(0f, 1f, elev / 22f))
                    : Color.Lerp(mid, top, Mathf.SmoothStep(0f, 1f, (elev - 22f) / 53f));
                px[y * 2] = px[y * 2 + 1] = c;
            }
            tex.SetPixels32(px);
            tex.Apply(false);
            return _skyGradient = tex;
        }

        /// <summary>A bowl seen from inside, from just under the horizon up to straight overhead.</summary>
        private static Mesh SkyDome(float radius, int segments = 48, int rings = 12)
        {
            var verts = new Vector3[(rings + 1) * (segments + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[rings * segments * 6];
            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings;
                float elev = Mathf.Lerp(-9f, 90f, v) * Mathf.Deg2Rad;
                for (int s = 0; s <= segments; s++)
                {
                    float a = s / (float)segments * Mathf.PI * 2f;
                    int i = r * (segments + 1) + s;
                    verts[i] = new Vector3(Mathf.Cos(a) * Mathf.Cos(elev), Mathf.Sin(elev), Mathf.Sin(a) * Mathf.Cos(elev)) * radius;
                    uvs[i] = new Vector2(s / (float)segments, v);
                }
            }
            int k = 0;
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < segments; s++)
            {
                int i0 = r * (segments + 1) + s, i1 = i0 + 1, i2 = i0 + segments + 1, i3 = i2 + 1;
                tris[k++] = i0; tris[k++] = i1; tris[k++] = i2;
                tris[k++] = i1; tris[k++] = i3; tris[k++] = i2;
            }
            var mesh = new Mesh { name = "SkyDome", vertices = verts, uv = uvs, triangles = tris };
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------ lower stands

        /// <summary>A stepped stand. Its local +Z points away from the pitch; <paramref name="yaw"/> turns it.</summary>
        private static void BuildStand(Transform parent, CrowdAnimator crowd, Vector3 origin, float yaw, float length, int tiers,
            Material concrete, Material seats, float density)
        {
            var stand = new GameObject("Stand").transform;
            stand.SetParent(parent, false);
            stand.localPosition = origin;
            stand.localRotation = Quaternion.Euler(0, yaw, 0);
            const float step = 1.1f, rise = 0.55f;
            var rng = new System.Random((int)(origin.x * 13 + origin.z * 7));
            for (int k = 0; k < tiers; k++)
            {
                float z = k * step;
                float y = 0.9f + k * rise;
                Shapes.Box(stand, new Vector3(0, y * 0.5f, z + step * 0.5f), new Vector3(length, y, step), concrete, "Tier");
                Shapes.Box(stand, new Vector3(0, y + 0.12f, z + step * 0.35f), new Vector3(length - 0.4f, 0.24f, 0.45f), seats, "Seats");
                int count = Mathf.RoundToInt(length / 0.62f);
                for (int i = 0; i < count; i++)
                {
                    if (rng.NextDouble() > 0.9 * density) continue;
                    float x = -length * 0.5f + 0.31f + i * (length - 0.62f) / Mathf.Max(1, count - 1);
                    var local = new Vector3(x + (float)(rng.NextDouble() - 0.5) * 0.12f, y + 0.55f, z + step * 0.5f);
                    crowd.Add(stand.TransformPoint(local), stand.rotation, rng.Next(), (float)rng.NextDouble());
                }
            }
            // Back wall.
            Shapes.Box(stand, new Vector3(0, (0.9f + tiers * rise) * 0.5f + 0.6f, tiers * step + 0.15f), new Vector3(length, 0.9f + tiers * rise + 1.2f, 0.3f), concrete, "BackWall");
        }
    }
}
