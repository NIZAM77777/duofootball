using UnityEngine;

namespace MFR.Game
{
    /// <summary>Short vibrations: light on pass, medium on shot, heavy on goal and successful tackle.</summary>
    public static class Haptics
    {
        public enum Strength { Light, Medium, Heavy }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject _vibrator;
        private static int _sdk = -1;
        private static bool _failed;

        private static AndroidJavaObject Vibrator
        {
            get
            {
                if (_vibrator != null) return _vibrator;
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                    _sdk = version.GetStatic<int>("SDK_INT");
                return _vibrator;
            }
        }
#endif

        public static void Play(Strength s)
        {
            if (!GameSettings.Haptics) return;
            long ms = s == Strength.Light ? 12 : s == Strength.Medium ? 28 : 60;
            int amp = s == Strength.Light ? 60 : s == Strength.Medium ? 140 : 255;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_failed) { if (s == Strength.Heavy) Handheld.Vibrate(); return; }
            try
            {
                var v = Vibrator;
                if (v == null) return;
                if (_sdk >= 26)
                {
                    using (var effect = new AndroidJavaClass("android.os.VibrationEffect"))
                    using (var oneShot = effect.CallStatic<AndroidJavaObject>("createOneShot", ms, amp))
                        v.Call("vibrate", oneShot);
                }
                else v.Call("vibrate", ms);
            }
            catch (System.Exception)
            {
                _failed = true;
                if (s == Strength.Heavy) Handheld.Vibrate();
            }
#elif UNITY_IOS && !UNITY_EDITOR
            if (s != Strength.Light) Handheld.Vibrate();
#else
            _ = ms + amp;
#endif
        }

        // Referencing Handheld.Vibrate makes Unity add the VIBRATE permission to the Android manifest.
        public static void FallbackBuzz()
        {
#if UNITY_ANDROID || UNITY_IOS
            Handheld.Vibrate();
#endif
        }
    }
}
