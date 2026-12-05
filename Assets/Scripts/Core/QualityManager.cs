using UnityEngine;

namespace Kfitsa3D
{
    /// Quality presets (Project Settings levels 0 = Low, 1 = Medium, 2 = High, each with its own URP asset)
    /// and first-launch auto-detection.
    public static class QualityManager
    {
        public const int Low = 0, Medium = 1, High = 2;
        public static readonly string[] Names = { "נמוכה", "בינונית", "גבוהה" };

        public static int Detect()
        {
#if UNITY_WEBGL
            return Medium;
#else
            if (Application.isMobilePlatform)
            {
                int mem = SystemInfo.systemMemorySize, gpu = SystemInfo.graphicsMemorySize, cores = SystemInfo.processorCount;
                bool vulkanEs3 = SystemInfo.graphicsShaderLevel >= 45;
                if (mem >= 7000 && cores >= 8 && vulkanEs3) return Medium;
                return Low;
            }
            int vram = SystemInfo.graphicsMemorySize;
            if (vram >= 5000 && SystemInfo.processorCount >= 4) return High;
            if (vram >= 2000) return Medium;
            return Low;
#endif
        }

        public static void Apply(int level)
        {
            level = Mathf.Clamp(level, 0, QualitySettings.names.Length - 1);
            QualitySettings.SetQualityLevel(level, true);
            Application.targetFrameRate = Application.isMobilePlatform ? (level == High ? 60 : 30) : -1;
            QualitySettings.vSyncCount = Application.isMobilePlatform ? 0 : 1;
#if UNITY_ANDROID && !UNITY_EDITOR
            // render below native resolution on phones; UI stays sharp (overlay canvas)
            float scale = level == Low ? .62f : level == Medium ? .8f : 1f;
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (urp) urp.renderScale = scale;
#endif
            Changed?.Invoke(level);
            ApplyCamera(Camera.main);
        }

        public static event System.Action<int> Changed;

        /// Per-camera cost knobs: post-processing off on Low, shorter draw distance for small decoration.
        public static void ApplyCamera(Camera cam)
        {
            if (!cam) return;
            int level = QualitySettings.GetQualityLevel();
            var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (data) data.renderPostProcessing = level != Low;
            var d = new float[32];
            d[Layers.Deco] = level == Low ? 28f : level == Medium ? 50f : 90f;
            cam.layerCullDistances = d; cam.layerCullSpherical = true;
        }
    }
}
