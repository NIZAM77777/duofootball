using UnityEngine;
using UnityEngine.InputSystem;

namespace MFR.Game
{
    /// <summary>What the device and build can do: web or app, touch or keyboard, online play or offline only.</summary>
    public static class Platform
    {
        /// <summary>A browser build (CrazyGames and other web portals).</summary>
        public static bool IsWeb =>
#if UNITY_WEBGL && !UNITY_EDITOR
            true;
#else
            false;
#endif

        /// <summary>
        /// Quick match, ranked and Wi-Fi rooms need the app (sockets and matchmaking services browsers don't have).
        /// </summary>
        public static bool OnlineAvailable => !IsWeb && !ForceOffline;

        /// <summary>
        /// Rooms with friends: in the app over the internet or Wi-Fi, in a browser peer to peer over WebRTC
        /// (friends join with an invite link).
        /// </summary>
        public static bool FriendsAvailable => OnlineAvailable || (IsWeb && MFR.Net.WebPeer.Supported);

        /// <summary>Developer flag "-mfroffline": preview the web build's offline menus in a desktop build.</summary>
        private static bool ForceOffline => _forceOffline ??= System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-mfroffline") >= 0;
        private static bool? _forceOffline;

        /// <summary>Phone vibration exists only in the app.</summary>
        public static bool HasHaptics => Application.isMobilePlatform && !IsWeb;

        private static bool _touchSeen;

        /// <summary>Developer flag "-mfrtouch": show the phone controls in a desktop build (for screenshots).</summary>
        private static bool ForceTouch => _forceTouch ??= System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-mfrtouch") >= 0;
        private static bool? _forceTouch;

        /// <summary>
        /// Show on-screen joystick and buttons: always on phones and tablets (also in a mobile browser), and on a
        /// desktop as soon as someone touches the screen.
        /// </summary>
        public static bool WantsTouchControls
        {
            get
            {
                if (Application.isMobilePlatform || ForceTouch) return true;
                // On CrazyGames the portal says what the device is (they ask games not to guess from touch support).
                string device = CrazyGames.DeviceType;
                if (device == "mobile" || device == "tablet") return true;
                if (!_touchSeen)
                {
                    var ts = Touchscreen.current;
                    if (ts != null && ts.primaryTouch.press.isPressed) _touchSeen = true;
                }
                return _touchSeen;
            }
        }
    }
}
