using System.Threading;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace MFR.Editor
{
    /// <summary>Batch-mode helper: adds the online-play packages at their latest compatible versions.</summary>
    public static class PackageInstaller
    {
        public static void AddOnlinePackages()
        {
            var req = Client.AddAndRemove(new[]
            {
                "com.unity.netcode.gameobjects",
                "com.unity.transport",
                "com.unity.services.multiplayer",
                "com.unity.services.cloudsave",
                "com.unity.services.leaderboards",
            }, null);
            Wait(req);
            if (req.Status == StatusCode.Success)
                foreach (var p in req.Result) Debug.Log($"[MFR] package {p.name}@{p.version}");
            else
                Debug.LogError("[MFR] package add failed: " + req.Error?.message);
        }

        private static void Wait(Request req)
        {
            int ms = 0;
            while (!req.IsCompleted && ms < 600000) { Thread.Sleep(200); ms += 200; }
        }
    }
}
