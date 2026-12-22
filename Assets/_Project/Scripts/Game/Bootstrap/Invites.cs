using MFR.Core.Net;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>
    /// Invite links. Hosts share "goalrusharena://join/CODE" through the phone's share sheet (WhatsApp, SMS…);
    /// tapping it opens the game straight into the room. Links pasted into the game, or copied before opening it,
    /// work too.
    /// </summary>
    public static class Invites
    {
        /// <summary>A room code from a link that opened the app, waiting for the menu to join it.</summary>
        public static string Pending { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            Application.deepLinkActivated -= OnDeepLink;
            Application.deepLinkActivated += OnDeepLink;
            if (!string.IsNullOrEmpty(Application.absoluteURL)) OnDeepLink(Application.absoluteURL);
        }

        private static void OnDeepLink(string url)
        {
            var code = InviteLink.Parse(url);
            if (code == null) return;
            Pending = code;
            // Already on the menu: join right away. In a match: the menu picks it up when we get back.
            if (MainMenu.Current != null) MainMenu.Current.JoinPendingInvite();
        }

        /// <summary>An invite that arrived another way (a web page's invite link, the portal's join listener).</summary>
        public static void SetPending(string code) => Pending = code;

        /// <summary>Takes the pending invite (once).</summary>
        public static string TakePending()
        {
            var c = Pending;
            Pending = null;
            return c;
        }

        /// <summary>Invite found on the clipboard (a link or message containing one), if any.</summary>
        public static string FromClipboard()
        {
            string text = GUIUtility.systemCopyBuffer;
            return string.IsNullOrEmpty(text) || !text.Contains(InviteLink.Scheme) ? null : InviteLink.Parse(text);
        }

        public static void Copy(string text) => GUIUtility.systemCopyBuffer = text;

        /// <summary>Opens the system share sheet with the invite (copies it to the clipboard where sharing isn't available).</summary>
        public static bool Share(string text)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var intentClass = new AndroidJavaClass("android.content.Intent"))
                using (var intent = new AndroidJavaObject("android.content.Intent"))
                {
                    intent.Call<AndroidJavaObject>("setAction", intentClass.GetStatic<string>("ACTION_SEND"));
                    intent.Call<AndroidJavaObject>("setType", "text/plain");
                    intent.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_TEXT"), text);
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    using (var chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, "Invite a friend"))
                        activity.Call("startActivity", chooser);
                }
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[MFR] share failed: " + e.Message);
            }
#endif
            Copy(text);
            return false;
        }
    }
}
