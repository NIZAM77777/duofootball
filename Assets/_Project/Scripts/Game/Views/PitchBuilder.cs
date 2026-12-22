using MFR.Core;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>Builds the pitch, markings, goals, nets and boards from MatchConfig.</summary>
    public static class PitchBuilder
    {
        private const float LineWidth = 0.12f;
        private const float LineY = 0.006f;

        public static readonly string[] Sponsors =
        {
            "ZAPPO COLA", "KICKR", "VOLT BOOTS", "SNAKKO", "BLITZ ENERGY", "PIXEL PHONES", "FIZZBERRY", "TURBO TYRES",
            "MEGA MUNCH", "SKYHOP AIR",
        };

        private static readonly Color[] BoardColors =
        {
            new Color(0.95f, 0.25f, 0.3f), new Color(0.15f, 0.2f, 0.35f), new Color(1f, 0.78f, 0.15f),
            new Color(0.1f, 0.6f, 0.95f), new Color(0.45f, 0.85f, 0.3f), new Color(0.55f, 0.3f, 0.9f),
        };

        public static GameObject Build(MatchConfig c, Transform parent = null)
        {
            var root = new GameObject("Pitch");
            if (parent != null) root.transform.SetParent(parent, false);
            var t = root.transform;
            float hl = c.PitchLength * 0.5f, hw = c.PitchWidth * 0.5f;

            // Surroundings and grass.
            float apronX = c.PitchLength + 30f, apronZ = c.PitchWidth + 26f;
            var apronMat = Mat.LitTextured(Texture2D.whiteTexture, new Color(0.17f, 0.39f, 0.16f), 0.05f);
            ContentPack.Bind(apronMat, "apron", Color.white);
            var apron = Shapes.MeshObject("Apron", t, Shapes.FlatQuad(apronX, apronZ, apronX / 9f, apronZ / 9f), apronMat);
            apron.transform.localPosition = new Vector3(0f, -0.02f, 0f);
            apron.GetComponent<MeshRenderer>().receiveShadows = true;
            // The built-in turf shows at once; the detailed one from the content pack replaces it when it lands.
            var turf = Mat.LitTextured(Textures.Grass(), Color.white, 0.08f);
            ContentPack.Bind(turf, "pitch");
            var grass = Shapes.MeshObject("Grass", t, Shapes.FlatQuad(c.PitchLength + 1f, c.PitchWidth + 1f), turf);
            grass.GetComponent<MeshRenderer>().receiveShadows = true;

            // Markings.
            var line = Mat.Unlit(Palette.Line);
            Line(t, new Vector3(0, LineY, -hw), c.PitchLength, true, line);
            Line(t, new Vector3(0, LineY, hw), c.PitchLength, true, line);
            Line(t, new Vector3(-hl, LineY, 0), c.PitchWidth, false, line);
            Line(t, new Vector3(hl, LineY, 0), c.PitchWidth, false, line);
            Line(t, new Vector3(0, LineY, 0), c.PitchWidth, false, line);
            Shapes.MeshObject("CentreCircle", t, Shapes.Ring(4f, LineWidth), line).transform.localPosition = new Vector3(0, LineY, 0);
            Shapes.MeshObject("CentreSpot", t, Shapes.Disc(0.18f), line).transform.localPosition = new Vector3(0, LineY, 0);
            for (int s = -1; s <= 1; s += 2)
            {
                float lineX = s * hl;
                float depth = c.GoalAreaDepth;
                float half = c.GoalAreaWidth * 0.5f;
                Line(t, new Vector3(lineX - s * depth, LineY, 0), c.GoalAreaWidth, false, line);
                Line(t, new Vector3(lineX - s * depth * 0.5f, LineY, -half), depth, true, line);
                Line(t, new Vector3(lineX - s * depth * 0.5f, LineY, half), depth, true, line);
                Shapes.MeshObject("Spot", t, Shapes.Disc(0.15f), line).transform.localPosition = new Vector3(lineX - s * 6f, LineY, 0);
                for (int z = -1; z <= 1; z += 2)
                {
                    float start = s > 0 ? (z > 0 ? 180f : 90f) : (z > 0 ? 270f : 0f);
                    var arc = Shapes.MeshObject("Corner", t, Shapes.Ring(1f, LineWidth, start, start + 90f, 16), line);
                    arc.transform.localPosition = new Vector3(lineX, LineY, z * hw);
                }
                BuildGoal(t, c, s);
            }

            BuildBoards(t, c);
            return root;
        }

        private static void Line(Transform t, Vector3 center, float length, bool alongX, Material m)
        {
            var go = Shapes.MeshObject("Line", t, alongX ? Shapes.FlatQuad(length + LineWidth, LineWidth) : Shapes.FlatQuad(LineWidth, length + LineWidth), m);
            go.transform.localPosition = center;
        }

        private static void BuildGoal(Transform parent, MatchConfig c, int side)
        {
            var goal = new GameObject(side < 0 ? "Goal_Blue" : "Goal_Red").transform;
            goal.SetParent(parent, false);
            float x = side * c.PitchLength * 0.5f;
            float back = x + side * c.GoalDepth;
            float hgw = c.GoalWidth * 0.5f, h = c.GoalHeight, r = c.PostRadius;
            var white = Mat.Lit(Color.white, 0.7f);
            var dark = Mat.Lit(new Color(0.75f, 0.75f, 0.78f), 0.4f);

            foreach (float z in new[] { -hgw, hgw })
            {
                Shapes.Pole(goal, new Vector3(x, 0, z), r, h, white, "Post").GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                Shapes.Pole(goal, new Vector3(back, 0, z), r * 0.5f, h * 0.85f, dark, "BackPost");
                Shapes.Bar(goal, new Vector3(x, h, z), new Vector3(back, h * 0.85f, z), r * 0.5f, dark, "RoofBar");
                Shapes.Bar(goal, new Vector3(x, 0.03f, z), new Vector3(back, 0.03f, z), r * 0.5f, dark, "GroundBar");
            }
            Shapes.Bar(goal, new Vector3(x, h, -hgw - r), new Vector3(x, h, hgw + r), r, white, "Crossbar");
            Shapes.Bar(goal, new Vector3(back, h * 0.85f, -hgw), new Vector3(back, h * 0.85f, hgw), r * 0.5f, dark, "BackBar");

            var net = Mat.UnlitTransparent(new Color(1f, 1f, 1f, 0.85f), Textures.Net());
            // Back net.
            var backNet = Shapes.MeshObject("NetBack", goal, Shapes.WallQuad(c.GoalWidth, h * 0.85f, c.GoalWidth * 4f, h * 0.85f * 4f), net);
            backNet.transform.localPosition = new Vector3(back, 0, 0);
            backNet.transform.localRotation = Quaternion.Euler(0, 90, 0);
            // Side nets.
            foreach (float z in new[] { -hgw, hgw })
            {
                var sideNet = Shapes.MeshObject("NetSide", goal, Shapes.WallQuad(c.GoalDepth, h, c.GoalDepth * 4f, h * 4f), net);
                sideNet.transform.localPosition = new Vector3((x + back) * 0.5f, 0, z);
            }
            // Roof net (sloping).
            var slope = new Vector3(side * c.GoalDepth, -h * 0.15f, 0f);
            var roof = Shapes.MeshObject("NetRoof", goal, Shapes.WallQuad(c.GoalWidth, slope.magnitude, c.GoalWidth * 4f, slope.magnitude * 4f), net);
            roof.transform.localPosition = new Vector3(x, h, 0);
            var up = slope.normalized;
            roof.transform.localRotation = Quaternion.LookRotation(new Vector3(-up.y, up.x, 0f), up);
            goal.gameObject.AddComponent<GoalNet>().Init(backNet.transform);
        }

        private static void BuildBoards(Transform parent, MatchConfig c)
        {
            var boards = new GameObject("Boards").transform;
            boards.SetParent(parent, false);
            float hl = c.PitchLength * 0.5f, hw = c.PitchWidth * 0.5f;
            const float height = 0.9f, thick = 0.15f, panel = 5f;
            var canvas = Ui.WorldCanvas("BoardText", boards);
            int k = 0;

            // Long sides.
            for (int s = -1; s <= 1; s += 2)
            {
                for (float x0 = -hl - 0.5f; x0 < hl + 0.5f - 0.01f; x0 += panel)
                {
                    float len = Mathf.Min(panel, hl + 0.5f - x0);
                    var pos = new Vector3(x0 + len * 0.5f, height * 0.5f, s * (hw + 0.3f));
                    var col = BoardColors[k % BoardColors.Length];
                    Shapes.Box(boards, pos, new Vector3(len - 0.05f, height, thick), Mat.Lit(col, 0.5f), "Board");
                    var face = Quaternion.LookRotation(new Vector3(0, 0, s));
                    Ui.WorldText(canvas, Sponsors[k % Sponsors.Length], pos - new Vector3(0, 0, s * (thick * 0.5f + 0.01f)), face, len - 0.4f, height * 0.75f, TextOn(col));
                    k++;
                }
            }
            // Ends, either side of the goal mouth.
            for (int s = -1; s <= 1; s += 2)
            {
                for (int z = -1; z <= 1; z += 2)
                {
                    float zIn = z * (c.GoalWidth * 0.5f + 0.15f), zOut = z * (hw + 0.4f);
                    float len = Mathf.Abs(zOut - zIn);
                    var pos = new Vector3(s * (hl + 0.3f), height * 0.5f, (zIn + zOut) * 0.5f);
                    var col = BoardColors[k % BoardColors.Length];
                    Shapes.Box(boards, pos, new Vector3(thick, height, len), Mat.Lit(col, 0.5f), "Board");
                    var face = Quaternion.LookRotation(new Vector3(s, 0, 0));
                    Ui.WorldText(canvas, Sponsors[k % Sponsors.Length], pos - new Vector3(s * (thick * 0.5f + 0.01f), 0, 0), face, len - 0.6f, height * 0.75f, TextOn(col));
                    k++;
                }
                // Low wall behind the goal.
                Shapes.Box(boards, new Vector3(s * (hl + c.GoalDepth + 0.6f), height * 0.5f, 0), new Vector3(thick, height, c.GoalWidth + 0.6f), Mat.Lit(Palette.Ink, 0.3f), "GoalWall");
            }
        }

        private static Color TextOn(Color bg) => (bg.r * 0.3f + bg.g * 0.59f + bg.b * 0.11f) > 0.6f ? Palette.Ink : Color.white;
    }
}
