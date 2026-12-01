using System.Text.RegularExpressions;

namespace MFR.Core.Net
{
    /// <summary>
    /// Invite links: "minifootballrivals://join/K7PQ2M". Tapping one opens the game straight into the room; pasting
    /// one (or any message containing one, or a bare code) into the game joins too.
    /// </summary>
    public static class InviteLink
    {
        public const string Scheme = "minifootballrivals";
        public const string Host = "join";

        private static readonly Regex LinkPattern = new Regex(Scheme + @"://" + Host + @"/([A-Za-z0-9\-]{6,8})", RegexOptions.IgnoreCase);

        public static string Make(string roomCode) => $"{Scheme}://{Host}/{RoomCode.Normalize(roomCode)}";

        /// <summary>The room code in a link, a message containing a link, or a bare code; null if none.</summary>
        public static string Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var m = LinkPattern.Match(text);
            if (m.Success)
            {
                string code = RoomCode.Normalize(m.Groups[1].Value);
                return RoomCode.IsValid(code) ? code : null;
            }
            string bare = RoomCode.Normalize(text.Trim());
            return RoomCode.IsValid(bare) ? bare : null;
        }

        /// <summary>The message shared to chat apps.</summary>
        public static string ShareText(string roomCode, string hostName) =>
            $"{hostName} invited you to a Mini Football Rivals match!\nTap to join: {Make(roomCode)}\nOr enter room code {RoomCode.Normalize(roomCode)} in Play with Friends.";
    }
}
