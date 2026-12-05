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
        public const string Version = "0.1.0";
        public const int AndroidCode = 1;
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
            EditorUtility.SetDirty(game); EditorUtility.SetDirty(menu);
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
        static readonly Dictionary<string, string> UAL1 = new Dictionary<string, string>
        {
            ["Hips"] = "DEF-hips", ["Spine"] = "DEF-spine.001", ["Chest"] = "DEF-spine.002", ["UpperChest"] = "DEF-spine.003", ["Neck"] = "DEF-neck", ["Head"] = "DEF-head",
            ["LeftShoulder"] = "DEF-shoulder.L", ["LeftUpperArm"] = "DEF-upper_arm.L", ["LeftLowerArm"] = "DEF-forearm.L", ["LeftHand"] = "DEF-hand.L",
            ["RightShoulder"] = "DEF-shoulder.R", ["RightUpperArm"] = "DEF-upper_arm.R", ["RightLowerArm"] = "DEF-forearm.R", ["RightHand"] = "DEF-hand.R",
            ["LeftUpperLeg"] = "DEF-thigh.L", ["LeftLowerLeg"] = "DEF-shin.L", ["LeftFoot"] = "DEF-foot.L", ["LeftToes"] = "DEF-toe.L",
            ["RightUpperLeg"] = "DEF-thigh.R", ["RightLowerLeg"] = "DEF-shin.R", ["RightFoot"] = "DEF-foot.R", ["RightToes"] = "DEF-toe.R",
        };
        static readonly Dictionary<string, string> UAL2 = new Dictionary<string, string>
        {
            ["Hips"] = "pelvis", ["Spine"] = "spine_01", ["Chest"] = "spine_02", ["UpperChest"] = "spine_03", ["Neck"] = "neck_01", ["Head"] = "Head",
            ["LeftShoulder"] = "clavicle_l", ["LeftUpperArm"] = "upperarm_l", ["LeftLowerArm"] = "lowerarm_l", ["LeftHand"] = "hand_l",
            ["RightShoulder"] = "clavicle_r", ["RightUpperArm"] = "upperarm_r", ["RightLowerArm"] = "lowerarm_r", ["RightHand"] = "hand_r",
            ["LeftUpperLeg"] = "thigh_l", ["LeftLowerLeg"] = "calf_l", ["LeftFoot"] = "foot_l", ["LeftToes"] = "ball_l",
            ["RightUpperLeg"] = "thigh_r", ["RightLowerLeg"] = "calf_r", ["RightFoot"] = "foot_r", ["RightToes"] = "ball_r",
        };

        static void AddFingers(Dictionary<string, string> m, bool ual2)
        {
            string[] fingers = { "Thumb", "Index", "Middle", "Ring", "Little" };
            string[] u1 = { "thumb", "f_index", "f_middle", "f_ring", "f_pinky" };
            string[] u2 = { "thumb", "index", "middle", "ring", "pinky" };
            string[] seg = { "Proximal", "Intermediate", "Distal" };
            foreach (var side in new[] { "Left", "Right" })
                for (int f = 0; f < 5; f++)
                    for (int s = 0; s < 3; s++)
                        m[$"{side} {fingers[f]} {seg[s]}"] = ual2 ? $"{u2[f]}_0{s + 1}_{(side == "Left" ? "l" : "r")}" : $"DEF-{u1[f]}.0{s + 1}.{(side == "Left" ? "L" : "R")}";
        }

        public static void ModelImportStep()
        {
            AddFingers(UAL1, false); AddFingers(UAL2, true);
            foreach (var path in Models("Assets/Art"))
            {
                var imp = (ModelImporter)AssetImporter.GetAtPath(path);
                bool changed = false;
                void Set<T>(System.Func<T> get, System.Action<T> set, T v) { if (!EqualityComparer<T>.Default.Equals(get(), v)) { set(v); changed = true; } }
                Set(() => imp.importTangents, v => imp.importTangents = v, ModelImporterTangents.None);
                Set(() => imp.importCameras, v => imp.importCameras = v, false);
                Set(() => imp.importLights, v => imp.importLights = v, false);
                Set(() => imp.isReadable, v => imp.isReadable = v, false);
                Set(() => imp.meshCompression, v => imp.meshCompression = v, ModelImporterMeshCompression.Off);
                bool kit = path.Contains("/Kit/");
                Set(() => imp.addCollider, v => imp.addCollider = v, false);
                bool anim = path.Contains("/Anim/") || path.Contains("/Monsters/");
                Set(() => imp.importAnimation, v => imp.importAnimation = v, anim);
                if (!path.Contains("/Hero/") && !path.Contains("/Anim/") && !path.Contains("/Monsters/"))
                    Set(() => imp.animationType, v => imp.animationType = v, ModelImporterAnimationType.None);
                if (path.Contains("/Monsters/")) Set(() => imp.animationType, v => imp.animationType = v, ModelImporterAnimationType.Generic);
                if (changed) imp.SaveAndReimport();
            }
            MakeHumanoid("Assets/Art/Hero/Hero.fbx", UAL1, false);
            MakeHumanoid("Assets/Art/Anim/UAL1.fbx", UAL1, true);
            MakeHumanoid("Assets/Art/Anim/UAL2.fbx", UAL2, true);
            foreach (var m in new[] { "Slime", "Bat", "Dragon" }) ConfigureClips($"Assets/Art/Monsters/{m}.fbx", false);
            Log("model import");
        }

        static IEnumerable<string> Models(string root) => Directory.GetFiles(root, "*.fbx", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/'));

        static void MakeHumanoid(string path, Dictionary<string, string> map, bool clips)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            if (imp == null) { Warn("missing " + path); return; }
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var all = go.GetComponentsInChildren<Transform>(true);
            var names = new HashSet<string>(all.Select(t => t.name));
            var human = new List<HumanBone>();
            foreach (var kv in map)
            {
                if (!names.Contains(kv.Value)) continue;
                var hb = new HumanBone { humanName = kv.Key, boneName = kv.Value }; hb.limit.useDefaultValues = true; human.Add(hb);
            }
            var skel = all.Select(t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray();
            var hd = imp.humanDescription;
            hd.human = human.ToArray(); hd.skeleton = skel;
            hd.upperArmTwist = .5f; hd.lowerArmTwist = .5f; hd.upperLegTwist = .5f; hd.lowerLegTwist = .5f;
            hd.armStretch = .05f; hd.legStretch = .05f; hd.feetSpacing = 0; hd.hasTranslationDoF = false;
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.humanDescription = hd;
            imp.importAnimation = clips;
            imp.SaveAndReimport();
            if (clips) ConfigureClips(path, true);
            var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            if (!avatar || !avatar.isValid || !avatar.isHuman) Warn("avatar invalid: " + path);
            else Log("humanoid ok " + Path.GetFileName(path) + " bones=" + human.Count);
        }

        static void ConfigureClips(string path, bool humanoid)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            var clips = imp.defaultClipAnimations;
            foreach (var c in clips)
            {
                string n = c.name.Contains("|") ? c.name.Substring(c.name.LastIndexOf('|') + 1) : c.name;
                c.name = n;
                bool loop = n.Contains("Loop") || n.Contains("Idle") || n.Contains("Walk") || n.Contains("Flying") || n == "Sword_Idle";
                c.loopTime = loop; c.loopPose = loop && humanoid;
                c.lockRootRotation = true; c.keepOriginalOrientation = true;
                bool rm = n.EndsWith("_RM");
                c.lockRootHeightY = !rm; c.keepOriginalPositionY = true;
                c.lockRootPositionXZ = !rm; c.keepOriginalPositionXZ = true;
            }
            imp.clipAnimations = clips;
            imp.SaveAndReimport();
        }

        // ------------------------------------------------------------------ materials
        static Shader Toon => Shader.Find("Kfitsa3D/Toon");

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
            // hero
            RemapAll("Assets/Art/Hero", (name, col, tex) =>
            {
                var m = ToonMat($"Assets/Materials/Hero/{name}.mat", HeroColor(name, col));
                m.SetFloat("_OutlineWidth", name.Contains("Eye") || name.Contains("Pupil") || name.Contains("Mouth") || name.Contains("Brow") ? 0 : .0065f);
                if (name.Contains("Eye") || name.Contains("Pupil") || name.Contains("Mouth") || name.Contains("Brow")) m.SetShaderPassEnabled("SRPDefaultUnlit", false);
                m.SetColor("_OutlineColor", new Color(.26f, .29f, .37f));
                m.SetFloat("_RimStrength", .45f); m.SetFloat("_NearFade", .45f);
                if (name.Contains("Hair")) { m.SetFloat("_SpecStrength", .12f); m.SetFloat("_SpecSize", .04f); }
                if (name.Contains("Pupil")) { m.SetFloat("_SpecStrength", .8f); m.SetFloat("_SpecSize", .04f); }
                return m;
            });
            // monsters: keep their colours, a bit brighter
            foreach (var mon in new[] { "Slime", "Bat", "Dragon" })
                RemapAll("Assets/Art/Monsters", (name, col, tex) =>
                {
                    var m = ToonMat($"Assets/Materials/Monsters/{mon}_{name}.mat", Color.Lerp(col, Color.white, .08f), tex);
                    m.SetFloat("_OutlineWidth", .006f); m.SetFloat("_RimStrength", .5f);
                    if (name.ToLowerInvariant().Contains("eye")) { m.SetFloat("_SpecStrength", .8f); m.SetFloat("_SpecSize", .05f); }
                    return m;
                }, $"Assets/Art/Monsters/{mon}.fbx");

            // special materials
            var gold = ToonMat("Assets/Resources/Materials/StarGold.mat", new Color(1f, .8f, .18f));
            gold.SetColor("_ShadeColor", new Color(1f, .62f, .3f)); gold.SetFloat("_SpecStrength", .9f); gold.SetFloat("_SpecSize", .16f);
            gold.SetFloat("_RimStrength", 1.1f); gold.SetColor("_RimColor", new Color(1, .95f, .7f)); gold.SetColor("_Emission", new Color(.35f, .25f, .02f));
            gold.SetColor("_OutlineColor", new Color(.55f, .32f, .05f)); gold.SetFloat("_OutlineWidth", .008f);
            var ghost = ToonMat("Assets/Resources/Materials/StarGhost.mat", new Color(.55f, .75f, 1f));
            ghost.SetColor("_Emission", new Color(.1f, .2f, .45f)); ghost.SetFloat("_RimStrength", 1.2f);
            var coin = ToonMat("Assets/Materials/CoinGold.mat", new Color(1f, .78f, .15f));
            coin.SetColor("_ShadeColor", new Color(1f, .6f, .25f)); coin.SetFloat("_SpecStrength", 1f); coin.SetFloat("_SpecSize", .2f); coin.SetFloat("_RimStrength", .9f);
            coin.SetColor("_Emission", new Color(.25f, .16f, 0)); coin.SetColor("_OutlineColor", new Color(.5f, .3f, .05f));
            var fire = ToonMat("Assets/Materials/Fireball.mat", new Color(1f, .5f, .1f)); fire.SetColor("_Emission", new Color(1.6f, .7f, .1f));
            var barrier = ToonMat("Assets/Materials/Barrier.mat", new Color(.95f, .45f, .35f)); barrier.SetColor("_Emission", new Color(.2f, .05f, .05f));
            var ground = ToonMat("Assets/Materials/Ground.mat", new Color(.45f, .78f, .35f));
            var dirt = ToonMat("Assets/Materials/Dirt.mat", new Color(.78f, .55f, .35f));
            var portal = ToonMat("Assets/Materials/Portal.mat", new Color(.4f, .8f, 1f)); portal.SetColor("_Emission", new Color(.3f, .7f, 1.2f)); portal.SetShaderPassEnabled("SRPDefaultUnlit", false);

            var water = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Water.mat");
            if (!water) { water = new Material(Shader.Find("Kfitsa3D/ToonWater")); AssetDatabase.CreateAsset(water, "Assets/Materials/Water.mat"); }
            water.shader = Shader.Find("Kfitsa3D/ToonWater");
            var sky = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Sky.mat");
            if (!sky) { sky = new Material(Shader.Find("Kfitsa3D/ToonSky")); AssetDatabase.CreateAsset(sky, "Assets/Materials/Sky.mat"); }
            sky.shader = Shader.Find("Kfitsa3D/ToonSky");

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

        static Color HeroColor(string name, Color fallback)
        {
            Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }
            return name switch
            {
                "Hero_Skin" => Hex("ffe0b1"), "Hero_Shirt" => Hex("2ecc71"), "Hero_Pants" => Hex("3499dd"), "Hero_Belt" => Hex("a5703f"),
                "Hero_Shoes" => Hex("b9834d"), "Hero_Sole" => Hex("6c584a"), "Hero_Hair" => Hex("c48a51"), "Hero_EyeWhite" => Hex("ffffff"),
                "Hero_Pupil" => Hex("3a2e26"), "Hero_Mouth" => Hex("7a3434"), "Hero_Brow" => Hex("9a6a3c"), _ => fallback
            };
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
