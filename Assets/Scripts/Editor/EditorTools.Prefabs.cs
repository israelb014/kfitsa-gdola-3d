using System.IO;
using System.Linq;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Kfitsa3D
{
    public static partial class EditorTools
    {
        const string KitDir = "Assets/Art/Kit/", NatDir = "Assets/Art/Nature/", PrefabDir = "Assets/Prefabs/";

        // ------------------------------------------------------------------ animation
        static AnimationClip Clip(string fbx, string name)
        {
            var c = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().FirstOrDefault(x => x.name == name && !x.name.StartsWith("__preview"));
            if (!c) Warn($"clip {name} not found in {fbx}");
            return c;
        }

        public static void AnimationStep()
        {
            Directory.CreateDirectory("Assets/Animation");
            const string U1 = "Assets/Art/Anim/UAL1.fbx", U2 = "Assets/Art/Anim/UAL2.fbx";
            const string path = "Assets/Animation/Hero.controller";
            AssetDatabase.DeleteAsset(path);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(path);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            var sm = ac.layers[0].stateMachine;

            var loco = sm.AddState("Locomotion");
            var tree = new BlendTree { name = "Locomotion", blendType = BlendTreeType.Simple1D, blendParameter = "Speed", useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(tree, ac);
            tree.AddChild(Clip(U1, "Idle_Loop"), 0f);
            tree.AddChild(Clip(U1, "Walk_Loop"), 2.2f);
            tree.AddChild(Clip(U1, "Jog_Fwd_Loop"), 5.8f);
            tree.AddChild(Clip(U1, "Sprint_Loop"), 9.5f);
            var ch = tree.children;
            ch[1].timeScale = 1.15f; ch[2].timeScale = 1.1f; ch[3].timeScale = 1.12f;
            tree.children = ch;
            loco.motion = tree;
            sm.defaultState = loco;

            void S(string state, string fbx, string clip, float speed = 1f)
            {
                var st = sm.AddState(state); st.motion = Clip(fbx, clip); st.speed = speed; st.writeDefaultValues = true;
            }
            S("Land", U1, "Jump_Land", 1.4f);
            S("Crouch", U1, "Crouch_Idle_Loop");
            S("CrouchWalk", U1, "Crouch_Fwd_Loop", 1.2f);
            S("Skid", U2, "Slide_Start", .8f);
            S("JumpStart", U1, "Jump_Start", 1.6f);
            S("JumpLoop", U1, "Jump_Loop");
            S("Tuck", U2, "NinjaJump_Idle_Loop");
            S("LongJump", U2, "NinjaJump_Start", .9f);
            S("WallSlide", U1, "Push_Loop");
            S("Hang", U2, "ClimbUp_1m_RM", 0f);
            S("Climb", U2, "ClimbUp_1m_RM");
            S("PoundFall", U2, "NinjaJump_Idle_Loop", .5f);
            S("Dive", U1, "Swim_Fwd_Loop", 1.4f);
            S("Roll", U1, "Roll", 1.2f);
            S("Punch", U1, "Punch_Jab", 1.5f);
            S("Punch2", U1, "Punch_Cross", 1.5f);
            S("Swim", U1, "Swim_Fwd_Loop");
            S("SwimIdle", U1, "Swim_Idle_Loop");
            S("Hurt", U2, "Hit_Knockback", 1.2f);
            S("Death", U1, "Death01");
            S("Dance", U1, "Dance_Loop");
            S("Wave", U2, "Yes");
            S("Interact", U1, "Interact");
            EditorUtility.SetDirty(ac);

            foreach (var mon in new[] { "Slime", "Bat", "Dragon" })
            {
                string fbx = $"Assets/Art/Monsters/{mon}.fbx", p = $"Assets/Animation/{mon}.controller";
                AssetDatabase.DeleteAsset(p);
                var mc = AnimatorController.CreateAnimatorControllerAtPath(p);
                var msm = mc.layers[0].stateMachine;
                foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")))
                {
                    string n = clip.name.Contains("_") ? clip.name.Substring(clip.name.IndexOf('_') + 1) : clip.name;
                    var st = msm.AddState(n); st.motion = clip;
                    if (n == "Idle" || n == "Flying") msm.defaultState = st;
                }
                EditorUtility.SetDirty(mc);
            }
            AssetDatabase.SaveAssets();
            Log("animators");
        }

        // ------------------------------------------------------------------ helpers
        public static GameObject Inst(string assetPath, Transform parent)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (!src) { Warn("missing model " + assetPath); return new GameObject(Path.GetFileNameWithoutExtension(assetPath)); }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            return go;
        }

        public static GameObject Kit(string name, Transform parent, Vector3 pos, float scale = 3f, float yaw = 0)
        {
            var go = Inst(KitDir + name + ".fbx", parent);
            go.transform.localPosition = pos; go.transform.localRotation = Quaternion.Euler(0, yaw, 0); go.transform.localScale = Vector3.one * scale;
            return go;
        }

        static Bounds RendBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
        }

        static T Add<T>(GameObject go) where T : Component { var c = go.GetComponent<T>(); return c ? c : go.AddComponent<T>(); }

        static void SetLayer(GameObject go, int layer) { foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer; }

        static void NoShadows(GameObject go) { foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }

        static GameObject SavePrefab(GameObject go, string name)
        {
            Directory.CreateDirectory(PrefabDir);
            var p = PrefabUtility.SaveAsPrefabAsset(go, PrefabDir + name + ".prefab");
            Object.DestroyImmediate(go);
            return p;
        }

        public static GameObject P(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + name + ".prefab");

        static Material M(string path) => AssetDatabase.LoadAssetAtPath<Material>(path);

        static void Recolor(GameObject go, Material m) { foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterials = Enumerable.Repeat(m, r.sharedMaterials.Length).ToArray(); }

        /// Fit a model so its height is h, feet at local y = 0 of the parent, centred in x/z.
        static void FitHeight(GameObject model, float h, bool centre = true)
        {
            model.transform.localScale = Vector3.one;
            var b = RendBounds(model);
            float s = h / Mathf.Max(.001f, b.size.y);
            model.transform.localScale = Vector3.one * s;
            b = RendBounds(model);
            var parent = model.transform.parent;
            Vector3 off = parent ? parent.position : Vector3.zero;
            var lp = model.transform.localPosition;
            lp.y += off.y - b.min.y;
            if (centre) { lp.x += off.x - b.center.x; lp.z += off.z - b.center.z; }
            model.transform.localPosition = lp;
        }

        // ------------------------------------------------------------------ prefabs
        public static void PrefabStep()
        {
            // movement tuning lives in one asset
            Directory.CreateDirectory("Assets/Resources");
            var tune = AssetDatabase.LoadAssetAtPath<MoveTuning>("Assets/Resources/MoveTuning.asset");
            if (!tune) { tune = ScriptableObject.CreateInstance<MoveTuning>(); AssetDatabase.CreateAsset(tune, "Assets/Resources/MoveTuning.asset"); }

            var coinMat = M("Assets/Materials/CoinGold.mat");
            var starMat = M("Assets/Resources/Materials/StarGold.mat");

            // ---- player
            {
                var root = new GameObject("Player");
                var cc = root.AddComponent<CharacterController>();
                cc.radius = .36f; cc.height = 1.32f; cc.center = new Vector3(0, .66f, 0); cc.slopeLimit = 60; cc.stepOffset = .42f; cc.skinWidth = .04f; cc.minMoveDistance = 0;
                var visual = new GameObject("Visual").transform; visual.SetParent(root.transform, false); visual.localPosition = new Vector3(0, .66f, 0);
                var offset = new GameObject("Offset").transform; offset.SetParent(visual, false); offset.localPosition = new Vector3(0, -.66f, 0);
                var model = Inst("Assets/Art/Hero/Hero.fbx", offset); model.name = "Model";
                model.transform.localRotation = Quaternion.Euler(0, 180, 0);   // the export faces -Z
                FitHeight(model, 1.5f);
                var anim = Add<Animator>(model);
                anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animation/Hero.controller");
                anim.avatar = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Hero/Hero.fbx").OfType<Avatar>().FirstOrDefault();
                anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>()) { smr.updateWhenOffscreen = true; smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
                var pc = root.AddComponent<PlayerController>(); pc.tune = tune;
                root.AddComponent<PlayerFX>();
                var pa = root.AddComponent<PlayerAnimator>(); pa.visual = visual; pa.animator = anim;
                SetLayer(root, Layers.Player);
                root.tag = "Player";
                SavePrefab(root, "Player");
            }

            // ---- menu hero (no controller)
            {
                var root = new GameObject("MenuHero");
                var model = Inst("Assets/Art/Hero/Hero.fbx", root.transform); model.name = "Model";
                model.transform.localRotation = Quaternion.Euler(0, 180, 0);
                FitHeight(model, 1.5f);
                var anim = Add<Animator>(model);
                anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animation/Hero.controller");
                anim.avatar = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Hero/Hero.fbx").OfType<Avatar>().FirstOrDefault();
                anim.applyRootMotion = false;
                SavePrefab(root, "MenuHero");
            }

            // ---- coin
            {
                var root = new GameObject("Coin");
                var sc = root.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = .65f;
                var holder = new GameObject("Model").transform; holder.SetParent(root.transform, false);
                var m = Kit("coin-gold", holder, Vector3.zero, 2.6f); Recolor(m, coinMat);
                m.transform.localPosition = new Vector3(0, -.52f, 0);
                root.AddComponent<Coin>();
                SavePrefab(root, "Coin");
            }

            // ---- big star
            {
                var root = new GameObject("BigStar");
                var sc = root.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = 1f; sc.center = new Vector3(0, .9f, 0);
                var holder = new GameObject("Model").transform; holder.SetParent(root.transform, false); holder.localPosition = new Vector3(0, .9f, 0);
                var m = Kit("star", holder, Vector3.zero, 5.2f); Recolor(m, starMat);
                m.transform.localPosition = new Vector3(0, -.94f, 0);
                var glow = new GameObject("Light").AddComponent<Light>(); glow.transform.SetParent(holder, false);
                glow.type = LightType.Point; glow.color = new Color(1, .85f, .4f); glow.range = 6; glow.intensity = 2.5f; glow.shadows = LightShadows.None;
                root.AddComponent<BigStar>();
                SavePrefab(root, "BigStar");
            }

            // ---- heart
            {
                var root = new GameObject("Heart");
                var sc = root.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = .7f; sc.center = new Vector3(0, .6f, 0);
                var holder = new GameObject("Model").transform; holder.SetParent(root.transform, false);
                Kit("heart", holder, Vector3.zero, 3f);
                holder.gameObject.AddComponent<Spinner>().degPerSec = 110;
                root.AddComponent<Heart>();
                SavePrefab(root, "Heart");
            }

            // ---- crate
            {
                var root = new GameObject("Crate");
                var bc = root.AddComponent<BoxCollider>(); bc.size = new Vector3(1.5f, 1.5f, 1.5f); bc.center = new Vector3(0, .75f, 0);
                Kit("crate-item", root.transform, Vector3.zero, 3f);
                var cr = root.AddComponent<BreakableCrate>(); cr.coinPrefab = P("Coin");
                SavePrefab(root, "Crate");
            }

            // ---- spring
            {
                var root = new GameObject("Spring");
                var bc = root.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(1.8f, .9f, 1.8f); bc.center = new Vector3(0, .6f, 0);
                var vis = new GameObject("Visual").transform; vis.SetParent(root.transform, false);
                Kit("spring", vis, Vector3.zero, 3.4f);
                var solid = new GameObject("Base"); solid.transform.SetParent(root.transform, false);
                var sb = solid.AddComponent<BoxCollider>(); sb.size = new Vector3(2.2f, .25f, 2.2f); sb.center = new Vector3(0, .12f, 0);
                var sp = root.AddComponent<Spring>(); sp.visual = vis;
                SavePrefab(root, "Spring");
            }

            // ---- checkpoint
            {
                var root = new GameObject("Checkpoint");
                var bc = root.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(2.4f, 3, 2.4f); bc.center = new Vector3(0, 1.5f, 0);
                var basePlate = Kit("button-round", root.transform, Vector3.zero, 3.5f);
                Recolor(basePlate, M("Assets/Materials/Dirt.mat"));
                var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.DestroyImmediate(pole.GetComponent<Collider>());
                pole.name = "Pole"; pole.transform.SetParent(root.transform, false); pole.transform.localPosition = new Vector3(0, 1.6f, 0); pole.transform.localScale = new Vector3(.12f, 1.6f, .12f);
                pole.GetComponent<Renderer>().sharedMaterial = ToonMat("Assets/Materials/Pole.mat", new Color(.95f, .95f, 1f));
                var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(ball.GetComponent<Collider>());
                ball.transform.SetParent(root.transform, false); ball.transform.localPosition = new Vector3(0, 3.25f, 0); ball.transform.localScale = Vector3.one * .3f;
                ball.GetComponent<Renderer>().sharedMaterial = coinMat;
                var flag = new GameObject("Flag").transform; flag.SetParent(root.transform, false); flag.localPosition = new Vector3(0, .4f, 0);
                var cloth = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(cloth.GetComponent<Collider>());
                cloth.transform.SetParent(flag, false); cloth.transform.localPosition = new Vector3(.5f, 0, 0); cloth.transform.localScale = new Vector3(.95f, .6f, .05f);
                cloth.GetComponent<Renderer>().sharedMaterial = M("Assets/Materials/Hero/Hero_Shirt.mat") ?? ToonMat("Assets/Materials/Flag.mat", new Color(.18f, .8f, .44f));
                var spawn = new GameObject("Spawn").transform; spawn.SetParent(root.transform, false); spawn.localPosition = new Vector3(0, 0, 1.6f);
                var cp = root.AddComponent<Checkpoint>(); cp.flag = flag; cp.spawnPoint = spawn;
                SavePrefab(root, "Checkpoint");
            }

            // ---- sign
            {
                var root = new GameObject("Sign");
                var bc = root.AddComponent<BoxCollider>(); bc.size = new Vector3(1.3f, 1.8f, .35f); bc.center = new Vector3(0, .9f, 0);
                Kit("sign", root.transform, Vector3.zero, 3f, 180);
                root.AddComponent<Sign>();
                SavePrefab(root, "Sign");
            }

            // ---- pound switch
            {
                var root = new GameObject("PoundSwitch");
                var bc = root.AddComponent<BoxCollider>(); bc.size = new Vector3(2.2f, .5f, 2.2f); bc.center = new Vector3(0, .25f, 0);
                var post = new GameObject("Post").transform; post.SetParent(root.transform, false);
                Kit("button-square", post, Vector3.zero, 3.4f);
                var ps = root.AddComponent<PoundSwitch>(); ps.post = post;
                SavePrefab(root, "PoundSwitch");
            }

            // ---- portal
            {
                var root = new GameObject("Portal");
                var bc = root.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(2.6f, 3.4f, 1.2f); bc.center = new Vector3(0, 1.7f, 0);
                var arch = Kit("door-large-open", root.transform, Vector3.zero, 4.4f);
                foreach (var x in new[] { -2.05f, 2.05f })
                {
                    var side = new GameObject("Side"); side.transform.SetParent(root.transform, false);
                    var sbc = side.AddComponent<BoxCollider>(); sbc.size = new Vector3(.45f, 4.4f, 1.3f); sbc.center = new Vector3(x, 2.2f, 0);
                }
                var disk = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.DestroyImmediate(disk.GetComponent<Collider>());
                disk.name = "Swirl"; disk.transform.SetParent(root.transform, false); disk.transform.localPosition = new Vector3(0, 1.75f, 0);
                disk.transform.localRotation = Quaternion.Euler(90, 0, 0); disk.transform.localScale = new Vector3(3.2f, .02f, 3.3f);
                disk.GetComponent<Renderer>().sharedMaterial = M("Assets/Materials/Portal.mat");
                disk.AddComponent<Spinner>().degPerSec = 0;
                var l = new GameObject("Light").AddComponent<Light>(); l.transform.SetParent(root.transform, false); l.transform.localPosition = new Vector3(0, 1.8f, .8f);
                l.type = LightType.Point; l.color = new Color(.45f, .8f, 1f); l.range = 7; l.intensity = 3;
                root.AddComponent<Portal>();
                SavePrefab(root, "Portal");
            }

            // ---- enemies
            GameObject MonsterModel(GameObject root, string mon, float height)
            {
                var holder = new GameObject("Body").transform; holder.SetParent(root.transform, false);
                var model = Inst($"Assets/Art/Monsters/{mon}.fbx", holder); model.name = "Model";
                FitHeight(model, height);
                var a = Add<Animator>(model);
                a.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"Assets/Animation/{mon}.controller");
                a.applyRootMotion = false; a.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                return model;
            }
            {
                var root = new GameObject("Slime");
                var cc = root.AddComponent<CharacterController>(); cc.radius = .55f; cc.height = 1.1f; cc.center = new Vector3(0, .55f, 0); cc.stepOffset = .3f;
                var m = MonsterModel(root, "Slime", 1.15f);
                var body = new GameObject("Hitbox"); body.transform.SetParent(root.transform, false);
                var col = body.AddComponent<CapsuleCollider>(); col.isTrigger = true; col.radius = .7f; col.height = 1.3f; col.center = new Vector3(0, .6f, 0);
                var e = root.AddComponent<SlimeEnemy>(); e.body = col; e.animator = m.GetComponent<Animator>(); e.coinPrefab = P("Coin"); e.coinDrop = 2;
                SavePrefab(root, "Slime");
            }
            {
                var root = new GameObject("Bat");
                var m = MonsterModel(root, "Bat", 1.1f);
                m.transform.localPosition -= new Vector3(0, .55f, 0);
                var col = root.AddComponent<SphereCollider>(); col.isTrigger = true; col.radius = .75f;
                var e = root.AddComponent<BatEnemy>(); e.body = col; e.animator = m.GetComponent<Animator>(); e.coinPrefab = P("Coin"); e.coinDrop = 3;
                SavePrefab(root, "Bat");
            }
            {
                var root = new GameObject("Fireball");
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(s.GetComponent<Collider>());
                s.transform.SetParent(root.transform, false); s.transform.localScale = Vector3.one * .8f;
                s.GetComponent<Renderer>().sharedMaterial = M("Assets/Materials/Fireball.mat");
                var l = new GameObject("Light").AddComponent<Light>(); l.transform.SetParent(root.transform, false);
                l.type = LightType.Point; l.color = new Color(1, .55f, .2f); l.range = 4; l.intensity = 2;
                root.AddComponent<Fireball>();
                SavePrefab(root, "Fireball");
            }
            {
                var root = new GameObject("Dragon");
                var m = MonsterModel(root, "Dragon", 3.2f);
                m.transform.localPosition -= new Vector3(0, 1.4f, 0);
                var col = root.AddComponent<SphereCollider>(); col.isTrigger = true; col.radius = 1.7f;
                var e = root.AddComponent<DragonBoss>(); e.body = col; e.animator = m.GetComponent<Animator>(); e.coinPrefab = P("Coin"); e.coinDrop = 10; e.hp = 3;
                e.fireballPrefab = P("Fireball");
                SavePrefab(root, "Dragon");
            }

            // ---- moving platform
            {
                var root = new GameObject("MovingPlatform");
                var bc = root.AddComponent<BoxCollider>(); bc.size = new Vector3(4.2f, 1.2f, 4.2f); bc.center = new Vector3(0, -.6f, 0);
                var vis = Kit("block-grass-low", root.transform, new Vector3(0, -1.2f, 0), 1f);
                vis.transform.localScale = new Vector3(4.2f / 1.08f, 2.4f, 4.2f / 1.08f);
                var under = Kit("block-grass-low", root.transform, new Vector3(0, -1.9f, 0), 1f);
                under.transform.localScale = new Vector3(2.6f, 1.4f, 2.6f);
                root.AddComponent<MovingPlatform>();
                SavePrefab(root, "MovingPlatform");
            }

            // ---- camera rig
            {
                var root = new GameObject("CameraRig");
                var rig = root.AddComponent<CameraRig>();
                var camGo = new GameObject("PlayerCam"); camGo.transform.SetParent(root.transform, false);
                var vcam = camGo.AddComponent<CinemachineCamera>();
                vcam.Priority = 10;
                vcam.Lens = new LensSettings { FieldOfView = 52, NearClipPlane = .2f, FarClipPlane = 600, Dutch = 0, ModeOverride = LensSettings.OverrideModes.None };
                var orbit = camGo.AddComponent<CinemachineOrbitalFollow>();
                orbit.OrbitStyle = CinemachineOrbitalFollow.OrbitStyles.Sphere;
                orbit.Radius = 7.2f;
                orbit.TargetOffset = new Vector3(0, 1.2f, 0);
                orbit.TrackerSettings.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.WorldSpace;
                orbit.TrackerSettings.PositionDamping = new Vector3(.25f, .35f, .25f);
                var v = orbit.VerticalAxis; v.Range = new Vector2(-25, 70); v.Value = 14; v.Wrap = false; v.Recentering.Enabled = false; orbit.VerticalAxis = v;
                var h = orbit.HorizontalAxis; h.Recentering.Enabled = false; orbit.HorizontalAxis = h;
                var comp = camGo.AddComponent<CinemachineRotationComposer>();
                comp.TargetOffset = new Vector3(0, 1.15f, 0);
                comp.Damping = new Vector2(.35f, .3f);
                var deo = camGo.AddComponent<CinemachineDeoccluder>();
                deo.CollideAgainst = 1 << Layers.Default;
                deo.IgnoreTag = "Player";
                deo.MinimumDistanceFromTarget = .4f;
                var av = deo.AvoidObstacles; av.Enabled = true; av.CameraRadius = .3f; av.DistanceLimit = 0; av.SmoothingTime = .25f; av.Damping = .35f; av.DampingWhenOccluded = 0;
                av.Strategy = CinemachineDeoccluder.ObstacleAvoidance.ResolutionStrategy.PullCameraForward; deo.AvoidObstacles = av;
                rig.vcam = vcam; rig.orbit = orbit; rig.composer = comp;

                var celGo = new GameObject("CelebrationCam"); celGo.transform.SetParent(root.transform, false);
                var cvcam = celGo.AddComponent<CinemachineCamera>(); cvcam.Priority = 0;
                cvcam.Lens = new LensSettings { FieldOfView = 40, NearClipPlane = .2f, FarClipPlane = 600 };
                var cel = celGo.AddComponent<CelebrationCam>(); cel.vcam = cvcam;
                SavePrefab(root, "CameraRig");
            }

            AssetDatabase.SaveAssets();
            Log("prefabs");
        }
    }
}
