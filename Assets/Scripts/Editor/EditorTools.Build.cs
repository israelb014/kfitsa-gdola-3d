using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Kfitsa3D
{
    public static partial class EditorTools
    {
        static string[] Scenes => EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();

        static void Build(BuildTarget target, BuildTargetGroup group, string path, BuildOptions opt = BuildOptions.None)
        {
            ProjectSettingsStep();
            if (EditorUserBuildSettings.activeBuildTarget != target) EditorUserBuildSettings.SwitchActiveBuildTarget(group, target);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = Scenes, locationPathName = path, target = target, targetGroup = group, options = opt });
            var s = report.summary;
            Debug.Log($"BUILD {target} {s.result} size={s.totalSize / 1048576}MB errors={s.totalErrors} time={s.totalTime}");
            if (s.result != BuildResult.Succeeded) { Debug.LogError("BUILD FAILED"); EditorApplication.Exit(1); }
        }

        public static void BuildLinux() => Build(BuildTarget.StandaloneLinux64, BuildTargetGroup.Standalone, "Builds/Linux/KfitsaGdola3D.x86_64");
        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, BuildTargetGroup.Standalone, "Builds/Windows/KfitsaGdola3D.exe");

        public static void BuildWebGL()
        {
            PlayerSettings.WebGL.template = "PROJECT:Kfitsa";
            Build(BuildTarget.WebGL, BuildTargetGroup.WebGL, "Builds/WebGL");
        }

        /// Keystore path and passwords come only from the environment (tools/build_android.sh sources ~/keystores/kfitsa-gdola-3d.env).
        public static void BuildAndroid()
        {
            string ks = Environment.GetEnvironmentVariable("KFITSA3D_KEYSTORE"), pass = Environment.GetEnvironmentVariable("KFITSA3D_KEYSTORE_PASS");
            string alias = Environment.GetEnvironmentVariable("KFITSA3D_KEY_ALIAS"), kpass = Environment.GetEnvironmentVariable("KFITSA3D_KEY_PASS");
            if (string.IsNullOrEmpty(ks) || !File.Exists(ks) || string.IsNullOrEmpty(pass)) { Debug.LogError("BUILD FAILED: keystore env missing"); EditorApplication.Exit(1); return; }
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = ks; PlayerSettings.Android.keystorePass = pass;
            PlayerSettings.Android.keyaliasName = alias; PlayerSettings.Android.keyaliasPass = kpass;
            EditorUserBuildSettings.buildAppBundle = false;
            try { Build(BuildTarget.Android, BuildTargetGroup.Android, $"Builds/Android/kfitsa-gdola-3d-{Version}.apk"); }
            finally
            {
                PlayerSettings.Android.keystorePass = ""; PlayerSettings.Android.keyaliasPass = "";
                PlayerSettings.Android.keystoreName = ""; PlayerSettings.Android.useCustomKeystore = false;
                AssetDatabase.SaveAssets();
            }
        }
    }
}

namespace Kfitsa3D
{
    public static partial class EditorTools
    {
        /// Regenerate materials, animators, prefabs and scenes (no reimport of models).
        public static void Content() { TagsAndLayers(); BuildVolumes(); MaterialsStep(); AnimationStep(); PrefabStep(); SceneStep(); AssetDatabase.SaveAssets(); Log("CONTENT OK"); }
        public static void ContentLinux() { Content(); BuildLinux(); }
    }
}
