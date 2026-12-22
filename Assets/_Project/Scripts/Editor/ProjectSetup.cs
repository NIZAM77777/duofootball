using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace MFR.Editor
{
    /// <summary>Applies the project-wide player settings. Run from batch mode or the menu.</summary>
    public static class ProjectSetup
    {
        public const string BundleId = "com.firstoption.goalrusharena";
        public const string ProductName = "Goal Rush Arena";

        [MenuItem("MFR/Apply Project Settings")]
        public static void Apply()
        {
            PlayerSettings.companyName = "FIRST OPTION";
            PlayerSettings.productName = ProductName;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, BundleId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, BundleId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, BundleId);
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.Android.bundleVersionCode = 1;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.preferredInstallLocation = AndroidPreferredInstallLocation.Auto;
            // Classic activity entry point: our invite-link intent filter merges into UnityPlayerActivity.
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
            PlayerSettings.iOS.iOSUrlSchemes = new[] { MFR.Core.Net.InviteLink.Scheme };

            // No "Made with Unity" screen: it held every start-up for a few seconds and its logo texture was the
            // biggest single asset in the web download. Optional on every licence since Unity 6.
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;

            AssetDatabase.SaveAssets();
            Debug.Log("[MFR] Project settings applied.");
        }

        public static void ApplyAndSwitchToAndroid()
        {
            Apply();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            AssetDatabase.SaveAssets();
        }
    }
}
