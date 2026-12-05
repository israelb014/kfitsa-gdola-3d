using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Kfitsa3D
{
    /// Content for the 2.5D side-scroller: texture import, materials, animator controllers, prefabs (all under
    /// Resources/Side so the runtime builds levels from text), and the Title / Map / Level scenes.
    public static partial class EditorTools
    {
        const string SideDir = "Assets/Resources/Side/", KitDir = "Assets/Art/Kit/", NatDir = "Assets/Art/Nature/";
        const string Chars = "Assets/Art/Chars/";

        // ------------------------------------------------------------------ textures
        static void SideTextures()
        {
            foreach (var path in Directory.GetFiles(SideDir + "Textures", "*.png").Select(p => p.Replace('\\', '/')))
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                if (imp == null) continue;
                string n = Path.GetFileNameWithoutExtension(path);
                bool painting = n.StartsWith("Layer_") || n.StartsWith("BG_");
                bool flat = painting || n.StartsWith("UI_") || n == "Blob" || n == "Glow";
                imp.textureType = TextureImporterType.Default;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = !flat;
                imp.ignoreMipmapLimit = flat;
                imp.wrapModeU = painting ? TextureWrapMode.Repeat : flat ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                imp.wrapModeV = flat ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                imp.filterMode = FilterMode.Bilinear;
                imp.anisoLevel = flat ? 0 : 4;
                imp.maxTextureSize = 2048;
                imp.textureCompression = painting ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed;
                imp.SaveAndReimport();
            }
            Log("side textures");
        }

        // ------------------------------------------------------------------ materials
        static Texture2D STex(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>(SideDir + "Textures/" + n + ".png");

        static Material SoftMat(string path, Color color, Texture tex = null)
        {
            var m = ToonMat(path, color, tex);
            m.SetFloat("_Wrap", .45f); m.SetFloat("_RimStrength", .35f); m.SetFloat("_Gloss", .5f); m.SetFloat("_SpecStrength", .2f);
            m.SetFloat("_TopAmount", 0); m.SetFloat("_NoiseAmount", 0);
            m.DisableKeyword("_VERTEXCOLOR"); m.SetFloat("_VertexColor", 0);
            return m;
        }

        static Material SM(string name, Color c, string tex = null) => SoftMat(SideDir + "Materials/" + name + ".mat", c, tex == null ? null : STex(tex));
        static void VertexColor(Material m) { m.EnableKeyword("_VERTEXCOLOR"); m.SetFloat("_VertexColor", 1); }

        static Material Unlit(string name, Shader sh, string tex, Color tint, int queue)
        {
            string path = SideDir + "Materials/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            if (tex != null) m.SetTexture("_MainTex", STex(tex));
            if (m.HasProperty("_Tint")) m.SetColor("_Tint", tint);
            if (m.HasProperty("_Scroll")) m.SetVector("_Scroll", new Vector4(0, 0, 1, 1));
            m.renderQueue = queue;
            EditorUtility.SetDirty(m);
            return m;
        }

        static void SideMaterials()
        {
            SideTextures();
            Directory.CreateDirectory(SideDir + "Materials");
            var terrain = SM("Terrain", Color.white, "Earth"); VertexColor(terrain); terrain.SetFloat("_Gloss", .25f); terrain.SetFloat("_SpecStrength", .08f);
            terrain.SetFloat("_NoiseAmount", .1f); terrain.SetFloat("_NoiseScale", .9f); terrain.SetColor("_ShadeColor", new Color(.55f, .55f, .78f));
            var moss = SM("Moss", Color.white, "Moss"); VertexColor(moss); moss.SetFloat("_Gloss", .2f); moss.SetFloat("_SpecStrength", .05f); moss.SetFloat("_Wrap", .6f);
            moss.SetColor("_ShadeColor", new Color(.45f, .6f, .62f)); moss.SetFloat("_RimStrength", .55f);
            var stone = SM("Stone", Color.white, "Stone"); VertexColor(stone); stone.SetColor("_ShadeColor", new Color(.6f, .62f, .8f));
            var planks = SM("Planks", Color.white, "Planks"); VertexColor(planks);
            SM("Brick", Color.white, "Brick").SetFloat("_Gloss", .3f);
            foreach (var n in new[] { "Question", "GrowBlock", "ShieldBlock" }) { var m = SM(n, Color.white, n); m.SetFloat("_SpecStrength", .45f); m.SetFloat("_Gloss", .7f); m.SetColor("_Emission", new Color(.06f, .05f, .02f)); }
            SM("Used", Color.white, "Used");
            SM("Crumble", Color.white, "Crumble");
            var plat = SM("PlatformTop", new Color(1f, .95f, .9f), "Planks"); plat.SetFloat("_RimStrength", .5f);
            var path = SM("MagicPath", new Color(.75f, .55f, 1f)); path.SetColor("_Emission", new Color(.9f, .55f, 1.6f)); path.SetFloat("_RimStrength", 1.2f); path.SetColor("_RimColor", new Color(.5f, 1f, 1f));
            var cube = SM("MagicCube", new Color(.55f, .9f, 1f)); cube.SetColor("_Emission", new Color(.35f, .9f, 1.2f)); cube.SetFloat("_RimStrength", 1f); cube.SetColor("_RimColor", new Color(1f, .6f, 1f));
            var ghost = SM("SpecialGhost", new Color(.62f, .72f, .95f)); ghost.SetColor("_Emission", new Color(.12f, .18f, .35f)); ghost.SetFloat("_RimStrength", .9f); ghost.SetColor("_RimColor", new Color(.8f, .9f, 1f));
            var mstar = SM("MagicStar", new Color(.8f, .5f, 1f)); mstar.SetColor("_Emission", new Color(.7f, .3f, 1.1f)); mstar.SetFloat("_RimStrength", 1f);
            SM("FlagOn", new Color(.3f, .85f, .4f));
            var pole = SM("Pole", new Color(.92f, .94f, .96f)); pole.SetFloat("_SpecStrength", .5f);
            var gold = SM("Gold", new Color(1f, .8f, .2f)); gold.SetFloat("_SpecStrength", .9f); gold.SetColor("_Emission", new Color(.3f, .2f, .02f)); gold.SetFloat("_RimStrength", .9f);
            var flag = SM("GoalFlag", new Color(.25f, .8f, .4f)); flag.SetFloat("_Cull", 0);
            var logo = SM("Logo", Color.white); VertexColor(logo); logo.SetFloat("_SpecStrength", .55f); logo.SetFloat("_Gloss", .75f); logo.SetFloat("_RimStrength", .4f); logo.SetFloat("_Wrap", .6f);
            Unlit("Backdrop", Shader.Find("Kfitsa3D/Backdrop"), "Layer_Sky", Color.white, 2900);
            Unlit("Blob", Shader.Find("Kfitsa3D/Backdrop"), "Blob", Color.white, 2960);
            Unlit("StopGlow", Shader.Find("Kfitsa3D/Backdrop"), "Glow", new Color(1f, .9f, .5f, 1f), 2961);
            var bubble = Unlit("Bubble", Shader.Find("Kfitsa3D/Glow"), null, Color.white, 3050);
            bubble.SetColor("_Color", new Color(.4f, .9f, 1f, .15f)); bubble.SetColor("_EdgeColor", new Color(.6f, 1f, 1f, 1f)); bubble.SetFloat("_Intensity", 1.4f);

            // characters and props: keep the Blender colours, soft-shaded; some parts glow
            foreach (var fbx in Directory.GetFiles(Chars, "*.fbx").Select(p => p.Replace('\\', '/')))
            {
                string file = Path.GetFileNameWithoutExtension(fbx);
                if (file == "Logo") { RemapAll(Chars, (n, c, t) => logo, fbx); continue; }
                RemapAll(Chars, (n, c, t) =>
                {
                    var m = SoftMat($"Assets/Materials/Chars/{file}_{n}.mat", c, t);
                    string l = n.ToLowerInvariant();
                    m.SetFloat("_RimStrength", .45f); m.SetFloat("_Gloss", .6f); m.SetFloat("_SpecStrength", .3f); m.SetFloat("_NearFade", 0);
                    if (l.Contains("highlight") || l.Contains("petal") || l.Contains("center") || l.Contains("centre") || file == "BigStar") m.SetColor("_Emission", c * .45f);
                    if (file == "Coin" || file == "SpecialCoin" || file == "BigStar") { m.SetFloat("_SpecStrength", .9f); m.SetFloat("_Gloss", .8f); m.SetFloat("_RimStrength", .9f); m.SetColor("_RimColor", new Color(1, .95f, .7f)); m.SetColor("_Emission", c * .22f); }
                    if (l.Contains("eye") || l.Contains("pupil") || l.Contains("mouth") || l.Contains("tongue")) { m.SetFloat("_RimStrength", 0); m.SetFloat("_Wrap", .7f); }
                    if (l.Contains("pupil")) { m.SetFloat("_SpecStrength", .9f); m.SetFloat("_Gloss", .9f); }
                    return m;
                }, fbx);
            }
            AssetDatabase.SaveAssets();
            Log("side materials");
        }

        // ------------------------------------------------------------------ animators
        static readonly Dictionary<string, string[]> States = new Dictionary<string, string[]>
        {
            ["Hero"] = new[] { "Idle", "Run", "Jump", "Fall", "Land", "Skid", "Crouch", "GroundPound", "WallJump", "Win", "Hit" },
            ["Slime"] = new[] { "Walk", "Squashed" }, ["SpikeSlime"] = new[] { "Walk" }, ["Snail"] = new[] { "Walk", "Shell" }, ["Fly"] = new[] { "Fly" }, ["Frog"] = new[] { "Idle", "Jump" },
        };

        public static void AnimationStep()
        {
            Directory.CreateDirectory("Assets/Animation");
            foreach (var kv in States)
            {
                string fbx = Chars + kv.Key + ".fbx", path = $"Assets/Animation/{kv.Key}.controller";
                AssetDatabase.DeleteAsset(path);
                var ac = AnimatorController.CreateAnimatorControllerAtPath(path);
                var sm = ac.layers[0].stateMachine;
                var clips = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToList();
                foreach (var s in kv.Value)
                {
                    var clip = clips.FirstOrDefault(c => c.name == s);
                    if (!clip) { Warn($"clip {s} missing in {fbx} (has {string.Join(",", clips.Select(c => c.name))})"); continue; }
                    var st = sm.AddState(s); st.motion = clip; st.writeDefaultValues = true;
                    if (s == kv.Value[0]) sm.defaultState = st;
                }
            }
            AssetDatabase.SaveAssets();
            Log("animators");
        }

        // ------------------------------------------------------------------ prefabs
        static GameObject Model(string assetPath, Transform parent)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (!src) { Warn("missing model " + assetPath); return new GameObject("missing"); }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.transform.SetParent(parent, false);
            return go;
        }

        static GameObject Wrap(string name, string asset, float scale = 1, float yaw = 0, Vector3 offset = default)
        {
            var root = new GameObject(name);
            var m = Model(asset, root.transform);
            m.name = "Model";
            m.transform.localScale = m.transform.localScale * scale;
            m.transform.localRotation = Quaternion.Euler(0, yaw, 0) * m.transform.localRotation;
            m.transform.localPosition = offset;
            return root;
        }

        static void SaveSide(GameObject root, string name)
        {
            Directory.CreateDirectory(SideDir + "Prefabs");
            PrefabUtility.SaveAsPrefabAsset(root, SideDir + "Prefabs/" + name + ".prefab");
            Object.DestroyImmediate(root);
        }

        static Material SMat(string n) => AssetDatabase.LoadAssetAtPath<Material>(SideDir + "Materials/" + n + ".mat");

        static void Animate(GameObject root, string controller)
        {
            var model = root.transform.Find("Model").gameObject;
            var anim = model.GetComponent<Animator>(); if (!anim) anim = model.AddComponent<Animator>();
            anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"Assets/Animation/{controller}.controller");
            anim.avatar = AssetDatabase.LoadAllAssetsAtPath(Chars + controller + ".fbx").OfType<Avatar>().FirstOrDefault();
            anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = false;
        }

        static GameObject Prim(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var g = GameObject.CreatePrimitive(t); Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale;
            g.GetComponent<MeshRenderer>().sharedMaterial = m;
            return g;
        }

        public static void PrefabStep()
        {
            // hero: 1.10 tall in Blender, a touch bigger to fill the small hitbox (1.15)
            {
                var root = Wrap("Hero", Chars + "Hero.fbx", 1.05f, 180);   // the export faces the camera (-Z); turned so +Z is forward
                Animate(root, "Hero");
                root.GetComponentInChildren<Animator>().cullingMode = AnimatorCullingMode.AlwaysAnimate;
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == "MouthNeutral" || t.name == "MouthO") t.gameObject.SetActive(false);
                SaveSide(root, "Hero");
            }
            foreach (var e in new[] { "Slime", "SpikeSlime", "Snail", "Fly", "Frog" })
            {
                var root = Wrap(e, Chars + e + ".fbx", 1.1f, 180);
                Animate(root, e);
                SaveSide(root, e);
            }
            // props (origin at their centre; they already face the camera)
            SaveSide(Wrap("Coin", Chars + "Coin.fbx", 1.15f), "Coin");
            SaveSide(Wrap("SpecialCoin", Chars + "SpecialCoin.fbx", 1.05f), "SpecialCoin");
            SaveSide(Wrap("BigStar", Chars + "BigStar.fbx", 1f), "BigStar");
            SaveSide(Wrap("MapStar", Chars + "BigStar.fbx", 1f), "MapStar");
            SaveSide(Wrap("MagicFlower", Chars + "MagicFlower.fbx", 1.35f, 0, new Vector3(0, .54f, 0)), "MagicFlower");
            SaveSide(Wrap("Logo", Chars + "Logo.fbx", 1f), "Logo");
            // pickups and level pieces from the CC0 kits
            SaveSide(Wrap("Gem", NatDir + "Mushroom_Common.fbx", 2.2f), "Gem");
            SaveSide(Wrap("Heart", KitDir + "heart.fbx", 1.3f, 0, new Vector3(0, -.35f, 0)), "Heart");
            SaveSide(Wrap("Spring", KitDir + "spring.fbx", 1f), "Spring");
            SaveSide(Wrap("Checkpoint", KitDir + "flag.fbx", 1.7f), "Checkpoint");
            SaveSide(Wrap("Door", KitDir + "door-rotate.fbx", 1.25f), "Door");
            SaveSide(Wrap("Sign", KitDir + "sign.fbx", 1f), "Sign");
            foreach (var n in SideNature) SaveSide(Wrap(n, NatDir + n + ".fbx", 1f), n);
            // shield bubble
            {
                var root = new GameObject("Bubble");
                Prim(PrimitiveType.Sphere, root.transform, Vector3.zero, Vector3.one, SMat("Bubble")).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                SaveSide(root, "Bubble");
            }
            // the goal: a tall pole with a gold ball and a green pennant, on a stone base
            {
                var root = new GameObject("Goal");
                Prim(PrimitiveType.Cylinder, root.transform, new Vector3(0, 4.6f, 0), new Vector3(.2f, 4.6f, .2f), SMat("Pole"));
                Prim(PrimitiveType.Sphere, root.transform, new Vector3(0, 9.4f, 0), Vector3.one * .55f, SMat("Gold"));
                Prim(PrimitiveType.Cube, root.transform, new Vector3(0, .35f, 0), new Vector3(1f, .7f, 1f), SMat("Stone"));
                var flag = new GameObject("Cloth"); flag.transform.SetParent(root.transform, false); flag.transform.localPosition = new Vector3(0, 8.6f, 0);
                // two-sided: separate vertices per side so each keeps its own normal
                var mesh = new Mesh { name = "Pennant" };
                mesh.vertices = new[] { new Vector3(0, .6f, 0), new Vector3(0, -.6f, 0), new Vector3(-1.6f, 0, 0), new Vector3(0, .6f, 0), new Vector3(0, -.6f, 0), new Vector3(-1.6f, 0, 0) };
                mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.forward, Vector3.forward, Vector3.forward };
                mesh.triangles = new[] { 0, 1, 2, 3, 5, 4 };
                mesh.RecalculateBounds();
                Directory.CreateDirectory("Assets/Art/Generated");
                AssetDatabase.DeleteAsset("Assets/Art/Generated/Pennant.asset"); AssetDatabase.CreateAsset(mesh, "Assets/Art/Generated/Pennant.asset");
                flag.AddComponent<MeshFilter>().sharedMesh = mesh; flag.AddComponent<MeshRenderer>().sharedMaterial = SMat("GoalFlag");
                SaveSide(root, "Goal");
            }
            // flat helpers for the title and map: a contact shadow and a glow under the next stop
            foreach (var (n, mat, sx, sy) in new[] { ("Blob", "Blob", 1.3f, .38f), ("StopGlow", "StopGlow", 1.6f, .55f) })
            {
                var root = new GameObject(n);
                var q = Prim(PrimitiveType.Quad, root.transform, Vector3.zero, new Vector3(sx, sy, 1), SMat(mat));
                q.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                SaveSide(root, n);
            }
            AssetDatabase.SaveAssets();
            Log("side prefabs");
        }

        static readonly string[] SideNature =
        {
            "Grass_Common_Short", "Grass_Wispy_Short", "Grass_Common_Tall", "Clover_1", "Clover_2", "Flower_3_Group", "Flower_4_Group",
            "Bush_Common", "Bush_Common_Flowers", "Fern_1", "Plant_1", "Plant_7", "CommonTree_1", "CommonTree_2", "CommonTree_3", "CommonTree_4", "CommonTree_5",
            "Pine_1", "Pine_3", "Rock_Medium_1", "Rock_Medium_2", "Pebble_Round_1", "Pebble_Round_3", "Mushroom_Common",
        };

        // ------------------------------------------------------------------ scenes
        static void SideLighting()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.78f, .85f, .98f);
            RenderSettings.ambientEquatorColor = new Color(.66f, .7f, .64f);
            RenderSettings.ambientGroundColor = new Color(.45f, .4f, .34f);
            RenderSettings.fog = false;
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = new Color(1f, .93f, .82f); sun.intensity = 1.3f;
            sun.shadows = LightShadows.Soft; sun.shadowStrength = .62f; sun.shadowBias = .05f; sun.shadowNormalBias = .4f;
            sun.transform.rotation = Quaternion.Euler(58, 24, 0);
            RenderSettings.sun = sun;
            sun.gameObject.AddComponent<UniversalAdditionalLightData>().usePipelineSettings = true;
        }

        static Volume SideVolume(string name, string profile, float weight, int priority)
        {
            var v = new GameObject(name).AddComponent<Volume>();
            v.isGlobal = true; v.priority = priority; v.weight = weight; v.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profile);
            return v;
        }

        static void SideScene(string name, System.Type controller, bool magic)
        {
            var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SideLighting();
            SideVolume("PostFX", "Assets/Settings/GameVolume.asset", 1, 0);
            if (magic) SideVolume("MagicVolume", "Assets/Settings/MagicVolume.asset", 0, 1);
            new GameObject(controller.Name).AddComponent(controller);
            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(s, $"Assets/Scenes/{name}.unity");
        }

        public static void SceneStep()
        {
            SideScene("Title", typeof(Kfitsa3D.Side.TitleScreen), false);
            SideScene("Map", typeof(Kfitsa3D.Side.WorldMap), false);
            SideScene("Level", typeof(Kfitsa3D.Side.LevelRunner), true);
            EditorBuildSettings.scenes = new[] { "Title", "Map", "Level" }.Select(n => new EditorBuildSettingsScene($"Assets/Scenes/{n}.unity", true)).ToArray();
            Log("scenes");
        }
    }
}
