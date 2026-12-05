using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Kfitsa3D
{
    /// Command-line project setup. Run: tools/unity.sh setup Setup
    /// Every step is idempotent, so the whole project can be regenerated from the downloaded assets.
    public static partial class EditorTools
    {
        public const string Version = "0.2.0";
        public const int AndroidCode = 2;
        static void Log(string s) => Debug.Log("STEP " + s);
        static void Warn(string s) => Debug.LogWarning("WARN3D " + s);

        public static void Setup()
        {
            ProjectSettingsStep();
            TagsAndLayers();
            ImportTMP();
            AssetDatabase.Refresh();
            RenderPipelineStep();
            FontStep();
            ModelImportStep();
            MaterialsStep();
            AnimationStep();
            PrefabStep();
            SceneStep();
            AssetDatabase.SaveAssets();
            Log("SETUP OK");
        }

        // ------------------------------------------------------------------ project settings
        public static void ProjectSettingsStep()
        {
            PlayerSettings.companyName = "Kfitsa";
            PlayerSettings.productName = "קפיצה גדולה 3D";
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = false;
            PlayerSettings.visibleInBackground = false;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.ibfix.kfitsagdola3d");
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.ibfix.kfitsagdola3d");
            PlayerSettings.Android.bundleVersionCode = AndroidCode;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)34;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false; PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true; PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.Android.startInFullscreen = true;
            PlayerSettings.Android.renderOutsideSafeArea = true;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.None;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.WebGL.memorySize = 512;
            PlayerSettings.stripEngineCode = true;
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            SetInt(so, "activeInputHandler", 1);
            SetInt(so, "androidPredictiveBackSupport", 0);
            so.ApplyModifiedPropertiesWithoutUndo();
            // icon
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Icon.png");
            if (icon)
            {
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
                PlayerSettings.SetIcons(NamedBuildTarget.Standalone, new[] { icon }, IconKind.Any);
            }
            Log("project settings");
        }

        static void SetInt(SerializedObject so, string prop, int v) { var p = so.FindProperty(prop); if (p != null) p.intValue = v; }

        public static void TagsAndLayers()
        {
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tm.FindProperty("layers");
            void L(int i, string n) { layers.GetArrayElementAtIndex(i).stringValue = n; }
            L(8, "Player"); L(9, "Enemy"); L(10, "Trigger"); L(11, "Deco"); L(12, "Barrier");
            var tags = tm.FindProperty("tags");
            foreach (var t in new[] { "Stone", "Sand", "NoWall", "NoSlide", "Unsafe" })
            {
                bool has = false; for (int i = 0; i < tags.arraySize; i++) if (tags.GetArrayElementAtIndex(i).stringValue == t) has = true;
                if (!has) { tags.InsertArrayElementAtIndex(tags.arraySize); tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = t; }
            }
            tm.ApplyModifiedPropertiesWithoutUndo();
            Physics.IgnoreLayerCollision(8, 9, true);   // enemies are detected by overlap, not pushed
            Physics.IgnoreLayerCollision(9, 9, true);
            Physics.IgnoreLayerCollision(12, 9, true);
            Physics.IgnoreLayerCollision(11, 8, true); Physics.IgnoreLayerCollision(11, 9, true);
            Log("tags & layers");
        }

        static void ImportTMP()
        {
            if (File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset")) return;
            string pkg = Directory.GetDirectories("Library/PackageCache", "com.unity.ugui*").Select(d => Path.Combine(d, "Package Resources/TMP Essential Resources.unitypackage")).FirstOrDefault(File.Exists);
            if (pkg == null) { Warn("TMP essentials package not found"); return; }
            AssetDatabase.ImportPackage(pkg, false);
            Log("TMP essentials imported");
        }

        // ------------------------------------------------------------------ rendering
        public static void RenderPipelineStep()
        {
            var high = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            var low = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            if (!high || !low) { Warn("URP assets missing"); return; }
            const string medPath = "Assets/Settings/Medium_RPAsset.asset";
            if (!File.Exists(medPath)) AssetDatabase.CopyAsset("Assets/Settings/PC_RPAsset.asset", medPath);
            var med = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(medPath);
            var mobileRenderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>("Assets/Settings/Mobile_Renderer.asset");
            var pcRenderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>("Assets/Settings/PC_Renderer.asset");

            void Tune(UniversalRenderPipelineAsset a, ScriptableRendererData r, int shadowRes, float shadowDist, int cascades, bool soft, int msaa, bool hdr, float scale, bool depth, int addLights)
            {
                var so = new SerializedObject(a);
                var list = so.FindProperty("m_RendererDataList");
                list.arraySize = 1; list.GetArrayElementAtIndex(0).objectReferenceValue = r;
                SetInt(so, "m_DefaultRendererIndex", 0);
                SetInt(so, "m_MainLightShadowmapResolution", shadowRes);
                so.FindProperty("m_ShadowDistance").floatValue = shadowDist;
                SetInt(so, "m_ShadowCascadeCount", cascades);
                SetInt(so, "m_SoftShadowsSupported", soft ? 1 : 0);
                SetInt(so, "m_MSAA", msaa);
                SetInt(so, "m_SupportsHDR", hdr ? 1 : 0);
                so.FindProperty("m_RenderScale").floatValue = scale;
                SetInt(so, "m_RequireDepthTexture", depth ? 1 : 0);
                SetInt(so, "m_RequireOpaqueTexture", 0);
                SetInt(so, "m_MainLightShadowsSupported", 1);
                SetInt(so, "m_MainLightRenderingMode", 1);
                SetInt(so, "m_AdditionalLightsRenderingMode", addLights);
                SetInt(so, "m_AdditionalLightsPerObjectLimit", 4);
                SetInt(so, "m_AdditionalLightShadowsSupported", 0);
                SetInt(so, "m_SupportsDynamicBatching", 0);
                SetInt(so, "m_UseSRPBatcher", 1);
                SetInt(so, "m_ColorGradingMode", hdr ? 1 : 0);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(a);
            }
            Tune(high, pcRenderer, 2048, 70, 2, true, 4, true, 1f, true, 1);
            Tune(med, mobileRenderer, 2048, 55, 2, true, 2, true, 1f, true, 1);
            Tune(low, mobileRenderer, 1024, 38, 1, false, 1, false, 1f, true, 2);   // 2 = per-vertex additional lights
            // SSAO only on high (PC renderer keeps its ScreenSpaceAmbientOcclusion feature)
            foreach (var f in pcRenderer.rendererFeatures) if (f) { f.SetActive(true); EditorUtility.SetDirty(f); }
            var ssao = pcRenderer.rendererFeatures.FirstOrDefault(f => f && f.GetType().Name.Contains("AmbientOcclusion"));
            if (ssao)
            {
                var sso = new SerializedObject(ssao);
                var settings = sso.FindProperty("m_Settings");
                if (settings != null)
                {
                    var intensity = settings.FindPropertyRelative("Intensity"); if (intensity != null) intensity.floatValue = .55f;
                    var radius = settings.FindPropertyRelative("Radius"); if (radius != null) radius.floatValue = .3f;
                    var after = settings.FindPropertyRelative("AfterOpaque"); if (after != null) after.boolValue = false;
                }
                sso.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (var r in new[] { pcRenderer, mobileRenderer })
            {
                var so = new SerializedObject(r);
                SetInt(so, "m_RenderingMode", 0);          // Forward
                SetInt(so, "m_DepthPrimingMode", 0);
                SetInt(so, "m_CopyDepthMode", 0);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            GraphicsSettings.defaultRenderPipeline = high;

            // quality levels: Low / Medium / High
            var qs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var levels = qs.FindProperty("m_QualitySettings");
            while (levels.arraySize > 3) levels.DeleteArrayElementAtIndex(levels.arraySize - 1);
            while (levels.arraySize < 3) levels.InsertArrayElementAtIndex(levels.arraySize);
            string[] names = { "Low", "Medium", "High" };
            UniversalRenderPipelineAsset[] assets = { low, med, high };
            for (int i = 0; i < 3; i++)
            {
                var e = levels.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("name").stringValue = names[i];
                e.FindPropertyRelative("customRenderPipeline").objectReferenceValue = assets[i];
                e.FindPropertyRelative("vSyncCount").intValue = 1;
                e.FindPropertyRelative("antiAliasing").intValue = 0;
                e.FindPropertyRelative("anisotropicTextures").intValue = i == 0 ? 0 : 1;
                e.FindPropertyRelative("globalTextureMipmapLimit").intValue = i == 0 ? 1 : 0;
                e.FindPropertyRelative("lodBias").floatValue = i == 0 ? .6f : i == 1 ? 1f : 1.6f;
                e.FindPropertyRelative("skinWeights").intValue = i == 0 ? 2 : 4;
                e.FindPropertyRelative("realtimeReflectionProbes").intValue = 0;
                e.FindPropertyRelative("softParticles").intValue = 0;
            }
            var per = qs.FindProperty("m_PerPlatformDefaultQuality");
            for (int i = 0; i < per.arraySize; i++)
            {
                var e = per.GetArrayElementAtIndex(i);
                string plat = e.FindPropertyRelative("first").stringValue;
                e.FindPropertyRelative("second").intValue = plat == "Android" || plat == "iPhone" ? 0 : plat == "WebGL" ? 1 : 2;
            }
            qs.FindProperty("m_CurrentQuality").intValue = 2;
            qs.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            BuildVolumes();
            Log("render pipeline + quality");
        }

        static void BuildVolumes()
        {
            Directory.CreateDirectory("Assets/Settings");
            VolumeProfile Profile(string path)
            {
                var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
                if (!p) { p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, path); }
                foreach (var c in p.components.ToArray()) { p.Remove(c.GetType()); Object.DestroyImmediate(c, true); }
                return p;
            }
            T Add<T>(VolumeProfile p) where T : VolumeComponent
            {
                var c = p.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, p); return c;
            }
            void Common(VolumeProfile p, float exposure, float sat)
            {
                var b = Add<Bloom>(p); b.intensity.Override(.55f); b.threshold.Override(1.05f); b.scatter.Override(.62f); b.tint.Override(new Color(1, .97f, .9f));
                var t = Add<Tonemapping>(p); t.mode.Override(TonemappingMode.Neutral);
                var ca = Add<ColorAdjustments>(p); ca.postExposure.Override(exposure); ca.contrast.Override(10f); ca.saturation.Override(sat);
                var wb = Add<WhiteBalance>(p); wb.temperature.Override(4f);
                var v = Add<Vignette>(p); v.intensity.Override(.18f); v.smoothness.Override(.45f);
                var lgg = Add<LiftGammaGain>(p); lgg.lift.Override(new Vector4(1, 1, 1.03f, 0)); lgg.gain.Override(new Vector4(1.02f, 1.0f, .98f, 0));
            }
            var game = Profile("Assets/Settings/GameVolume.asset"); Common(game, .15f, 14f);
            var menu = Profile("Assets/Settings/MenuVolume.asset"); Common(menu, .2f, 16f);
            var dof = Add<DepthOfField>(menu); dof.mode.Override(DepthOfFieldMode.Bokeh); dof.focusDistance.Override(5.2f); dof.focalLength.Override(80f); dof.aperture.Override(4.5f);
            // the magic moment: purple-turquoise grading and stronger glow, blended in by MagicDirector
            var magic = Profile("Assets/Settings/MagicVolume.asset");
            var mb = Add<Bloom>(magic); mb.intensity.Override(1.3f); mb.threshold.Override(.9f); mb.scatter.Override(.7f); mb.tint.Override(new Color(.85f, .75f, 1f));
            var mc = Add<ColorAdjustments>(magic); mc.colorFilter.Override(new Color(1f, .86f, 1.06f)); mc.saturation.Override(24f); mc.hueShift.Override(0f); mc.contrast.Override(14f);
            var mw = Add<WhiteBalance>(magic); mw.temperature.Override(-6f); mw.tint.Override(40f);
            var mv = Add<Vignette>(magic); mv.intensity.Override(.3f); mv.color.Override(new Color(.25f, .05f, .4f)); mv.smoothness.Override(.5f);
            var ms = Add<ShadowsMidtonesHighlights>(magic); ms.shadows.Override(new Vector4(.8f, 1.02f, 1.08f, 0)); ms.highlights.Override(new Vector4(1.12f, .96f, 1.1f, 0));
            EditorUtility.SetDirty(game); EditorUtility.SetDirty(menu); EditorUtility.SetDirty(magic);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ font
        public static void FontStep()
        {
            const string path = "Assets/Resources/Fonts/Rubik SDF.asset";
            Directory.CreateDirectory("Assets/Resources/Fonts");
            var src = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Rubik.ttf");
            if (!src) { Warn("Rubik.ttf missing"); return; }
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing) AssetDatabase.DeleteAsset(path);
            var fa = TMP_FontAsset.CreateFontAsset(src, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            fa.name = "Rubik SDF";
            AssetDatabase.CreateAsset(fa, path);
            fa.atlasTextures[0].name = "Rubik SDF Atlas"; AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
            fa.material.name = "Rubik SDF Material"; AssetDatabase.AddObjectToAsset(fa.material, fa);
            // pre-bake Hebrew, digits and punctuation; anything else is added at runtime from the font file
            string chars = " 0123456789.,:;!?-+%/()\"'·•×abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
            for (char c = 'א'; c <= 'ת'; c++) chars += c;
            fa.TryAddCharacters(chars, out string missing);
            if (!string.IsNullOrEmpty(missing)) Warn("font missing: " + missing);
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            // default for TMP
            var settings = Resources.Load<TMP_Settings>("TMP Settings");
            if (settings)
            {
                var so = new SerializedObject(settings);
                var p = so.FindProperty("m_defaultFontAsset"); if (p != null) p.objectReferenceValue = fa;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            Log("font");
        }

        // ------------------------------------------------------------------ models
        public static void ModelImportStep()
        {
            foreach (var path in Models("Assets/Art"))
            {
                var imp = (ModelImporter)AssetImporter.GetAtPath(path);
                bool changed = false;
                void Set<T>(System.Func<T> get, System.Action<T> set, T v) { if (!EqualityComparer<T>.Default.Equals(get(), v)) { set(v); changed = true; } }
                bool chars = path.Contains("/Chars/");
                bool rigged = chars && CharClips.ContainsKey(Path.GetFileNameWithoutExtension(path));
                Set(() => imp.importTangents, v => imp.importTangents = v, ModelImporterTangents.None);
                Set(() => imp.importCameras, v => imp.importCameras = v, false);
                Set(() => imp.importLights, v => imp.importLights = v, false);
                Set(() => imp.isReadable, v => imp.isReadable = v, path.Contains("/Nature/"));   // decoration is static-batched at runtime
                Set(() => imp.meshCompression, v => imp.meshCompression = v, ModelImporterMeshCompression.Off);
                Set(() => imp.addCollider, v => imp.addCollider = v, false);
                Set(() => imp.importAnimation, v => imp.importAnimation = v, rigged);
                Set(() => imp.animationType, v => imp.animationType = v, rigged ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None);
                if (chars) Set(() => imp.bakeAxisConversion, v => imp.bakeAxisConversion = v, true);
                if (changed) imp.SaveAndReimport();
                if (rigged) ConfigureCharClips(path);
            }
            Log("model import");
        }

        /// Takes in each character FBX and whether they loop.
        static readonly Dictionary<string, string[]> CharClips = new Dictionary<string, string[]>
        {
            ["Hero"] = new[] { "Idle", "Run", "Fall", "Skid", "Crouch", "Win" },
            ["Slime"] = new[] { "Walk" }, ["SpikeSlime"] = new[] { "Walk" }, ["Snail"] = new[] { "Walk" }, ["Fly"] = new[] { "Fly" }, ["Frog"] = new[] { "Idle" },
        };

        static void ConfigureCharClips(string path)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            var loops = CharClips[Path.GetFileNameWithoutExtension(path)];
            var clips = imp.defaultClipAnimations;
            bool changed = imp.clipAnimations.Length != clips.Length;
            foreach (var c in clips)
            {
                string n = c.name.Contains("|") ? c.name.Substring(c.name.LastIndexOf('|') + 1) : c.name;
                c.name = n; c.loopTime = System.Array.IndexOf(loops, n) >= 0;
            }
            if (changed || imp.clipAnimations.Zip(clips, (x, y) => x.name != y.name || x.loopTime != y.loopTime).Any(d => d))
            {
                imp.clipAnimations = clips;
                imp.SaveAndReimport();
            }
        }

        static IEnumerable<string> Models(string root) => Directory.GetFiles(root, "*.fbx", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/'));

        // ------------------------------------------------------------------ materials
        static Shader Toon => Shader.Find("Kfitsa3D/Soft");   // soft wrapped lighting with a warm rim, no outlines

        static Material ToonMat(string path, Color color, Texture tex = null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Toon); AssetDatabase.CreateAsset(m, path); }
            m.shader = Toon;
            m.SetColor("_BaseColor", color);
            m.SetTexture("_BaseMap", tex);
            m.SetFloat("_OutlineWidth", .0045f);
            m.SetColor("_OutlineColor", new Color(.2f, .22f, .3f));
            m.SetShaderPassEnabled("SRPDefaultUnlit", true);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Foliage(Material m, float wind, float height, bool clip = true)
        {
            if (clip) { m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", .45f); }
            m.SetFloat("_Cull", 0);
            if (wind > 0) { m.EnableKeyword("_WIND"); m.SetFloat("_Wind", 1); m.SetFloat("_WindStrength", wind); m.SetFloat("_WindHeight", height); }
            m.SetShaderPassEnabled("SRPDefaultUnlit", false);
            m.SetFloat("_RimStrength", .15f); m.SetFloat("_NearFade", 2.2f);
            m.renderQueue = 2450;
        }

        public static void MaterialsStep()
        {
            // Kenney kit: one atlas
            var colormap = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Kit/Textures/colormap.png");
            var kit = ToonMat("Assets/Materials/Kit.mat", Color.white, colormap);
            kit.SetFloat("_RimStrength", .25f); kit.SetFloat("_OutlineWidth", .0032f);
            RemapAll("Assets/Art/Kit", (name, col, tex) => kit);
            // nature
            RemapAll("Assets/Art/Nature", (name, col, tex) =>
            {
                var texMap = new Dictionary<string, string> { ["Leaves_NormalTree"] = "Leaves_NormalTree_C", ["Leaves_Pine"] = "Leaf_Pine_C", ["Leaves_TwistedTree"] = "Leaves_TwistedTree_C", ["Rocks"] = "Rocks_Diffuse", ["PathRocks"] = "PathRocks_Diffuse" };
                string tp = $"Assets/Art/Nature/Textures/{(texMap.TryGetValue(name, out var tn) ? tn : name)}.png";
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(tp) ?? tex as Texture2D;
                var m = ToonMat($"Assets/Materials/Nature/{name}.mat", t ? Color.white : col, t);
                string n = name.ToLowerInvariant();
                if (n.Contains("leaf") || n.Contains("leaves")) Foliage(m, .12f, .15f);
                else if (n.Contains("grass") || n.Contains("flower") || n.Contains("petal") || n.Contains("fern") || n.Contains("plant") || n.Contains("clover") || n.Contains("bush")) Foliage(m, .28f, 1.2f);
                else if (n.Contains("bark")) { m.EnableKeyword("_WIND"); m.SetFloat("_Wind", 1); m.SetFloat("_WindStrength", .05f); m.SetFloat("_WindHeight", .15f); }
                if (n.Contains("rock") || n.Contains("pebble")) m.SetColor("_ShadeColor", new Color(.6f, .64f, .82f));
                return m;
            });
            SideMaterials();

            // particle materials (Resources/FX)
            var pu = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            Material P(string name, string tex, bool additive)
            {
                string path = $"Assets/Resources/FX/{name}.mat"; Directory.CreateDirectory("Assets/Resources/FX");
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m) { m = new Material(pu); AssetDatabase.CreateAsset(m, path); }
                m.shader = pu;
                var t = tex == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Art/Particles/{tex}.png");
                m.SetTexture("_BaseMap", t);
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", additive ? 2 : 0);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                if (additive) m.EnableKeyword("_BLENDMODE_ADD"); else m.DisableKeyword("_BLENDMODE_ADD");
                m.renderQueue = 3000;
                m.SetColor("_BaseColor", Color.white);
                EditorUtility.SetDirty(m); return m;
            }
            P("Smoke", "smoke_04", false); P("Ring", "circle_05", false); P("Spark", "spark_04", true); P("Star", "star_06", true);
            P("Confetti", null, false); P("Droplet", "circle_05", false); P("Fire", "flame_02", true); P("Glow", "light_01", true);
            P("Leaf", "dirt_01", false); P("Trail", "trace_02", true);
            AssetDatabase.SaveAssets();
            Log("materials");
        }

        /// Replace the materials embedded in every model under a folder with our toon materials (by source name).
        static void RemapAll(string folder, System.Func<string, Color, Texture, Material> make, string onlyPath = null)
        {
            foreach (var path in onlyPath != null ? new[] { onlyPath } : Models(folder).ToArray())
            {
                var imp = (ModelImporter)AssetImporter.GetAtPath(path);
                if (imp == null) continue;
                imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
                var embedded = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().ToList();
                var map = imp.GetExternalObjectMap();
                var srcNames = new HashSet<string>(embedded.Select(m => m.name));
                foreach (var k in map.Keys) if (k.type == typeof(Material)) srcNames.Add(k.name);
                bool changed = false;
                foreach (var n in srcNames)
                {
                    var em = embedded.FirstOrDefault(m => m.name == n);
                    Color col = em ? (em.HasProperty("_Color") ? em.GetColor("_Color") : em.HasProperty("_BaseColor") ? em.GetColor("_BaseColor") : Color.white) : Color.white;
                    Texture tex = em ? (em.HasProperty("_MainTex") ? em.GetTexture("_MainTex") : em.HasProperty("_BaseMap") ? em.GetTexture("_BaseMap") : null) : null;
                    var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), n);
                    if (map.TryGetValue(id, out var existing) && existing is Material exm && exm.shader == Toon && !em) { make(n, exm.GetColor("_BaseColor"), exm.GetTexture("_BaseMap")); continue; }
                    var mat = make(n, col, tex);
                    if (!map.TryGetValue(id, out var cur) || cur != mat) { imp.AddRemap(id, mat); changed = true; }
                }
                if (changed) imp.SaveAndReimport();
            }
        }
    }

    /// Bakes smoothed normals into the tangent channel so the outline pass has no gaps on hard-edged models.
    public class SmoothNormalsPostprocessor : AssetPostprocessor
    {
        void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.StartsWith("Assets/Art/")) return;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true)) Bake(mf.sharedMesh);
            foreach (var sm in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) Bake(sm.sharedMesh);
        }

        static void Bake(Mesh m)
        {
            if (!m) return;
            var v = m.vertices; var n = m.normals;
            if (n == null || n.Length != v.Length) return;
            var sum = new Dictionary<Vector3Int, Vector3>();
            Vector3Int K(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 1000), Mathf.RoundToInt(p.y * 1000), Mathf.RoundToInt(p.z * 1000));
            for (int i = 0; i < v.Length; i++) { var k = K(v[i]); sum[k] = (sum.TryGetValue(k, out var s) ? s : Vector3.zero) + n[i]; }
            var t = new Vector4[v.Length];
            for (int i = 0; i < v.Length; i++) { var s = sum[K(v[i])].normalized; if (s.sqrMagnitude < .5f) s = n[i]; t[i] = new Vector4(s.x, s.y, s.z, 1); }
            m.tangents = t;
        }
    }
}
