using MFR.Core;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>The game's colours. Bright, friendly, original.</summary>
    public static class Palette
    {
        public static readonly Color Blue = new Color(0.16f, 0.47f, 1f);
        public static readonly Color BlueDark = new Color(0.08f, 0.22f, 0.6f);
        public static readonly Color Red = new Color(1f, 0.3f, 0.25f);
        public static readonly Color RedDark = new Color(0.6f, 0.1f, 0.1f);
        public static readonly Color Grass = new Color(0.27f, 0.56f, 0.22f);
        public static readonly Color GrassDark = new Color(0.22f, 0.48f, 0.18f);
        public static readonly Color Line = new Color(0.97f, 0.97f, 0.95f);
        public static readonly Color Gold = new Color(1f, 0.82f, 0.2f);
        public static readonly Color Ink = new Color(0.08f, 0.1f, 0.18f);
        public static readonly Color Panel = new Color(0.07f, 0.1f, 0.2f, 0.93f);
        public static readonly Color Concrete = new Color(0.55f, 0.57f, 0.62f);
        public static readonly Color SkyTop = new Color(0.16f, 0.27f, 0.55f);

        public static readonly Color[] Skin =
        {
            new Color(1f, 0.86f, 0.72f), new Color(0.93f, 0.72f, 0.55f),
            new Color(0.72f, 0.5f, 0.34f), new Color(0.45f, 0.3f, 0.2f),
        };

        public static readonly Color[] Hair =
        {
            new Color(0.12f, 0.08f, 0.05f), new Color(0.55f, 0.32f, 0.12f),
            new Color(0.95f, 0.8f, 0.35f), new Color(0.75f, 0.2f, 0.1f), new Color(0.05f, 0.05f, 0.05f),
        };

        /// <summary>Hair colours in CosmeticCatalog order.</summary>
        public static readonly Color[] HairColors =
        {
            new Color(0.12f, 0.08f, 0.05f), new Color(0.55f, 0.32f, 0.12f), new Color(0.95f, 0.8f, 0.35f),
            new Color(0.75f, 0.2f, 0.1f), new Color(0.05f, 0.05f, 0.05f), new Color(0.15f, 0.55f, 1f),
            new Color(1f, 0.45f, 0.75f), new Color(0.92f, 0.92f, 0.95f),
        };

        /// <summary>Boot colours in CosmeticCatalog order.</summary>
        public static readonly Color[] Boots =
        {
            new Color(0.08f, 0.1f, 0.18f), Color.white, new Color(0.6f, 1f, 0.15f),
            new Color(1f, 0.3f, 0.65f), new Color(0.55f, 0.85f, 1f), new Color(1f, 0.78f, 0.2f),
        };

        public static Color TeamColor(Team t) => t == Team.Blue ? Blue : Red;
        /// <summary>Goalkeepers wear a kit that stands out from both teams.</summary>
        public static Color KeeperKit(Team t) => t == Team.Blue ? new Color(0.45f, 0.88f, 0.22f) : new Color(1f, 0.72f, 0.12f);
        public static Color KeeperKitDark(Team t) => t == Team.Blue ? new Color(0.2f, 0.45f, 0.1f) : new Color(0.62f, 0.38f, 0.05f);
        public static Color TeamDark(Team t) => t == Team.Blue ? BlueDark : RedDark;
        public static string TeamName(Team t) => t == Team.Blue ? "BLUE" : "RED";
    }
}
