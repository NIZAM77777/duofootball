using MFR.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MFR.Game
{
    /// <summary>A small, colourful stadium: a main stand, two end stands, crowd, floodlights and a scoreboard.</summary>
    public static class StadiumBuilder
    {
        public sealed class Result
        {
            public GameObject Root;
            public CrowdAnimator Crowd;
            public Text ScoreboardText;
            public Text ScoreboardClock;
        }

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

            // Main stand along the far touchline (+Z).
            BuildStand(t, crowd, new Vector3(0f, 0f, hw + 2.2f), 0f, c.PitchLength + 8f, 7, concrete, seatA, 1.0f);
            // End stands behind each goal.
            BuildStand(t, crowd, new Vector3(-(hl + 3.6f), 0f, 0f), -90f, c.PitchWidth - 2f, 4, concrete, seatB, 0.9f);
            BuildStand(t, crowd, new Vector3(hl + 3.6f, 0f, 0f), 90f, c.PitchWidth - 2f, 4, concrete, seatB, 0.9f);

            // Roof over the main stand.
            var roofMat = Mat.Lit(new Color(0.85f, 0.87f, 0.9f), 0.6f);
            Shapes.Box(t, new Vector3(0, 9.2f, hw + 6.8f), new Vector3(c.PitchLength + 10f, 0.3f, 7f), roofMat, "Roof");
            for (int i = -2; i <= 2; i++)
                Shapes.Pole(t, new Vector3(i * 11f, 0, hw + 10.2f), 0.18f, 9.2f, roofMat, "RoofPillar");

            // Floodlights at the four corners.
            var steel = Mat.Lit(new Color(0.35f, 0.37f, 0.42f), 0.5f);
            var lamp = Mat.Emissive(Color.white, new Color(2.2f, 2.1f, 1.8f));
            foreach (var corner in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
            {
                var basePos = new Vector3(corner.x * (hl + 6f), 0f, corner.y * (hw + 7f));
                Shapes.Pole(t, basePos, 0.3f, 17f, steel, "Floodlight");
                var head = Shapes.Box(t, basePos + new Vector3(0, 17.6f, 0), new Vector3(3.2f, 1.8f, 0.4f), steel, "LampHead");
                head.transform.LookAt(new Vector3(0, 0, 0));
                var face = Shapes.Box(head.transform, new Vector3(0, 0, 0.55f), new Vector3(0.9f, 0.85f, 0.5f), lamp, "Lamps");
                face.transform.localScale = new Vector3(0.92f, 0.85f, 0.4f);
            }

            // Scoreboard on the main stand roof.
            var board = Shapes.Box(t, new Vector3(0, 11.6f, hw + 6f), new Vector3(9f, 3.2f, 0.5f), Mat.Lit(Palette.Ink, 0.3f), "Scoreboard");
            Shapes.Box(t, new Vector3(0, 10.1f, hw + 6f), new Vector3(0.4f, 1f, 0.4f), steel, "ScoreboardMount");
            var canvas = Ui.WorldCanvas("ScoreboardText", board.transform.parent);
            var facing = Quaternion.LookRotation(Vector3.forward);
            var front = board.transform.position - new Vector3(0, 0, 0.27f);
            res.ScoreboardText = Ui.WorldText(canvas, "BLUE 0 - 0 RED", front + new Vector3(0, 0.55f, 0), facing, 8.4f, 1.5f, Palette.Gold, 96);
            res.ScoreboardClock = Ui.WorldText(canvas, "03:00", front + new Vector3(0, -0.9f, 0), facing, 6f, 1.1f, Color.white, 80);

            crowd.Finish();
            return res;
        }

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
                    if (rng.NextDouble() > 0.82 * density) continue;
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
