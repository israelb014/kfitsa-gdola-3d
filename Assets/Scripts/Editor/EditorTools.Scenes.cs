using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Kfitsa3D
{
    /// Procedural level construction from the Kenney platformer kit (scaled x3: one block = 3 m)
    /// and Quaternius nature models. Islands get one box collider each, so there are no seams to snag on.
    public static partial class EditorTools
    {
        const float S = 3f;          // kit scale
        const float Tile = 6f;       // block-grass-large footprint after scaling
        static System.Random rng;
        static Transform root;       // current parent for placement
        static readonly List<Rect> keepClear = new List<Rect>();

        static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        static Transform Group(string name, Transform parent = null)
        {
            var t = new GameObject(name).transform; t.SetParent(parent ? parent : root, false); return t;
        }

        static GameObject Put(GameObject prefab, Vector3 pos, float yaw = 0, Transform parent = null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent ? parent : root);
            go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            return go;
        }

        // ------------------------------------------------------------------ terrain pieces
        /// Floating grass island: top surface centred at `top`, size tx * tz tiles of 6 m.
        static Transform Island(string name, Vector3 top, int tx, int tz, string kind = "grass", bool underside = true)
        {
            var g = Group(name); g.position = top;
            float w = tx * Tile, d = tz * Tile;
            for (int i = 0; i < tx; i++)
                for (int j = 0; j < tz; j++)
                {
                    var p = new Vector3(-w / 2 + Tile * (i + .5f), -S, -d / 2 + Tile * (j + .5f));
                    Kit($"block-{kind}-large", g, p, S, 90 * rng.Next(4));
                }
            if (underside)
            {
                int ux = Mathf.Max(1, tx - 1), uz = Mathf.Max(1, tz - 1);
                float sc = (tx <= 1 || tz <= 1) ? .7f : 1f;
                for (int i = 0; i < ux; i++)
                    for (int j = 0; j < uz; j++)
                    {
                        var p = new Vector3(-(ux - 1) * Tile / 2 + Tile * i, -2 * S, -(uz - 1) * Tile / 2 + Tile * j);
                        var u = Kit($"block-{kind}-large", g, p, S, 90 * rng.Next(4));
                        u.transform.localScale = new Vector3(S * sc * .92f, S, S * sc * .92f);
                    }
                if (tx >= 3 && tz >= 3)
                {
                    var u = Kit($"block-{kind}-large", g, new Vector3(0, -3 * S, 0), S, 0);
                    u.transform.localScale = new Vector3(S * (tx - 2) * .8f, S, S * (tz - 2) * .8f);
                }
            }
            var bc = g.gameObject.AddComponent<BoxCollider>();
            bc.size = new Vector3(w, S, d); bc.center = new Vector3(0, -S / 2, 0);
            g.gameObject.isStatic = true;
            return g;
        }

        /// Square column: `top` is the centre of its top face; `large` = 6 m footprint, else 3 m.
        static Transform Column(string name, Vector3 top, float bottomY, bool large = true, string kind = "grass")
        {
            var g = Group(name); g.position = top;
            float h = top.y - bottomY;
            int n = Mathf.Max(1, Mathf.CeilToInt(h / S - .01f));
            string piece = large ? $"block-{kind}-large" : $"block-{kind}";
            for (int i = 0; i < n; i++) Kit(piece, g, new Vector3(0, -S * (i + 1), 0), S, 90 * rng.Next(4));
            float fw = large ? Tile : S;
            var bc = g.gameObject.AddComponent<BoxCollider>();
            bc.size = new Vector3(fw, h, fw); bc.center = new Vector3(0, -h / 2, 0);
            return g;
        }

        /// Low step block (1.5 m tall) standing on a surface.
        static Transform Step(string name, Vector3 baseCentre, bool large = false)
        {
            var g = Group(name); g.position = baseCentre;
            Kit(large ? "block-grass-low-large" : "block-grass-low", g, Vector3.zero, S, 90 * rng.Next(4));
            float fw = large ? Tile : S;
            var bc = g.gameObject.AddComponent<BoxCollider>(); bc.size = new Vector3(fw, 1.5f, fw); bc.center = new Vector3(0, .75f, 0);
            return g;
        }

        /// Hexagon pillar top at `top`.
        static Transform Hex(string name, Vector3 top, float bottomY)
        {
            var g = Group(name); g.position = top;
            float h = top.y - bottomY; int n = Mathf.Max(1, Mathf.CeilToInt(h / S - .01f));
            for (int i = 0; i < n; i++) Kit("block-grass-hexagon", g, new Vector3(0, -S * (i + 1), 0), S, 30 * (i % 2));
            var mc = g.gameObject.AddComponent<CapsuleCollider>(); mc.radius = 1.75f; mc.height = h; mc.center = new Vector3(0, -h / 2, 0);
            var top2 = new GameObject("Top").AddComponent<BoxCollider>(); top2.transform.SetParent(g, false);
            top2.size = new Vector3(3.2f, 1, 3.2f); top2.center = new Vector3(0, -.5f, 0);
            return g;
        }

        /// Sloped grass ramp starting at `bottomEdge` (centre of its low edge) climbing towards +z (rotated by yaw).
        static Transform Slope(string name, Vector3 bottomEdge, float width, float length, float rise, float yaw = 0, bool noSlide = false)
        {
            var g = Group(name); g.position = bottomEdge; g.rotation = Quaternion.Euler(0, yaw, 0);
            float a = Mathf.Atan2(rise, length) * Mathf.Rad2Deg, L = Mathf.Sqrt(length * length + rise * rise), T = S;
            var s = new GameObject("Ramp").transform; s.SetParent(g, false);
            var rot = Quaternion.Euler(-a, 0, 0);
            s.localRotation = rot; s.localPosition = -(rot * new Vector3(0, T, -L / 2));
            var bc = s.gameObject.AddComponent<BoxCollider>(); bc.size = new Vector3(width, T, L); bc.center = new Vector3(0, T / 2, 0);
            var v = Kit("block-grass-large", s, Vector3.zero, 1);
            v.transform.localScale = new Vector3(width / 2.08f, T, L / 2.08f);
            if (noSlide) s.gameObject.tag = "NoSlide";
            return g;
        }

        /// Solid wall of stacked 3 m blocks: xz = centre of footprint, from y0 to y1.
        static Transform Wall(string name, Vector3 baseCentre, float sx, float sz, float height)
        {
            var g = Group(name); g.position = baseCentre;
            int nx = Mathf.Max(1, Mathf.RoundToInt(sx / S)), nz = Mathf.Max(1, Mathf.RoundToInt(sz / S)), ny = Mathf.Max(1, Mathf.RoundToInt(height / S));
            for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) for (int k = 0; k < ny; k++)
                        Kit("block-grass", g, new Vector3(-sx / 2 + S * (i + .5f), S * k, -sz / 2 + S * (j + .5f)), S, 90 * rng.Next(4));
            var bc = g.gameObject.AddComponent<BoxCollider>(); bc.size = new Vector3(nx * S, ny * S, nz * S); bc.center = new Vector3(0, ny * S / 2, 0);
            return g;
        }

        static GameObject WaterPlane(string name, Vector3 centre, float sx, float sz, float depth)
        {
            var mesh = WaterMesh();
            var go = new GameObject(name); go.transform.SetParent(root, false); go.transform.position = centre;
            var vis = new GameObject("Surface"); vis.transform.SetParent(go.transform, false);
            vis.transform.localScale = new Vector3(sx, 1, sz);
            vis.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = vis.AddComponent<MeshRenderer>(); mr.sharedMaterial = M("Assets/Materials/Water.mat"); mr.shadowCastingMode = ShadowCastingMode.Off;
            var bc = go.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(sx, depth, sz); bc.center = new Vector3(0, -depth / 2, 0);
            go.AddComponent<WaterVolume>();
            return go;
        }

        static Mesh WaterMesh()
        {
            const string path = "Assets/Art/Generated/WaterGrid.asset";
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (m) return m;
            Directory.CreateDirectory("Assets/Art/Generated");
            int n = 64; var v = new List<Vector3>(); var tris = new List<int>(); var uv = new List<Vector2>();
            for (int j = 0; j <= n; j++) for (int i = 0; i <= n; i++) { v.Add(new Vector3(i / (float)n - .5f, 0, j / (float)n - .5f)); uv.Add(new Vector2(i / (float)n, j / (float)n)); }
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
                {
                    int a = j * (n + 1) + i, b = a + 1, c = a + n + 1, d = c + 1;
                    tris.AddRange(new[] { a, c, b, b, c, d });
                }
            m = new Mesh { name = "WaterGrid" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // ------------------------------------------------------------------ pickups and actors
        static void CoinLine(Vector3 a, Vector3 b, int n) { for (int i = 0; i < n; i++) Put(P("Coin"), Vector3.Lerp(a, b, n == 1 ? .5f : i / (float)(n - 1))); }
        static void CoinRing(Vector3 c, float r, int n) { for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n; Put(P("Coin"), c + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r)); } }
        static void CoinArc(Vector3 a, Vector3 b, float h, int n)
        {
            for (int i = 0; i < n; i++) { float t = n == 1 ? .5f : i / (float)(n - 1); Put(P("Coin"), Vector3.Lerp(a, b, t) + Vector3.up * (4 * h * t * (1 - t))); }
        }
        static void CoinColumn(Vector3 bottom, float height, int n) { for (int i = 0; i < n; i++) Put(P("Coin"), bottom + Vector3.up * (height * i / Mathf.Max(1, n - 1))); }

        static BigStar Star(string id, string title, Vector3 pos, bool hidden = false)
        {
            var s = Put(P("BigStar"), pos).GetComponent<BigStar>(); s.id = id; s.title = title; s.hiddenUntilRevealed = hidden; s.name = "Star_" + id; return s;
        }

        static void SignAt(Vector3 pos, float yaw, string text, string glyph, float radius = 4.5f)
        {
            var s = Put(P("Sign"), pos, yaw).GetComponent<Sign>(); s.text = text; s.glyph = glyph; s.radius = radius;
        }

        static GameObject Slime(Vector3 pos, float wander = 3.5f) { var e = Put(P("Slime"), pos, R(0, 360)); e.GetComponent<SlimeEnemy>().wanderRadius = wander; return e; }
        static GameObject Bat(Vector3 pos, float radius = 3f) { var e = Put(P("Bat"), pos); e.GetComponent<BatEnemy>().radius = radius; return e; }

        static GameObject Crate(Vector3 pos, int coins = 3, string revealStar = null)
        {
            var c = Put(P("Crate"), pos, 90 * rng.Next(4)); var b = c.GetComponent<BreakableCrate>(); b.coins = coins; b.revealStar = revealStar ?? ""; return c;
        }

        static MovingPlatform Mover(Vector3 pos, Vector3 offset, float speed = 2.6f, float pause = .7f, float spin = 0)
        {
            var m = Put(P("MovingPlatform"), pos).GetComponent<MovingPlatform>();
            m.points = offset == Vector3.zero ? new[] { Vector3.zero } : new[] { Vector3.zero, offset };
            m.speed = speed; m.pause = pause; m.spinDegPerSec = spin; return m;
        }

        static Spring SpringAt(Vector3 pos, float up, Vector3 push, float yaw = 0)
        {
            var s = Put(P("Spring"), pos, yaw).GetComponent<Spring>(); s.up = up; s.push = push; return s;
        }

        // ------------------------------------------------------------------ decoration
        static readonly string[] Grass = { "Grass_Common_Short", "Grass_Common_Tall", "Grass_Wispy_Short", "Grass_Wispy_Tall", "Clover_1", "Clover_2" };
        static readonly string[] Flowers = { "Flower_3_Group", "Flower_4_Group", "Flower_3_Group", "Clover_1" };
        static readonly string[] EdgePlants = { "Fern_1", "Plant_1", "Plant_7", "Fern_1" };
        static readonly string[] Trees = { "CommonTree_1", "CommonTree_2", "CommonTree_3", "CommonTree_4", "CommonTree_5" };
        static readonly string[] Pines = { "Pine_1", "Pine_3", "Pine_5" };
        static readonly string[] Rocks = { "Rock_Medium_1", "Rock_Medium_2", "Rock_Medium_3" };
        static readonly string[] Small = { "Mushroom_Common", "Mushroom_Laetiporus", "Pebble_Round_1", "Pebble_Round_3" };

        static GameObject Nat(string name, Vector3 pos, float scale, Transform parent = null)
        {
            var go = Inst(NatDir + name + ".fbx", parent ? parent : root);
            go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0, R(0, 360), 0); go.transform.localScale = Vector3.one * scale;
            go.isStatic = true;
            return go;
        }

        static void Tree(Vector3 pos, float scale = .75f, bool pine = false)
        {
            var arr = pine ? Pines : Trees;
            var t = Nat(arr[rng.Next(arr.Length)], pos, scale * R(.85f, 1.15f));
            var c = t.AddComponent<CapsuleCollider>(); c.radius = .45f; c.height = 6; c.center = new Vector3(0, 3, 0);
        }

        static bool Clear(Vector3 p) { foreach (var r in keepClear) if (r.Contains(new Vector2(p.x, p.z))) return false; return true; }

        /// Scatter grass, flowers and small props over a rectangle at height y (keeps `keepClear` paths free).
        static void Scatter(Vector3 centre, float sx, float sz, int grass, int flowers, int small, float margin = .8f)
        {
            var g = Group("Deco");
            grass = grass * 3 / 5; flowers = flowers * 3 / 5;
            void Do(string[] set, int count, float sMin, float sMax, bool edgeOnly)
            {
                for (int i = 0; i < count; i++)
                {
                    var p = centre + new Vector3(R(-sx / 2 + margin, sx / 2 - margin), 0, R(-sz / 2 + margin, sz / 2 - margin));
                    if (edgeOnly)
                    {   // push big plants to the rim of the island so they never block the view
                        if (rng.Next(2) == 0) p.x = centre.x + Mathf.Sign(p.x - centre.x + .01f) * R(sx / 2 - 2.6f, sx / 2 - margin);
                        else p.z = centre.z + Mathf.Sign(p.z - centre.z + .01f) * R(sz / 2 - 2.6f, sz / 2 - margin);
                    }
                    if (!Clear(p)) continue;
                    var go = Nat(set[rng.Next(set.Length)], p, R(sMin, sMax), g);
                    go.layer = Layers.Deco;
                    NoShadowsSmall(go);
                }
            }
            Do(Grass, grass, .45f, .75f, false); Do(Flowers, flowers, .5f, .8f, false); Do(Small, small, .5f, .8f, false);
            Do(EdgePlants, Mathf.Max(2, flowers / 3), .6f, .95f, true);
        }
        static void NoShadowsSmall(GameObject go) { foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off; }

        static void RockAt(Vector3 pos, float scale = .8f)
        {
            var r = Nat(Rocks[rng.Next(Rocks.Length)], pos, scale);
            r.AddComponent<MeshCollider>().sharedMesh = r.GetComponentInChildren<MeshFilter>()?.sharedMesh;
            var mf = r.GetComponentInChildren<MeshFilter>();
            if (mf && mf.transform != r.transform) { Object.DestroyImmediate(r.GetComponent<MeshCollider>()); mf.gameObject.AddComponent<MeshCollider>(); }
        }

        // ------------------------------------------------------------------ common scene parts
        static void Lighting(Color top, Color mid, Color low, float sunYaw = -40)
        {
            var sky = M("Assets/Materials/Sky.mat");
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = top; RenderSettings.ambientEquatorColor = mid; RenderSettings.ambientGroundColor = low;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = new Color(.74f, .88f, 1f);
            RenderSettings.fogStartDistance = 70; RenderSettings.fogEndDistance = 260;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = new Color(1f, .95f, .86f); sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft; sun.shadowStrength = .8f; sun.shadowBias = .04f; sun.shadowNormalBias = .4f;
            sun.transform.rotation = Quaternion.Euler(50, sunYaw, 0);
            RenderSettings.sun = sun;
            var data = sun.gameObject.AddComponent<UniversalAdditionalLightData>();
            data.usePipelineSettings = true;
        }

        static Volume GlobalVolume(string profile)
        {
            var v = new GameObject("PostFX").AddComponent<Volume>();
            v.isGlobal = true; v.priority = 0; v.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profile);
            return v;
        }

        static Camera MainCamera(bool brain)
        {
            var go = new GameObject("Main Camera"); go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>(); cam.fieldOfView = 52; cam.nearClipPlane = .2f; cam.farClipPlane = 600;
            cam.clearFlags = CameraClearFlags.Skybox;
            var d = go.AddComponent<UniversalAdditionalCameraData>(); d.renderPostProcessing = true; d.antialiasing = AntialiasingMode.None; d.renderShadows = true;
            go.AddComponent<AudioListener>();
            if (brain)
            {
                var b = go.AddComponent<CinemachineBrain>();
                b.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, .7f);
                b.UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;
            }
            return cam;
        }

        /// Player, cameras and Level component for a playable scene.
        static Level Gameplay(string levelId, string display, string music, Color lightBar, Vector3 spawn, float spawnYaw, float killY, int stars)
        {
            var cam = MainCamera(true);
            var spawnT = new GameObject("DefaultSpawn").transform; spawnT.position = spawn; spawnT.rotation = Quaternion.Euler(0, spawnYaw, 0);
            var player = Put(P("Player"), spawn, spawnYaw, null);
            player.transform.SetParent(null);
            var pc = player.GetComponent<PlayerController>(); pc.cameraTransform = cam.transform;
            var rigGo = Put(P("CameraRig"), spawn, 0, null); rigGo.transform.SetParent(null);
            var rig = rigGo.GetComponent<CameraRig>(); rig.player = pc;
            rig.vcam.Follow = player.transform; rig.vcam.LookAt = player.transform;
            cam.transform.position = spawn + Quaternion.Euler(14, spawnYaw, 0) * new Vector3(0, 0, -7.2f) + Vector3.up * 1.2f;
            cam.transform.LookAt(spawn + Vector3.up * 1.15f);
            var lv = new GameObject("Level").AddComponent<Level>();
            lv.levelId = levelId; lv.displayName = display; lv.music = music; lv.lightBar = lightBar; lv.defaultSpawn = spawnT; lv.killY = killY; lv.starsInLevel = stars;
            return lv;
        }

        static UnityEngine.SceneManagement.Scene NewScene()
        {
            var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            keepClear.Clear();
            root = null;
            return s;
        }

        static void SaveScene(UnityEngine.SceneManagement.Scene s, string name)
        {
            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(s, $"Assets/Scenes/{name}.unity");
        }

        // ------------------------------------------------------------------ scenes
        public static void SceneStep()
        {
            BuildMenu();
            BuildHub();
            BuildLevel1();
            EditorBuildSettings.scenes = new[] { "Menu", "Hub", "Level1" }.Select(n => new EditorBuildSettingsScene($"Assets/Scenes/{n}.unity", true)).ToArray();
            Log("scenes");
        }

        static void BuildMenu()
        {
            var s = NewScene(); rng = new System.Random(7);
            Lighting(new Color(.78f, .87f, 1f), new Color(.74f, .78f, .84f), new Color(.5f, .47f, .42f), -150);
            GlobalVolume("Assets/Settings/MenuVolume.asset");
            root = Group("World", null);
            Island("MenuIsland", Vector3.zero, 3, 3);
            Island("FarIsland1", new Vector3(-26, 4, 34), 2, 2);
            Island("FarIsland2", new Vector3(22, -3, 40), 3, 2);
            Column("FarPillar", new Vector3(8, 6, 30), -10, true);
            Tree(new Vector3(-4.5f, 0, 4), .8f); Tree(new Vector3(5.5f, 0, 5.5f), .7f, true); Tree(new Vector3(-26, 4, 34), .9f); Tree(new Vector3(20, -3, 40), .9f); Tree(new Vector3(25, -3, 38), .7f, true);
            RockAt(new Vector3(3.5f, 0, 2.5f), .55f);
            keepClear.Add(new Rect(-7, -9, 12, 10.5f));
            Scatter(Vector3.zero, 18, 18, 90, 30, 8, 1f);
            Kit("flag", root, new Vector3(-3.2f, 0, 2.6f), 3, 30);

            var hero = Put(P("MenuHero"), new Vector3(0, 0, 0), 205, null);
            var cam = MainCamera(false);
            cam.transform.position = new Vector3(-1.2f, 2.1f, -4.6f);
            cam.transform.LookAt(new Vector3(1.0f, 1.1f, 0));
            cam.fieldOfView = 42;
            var menu = new GameObject("MenuScene").AddComponent<MenuScene>(); menu.hero = hero.GetComponentInChildren<Animator>(); menu.cam = cam.transform;
            SaveScene(s, "Menu");
        }

        static void BuildHub()
        {
            var s = NewScene(); rng = new System.Random(11);
            Lighting(new Color(.78f, .87f, 1f), new Color(.74f, .78f, .84f), new Color(.5f, .47f, .42f));
            GlobalVolume("Assets/Settings/GameVolume.asset");
            Gameplay("Hub", "העולם המרכזי", "hub", new Color(.3f, .6f, 1f), new Vector3(0, 0, -9), 0, -14, 0);
            root = Group("World", null);
            keepClear.Add(new Rect(-2.5f, -15, 5, 30)); keepClear.Add(new Rect(-15, -2.5f, 30, 5));
            Island("HubIsland", Vector3.zero, 5, 5);
            Step("Stage", new Vector3(0, 0, 9), true);
            var portal = Put(P("Portal"), new Vector3(0, 1.5f, 10.5f), 180).GetComponent<Portal>(); portal.scene = Game.LevelScene; portal.label = "עמק הקפיצות";
            SignAt(new Vector3(-3.5f, 0, -5.5f), 160, "ברוכים הבאים, צוקי ציקי! היכנסו לשער כדי לצאת להרפתקה", "move", 4f);
            SignAt(new Vector3(3.5f, 0, -1), 200, "לחצו כדי לקפוץ. בנחיתה קפצו שוב - כפולה ואז משולשת!", "jump", 4f);
            SignAt(new Vector3(-6f, 0, 3), 140, "הזיזו את המצלמה", "look", 4f);
            CoinRing(new Vector3(0, 1, 0), 3.2f, 8);
            // little side challenge: spring to a floating islet
            SpringAt(new Vector3(9, 0, -6), 24, new Vector3(0, 0, 3.5f));
            Island("HubIslet", new Vector3(10, 7, 4), 1, 1);
            CoinRing(new Vector3(10, 8, 4), 1.6f, 6);
            Put(P("Heart"), new Vector3(10, 7.2f, 4));
            Island("HubBack", new Vector3(-12, -2, 22), 2, 2);
            Column("HubPillar", new Vector3(-20, 3, 6), -12, false);
            for (int i = 0; i < 7; i++) { float a = i * 51 + 20; var p = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * 12.5f, 0, Mathf.Sin(a * Mathf.Deg2Rad) * 12.5f); if (Clear(p)) Tree(p, .7f, i % 3 == 0); }
            RockAt(new Vector3(-11, 0, -11), .7f); RockAt(new Vector3(12, 0, 11), .6f);
            Scatter(Vector3.zero, 30, 30, 160, 50, 16);
            Kit("flag", root, new Vector3(-12, 0, -12), 3); Kit("fence-straight", root, new Vector3(13.5f, 0, -3), 3, 90); Kit("fence-straight", root, new Vector3(13.5f, 0, 0), 3, 90);
            SaveScene(s, "Hub");
        }

        static void BuildLevel1()
        {
            var s = NewScene(); rng = new System.Random(2024);
            Lighting(new Color(.78f, .87f, 1f), new Color(.74f, .78f, .84f), new Color(.5f, .47f, .42f));
            GlobalVolume("Assets/Settings/GameVolume.asset");
            Gameplay("L1", "עמק הקפיצות", "level", new Color(.2f, .85f, .45f), new Vector3(0, 0, 0), 0, -14, 5);
            root = Group("World", null);

            // ---------------- A: start meadow
            root = Group("A_Meadow", null);
            keepClear.Add(new Rect(-2.5f, -6, 5, 24));
            Island("Meadow", new Vector3(0, 0, 6), 5, 4);
            var back = Put(P("Portal"), new Vector3(-10, 0, -2.5f), 150).GetComponent<Portal>(); back.scene = Game.HubScene; back.label = "העולם המרכזי";
            SignAt(new Vector3(3.5f, 0, 3.5f), 200, "לחצו כדי לקפוץ. בנחיתה קפצו שוב מיד - כפולה ואז משולשת!", "jump");
            SignAt(new Vector3(-4.5f, 0, 8.5f), 150, "אגרוף שובר ארגזים ומעיף אויבים", "action");
            SignAt(new Vector3(4.5f, 0, 13), 210, "בזמן ריצה: התכופפו ואז קפצו לקפיצה ארוכה. באוויר: הלמה!", "crouch");
            SignAt(new Vector3(-3.5f, 0, -3), 160, "המצלמה מאחור", "camera");
            CoinLine(new Vector3(0, 1, 4), new Vector3(0, 1, 16), 6);
            CoinRing(new Vector3(8, 1, 7), 2.4f, 8);
            Crate(new Vector3(-8, 0, 5)); Crate(new Vector3(-9.6f, 0, 5.2f)); Crate(new Vector3(-8.8f, 1.5f, 5.1f), 5);
            Slime(new Vector3(7, 0, 14)); Slime(new Vector3(-6, 0, 15));
            Tree(new Vector3(-13, 0, -4)); Tree(new Vector3(13, 0, -4.5f), .7f, true); Tree(new Vector3(-13, 0, 16)); Tree(new Vector3(13, 0, 16)); Tree(new Vector3(12.5f, 0, 4), .65f);
            RockAt(new Vector3(-12, 0, 10), .7f); RockAt(new Vector3(11, 0, -1), .5f);
            Scatter(new Vector3(0, 0, 6), 30, 24, 170, 50, 14);
            Kit("fence-straight", root, new Vector3(-6, 0, -5.4f), 3); Kit("fence-straight", root, new Vector3(-3, 0, -5.4f), 3); Kit("fence-straight", root, new Vector3(3, 0, -5.4f), 3); Kit("fence-straight", root, new Vector3(6, 0, -5.4f), 3);

            // ---------------- B: steps and the triple-jump cliff (star 1)
            root = Group("B_Steps", null);
            keepClear.Add(new Rect(-2.5f, 20, 5, 26));
            Island("B1", new Vector3(0, 1.5f, 26), 3, 2);
            Step("B1_Step", new Vector3(-4.5f, 1.5f, 30.5f));
            CoinLine(new Vector3(0, 2.5f, 22), new Vector3(0, 2.5f, 30), 5);
            Slime(new Vector3(5, 1.5f, 27), 3);
            SignAt(new Vector3(2.5f, 1.5f, 30.5f), 200, "קיר גבוה? קפיצה כפולה - או תפסו את הקצה ולחצו קפיצה", "jump");
            Island("B2", new Vector3(0, 4.5f, 40), 3, 2);
            Column("Cliff", new Vector3(13, 9, 40), -9, true);
            Star("L1_S1", "קפיצה משולשת אל הצוק", new Vector3(13, 9, 40));
            SignAt(new Vector3(5, 4.5f, 36), 230, "רוצו וקפצו שלוש פעמים ברצף - או התכופפו וקפצו לאחור", "crouch");
            CoinArc(new Vector3(6, 6, 40), new Vector3(11.5f, 10.5f, 40), 2.5f, 5);
            Tree(new Vector3(-7, 4.5f, 44), .7f); Tree(new Vector3(-7.5f, 1.5f, 22), .6f, true); Tree(new Vector3(15, 9, 42), .55f);
            Scatter(new Vector3(0, 1.5f, 26), 18, 12, 60, 18, 5);
            Scatter(new Vector3(0, 4.5f, 40), 18, 12, 60, 18, 5);

            // ---------------- C: the river (water, moving platforms, bats)
            root = Group("C_River", null);
            WaterPlane("River", new Vector3(0, -1, 62), 46, 34, 5);
            Island("Riverbed", new Vector3(0, -5, 62), 7, 5, "grass", false);
            Island("Shore", new Vector3(0, 0, 74), 4, 1, "grass", false);
            Step("ShoreStep", new Vector3(6, 0, 74.5f));
            Mover(new Vector3(0, 4, 50), new Vector3(0, 0, 7), 2.4f, .8f);
            CoinLine(new Vector3(0, 5.2f, 50), new Vector3(0, 5.2f, 57), 4);
            Mover(new Vector3(-5, 5, 63.5f), new Vector3(10, 0, 0), 2.8f, .6f);
            CoinLine(new Vector3(-5, 6.2f, 63.5f), new Vector3(5, 6.2f, 63.5f), 5);
            Mover(new Vector3(0, 3, 70), new Vector3(0, 2.6f, 0), 1.6f, 1f);
            Island("Islet", new Vector3(13, 1, 62), 1, 1);
            Crate(new Vector3(12, 1, 61), 4); Put(P("Heart"), new Vector3(14, 1.2f, 63.5f));
            CoinRing(new Vector3(13, 2, 62), 1.8f, 6);
            Bat(new Vector3(-3, 7.5f, 56)); Bat(new Vector3(4, 8, 67));
            CoinArc(new Vector3(-8, -.2f, 60), new Vector3(8, -.2f, 60), 0, 5);   // under-water treasure line for swimmers
            Nat("Rock_Medium_2", new Vector3(-15, -5, 55), 1.4f); Nat("Rock_Medium_3", new Vector3(16, -5, 70), 1.2f);

            // ---------------- D: far bank, checkpoint, secret island (star 4)
            root = Group("D_Bank", null);
            keepClear.Add(new Rect(-2.5f, 78, 5, 18));
            Island("Bank", new Vector3(0, 3, 87), 4, 3);
            Put(P("Checkpoint"), new Vector3(0, 3, 81)).GetComponent<Checkpoint>().id = "cp1";
            Put(P("Heart"), new Vector3(8, 3.2f, 84));
            Slime(new Vector3(-6, 3, 90)); Slime(new Vector3(6, 3, 92));
            CoinLine(new Vector3(-4, 4, 94), new Vector3(4, 4, 94), 5);
            for (int i = 0; i < 6; i++) Kit("hedge", root, new Vector3(-11.3f, 3, 80.5f + i * 3), 3, 90);
            Tree(new Vector3(-10, 3, 95), .8f); Tree(new Vector3(10.5f, 3, 79.5f), .7f, true); Tree(new Vector3(10, 3, 94.5f), .65f);
            Scatter(new Vector3(0, 3, 87), 24, 18, 110, 34, 10);
            // secret
            var hopper = Group("SecretStep"); hopper.position = new Vector3(-16, .9f, 88);
            Kit("platform", hopper, Vector3.zero, 3); var hb = hopper.gameObject.AddComponent<BoxCollider>(); hb.size = new Vector3(3, .6f, 3); hb.center = new Vector3(0, .3f, 0);
            Island("SecretIsland", new Vector3(-26, 0, 88), 2, 2);
            var reveal = Group("SecretCoins"); var keep = root; root = reveal; CoinRing(new Vector3(-26, 1, 88), 3.5f, 10); root = keep;
            reveal.gameObject.SetActive(false);
            var zoneGo = new GameObject("SecretZone"); zoneGo.transform.SetParent(root, false); zoneGo.transform.position = new Vector3(-26, 2, 88);
            var zb = zoneGo.AddComponent<BoxCollider>(); zb.isTrigger = true; zb.size = new Vector3(11, 4, 11);
            var sz = zoneGo.AddComponent<SecretZone>(); sz.flagId = "L1_secret"; sz.reveal = new[] { reveal.gameObject }; sz.hide = new GameObject[0];
            var sw = Put(P("PoundSwitch"), new Vector3(-26, 0, 91)).GetComponent<PoundSwitch>(); sw.flagId = "L1_switch"; sw.revealStar = "L1_S4"; sw.show = new GameObject[0];
            Star("L1_S4", "האי הנסתר", new Vector3(-26, 0, 84.5f), true);
            SpringAt(new Vector3(-21.5f, 0, 92), 22, new Vector3(0, 0, 6), 90);
            Tree(new Vector3(-30, 0, 92), .7f); Tree(new Vector3(-30.5f, 0, 84), .6f, true);
            Scatter(new Vector3(-26, 0, 88), 12, 12, 40, 16, 6);
            SignAt(new Vector3(-29, 0, 90.5f), 120, "בזמן קפיצה התכופפו בשביל הלמה - נסו על הכפתור!", "crouch");

            // ---------------- E: wall-jump shaft (star 2)
            root = Group("E_Walls", null);
            keepClear.Add(new Rect(-2.5f, 100, 5, 12));
            Island("E", new Vector3(0, 3, 106), 3, 2);
            Island("ShaftFloor", new Vector3(16, 3, 106), 2, 2);
            Wall("WallA", new Vector3(12.5f, 3, 106), 3, 6, 15);
            Wall("WallB", new Vector3(19.5f, 3, 106), 3, 6, 15);
            Star("L1_S2", "פסגת הקירות", new Vector3(19.5f, 18, 106));
            CoinColumn(new Vector3(16, 5, 106), 11, 6);
            SignAt(new Vector3(8, 3, 101.5f), 220, "קפצו אל הקיר, ובזמן ההחלקה לחצו קפיצה שוב ושוב", "jump");
            Slime(new Vector3(-5, 3, 108), 3);
            Tree(new Vector3(-7.5f, 3, 102), .7f); Tree(new Vector3(-7, 3, 111), .6f, true);
            Scatter(new Vector3(0, 3, 106), 18, 12, 60, 18, 6);

            // ---------------- F: ramp, slide slope, spring to the floating island (star 3)
            root = Group("F_Hill", null);
            Slope("Ramp", new Vector3(-5, 3, 112), 8, 6, 4.5f);
            Slope("SlideSlope", new Vector3(5, 3, 112), 8, 3.4f, 4.5f);
            Wall("Divider", new Vector3(0, 3, 115), 3, 6, 4.5f);
            CoinLine(new Vector3(5, 4.6f, 113.2f), new Vector3(5, 7.2f, 115.2f), 3);
            Island("F", new Vector3(0, 7.5f, 124), 3, 2);
            Put(P("Checkpoint"), new Vector3(-5, 7.5f, 120.5f)).GetComponent<Checkpoint>().id = "cp2";
            SpringAt(new Vector3(6, 7.5f, 127), 26, new Vector3(0, 0, 4.5f), 45);
            Island("FloatIsle", new Vector3(12, 14, 134), 1, 1);
            Crate(new Vector3(10.6f, 14, 133), 3); Crate(new Vector3(12, 14, 132.6f), 2, "L1_S3"); Crate(new Vector3(13.4f, 14, 133), 3);
            Star("L1_S3", "האי המרחף", new Vector3(12, 14, 135.3f), true);
            CoinColumn(new Vector3(6, 10, 127), 4, 3);
            Slime(new Vector3(-4, 7.5f, 127), 3);
            Bat(new Vector3(8, 16.5f, 129), 2.5f);
            Tree(new Vector3(-7.5f, 7.5f, 128.5f), .7f); Tree(new Vector3(8, 7.5f, 119.5f), .55f, true);
            Scatter(new Vector3(0, 7.5f, 124), 18, 12, 60, 18, 6);

            // ---------------- G: hexagon bridge
            root = Group("G_Bridge", null);
            Hex("Hex1", new Vector3(0, 8, 134.5f), -8);
            Hex("Hex2", new Vector3(-3, 8.6f, 139.8f), -8);
            Hex("Hex3", new Vector3(.5f, 8, 144.2f), -8);
            Put(P("Coin"), new Vector3(0, 9, 134.5f)); Put(P("Coin"), new Vector3(-3, 9.6f, 139.8f)); Put(P("Heart"), new Vector3(.5f, 8.2f, 144.2f));
            Bat(new Vector3(-1, 11, 140), 2.5f);

            // ---------------- H: boss arena (star 5)
            root = Group("H_Arena", null);
            Island("Arena", new Vector3(0, 7.5f, 161), 5, 5);
            var barrierRoot = Group("Barriers");
            var barriers = new List<GameObject>();
            GameObject Barrier(Vector3 c, Vector3 size, bool fence)
            {
                var b = new GameObject("Barrier"); b.transform.SetParent(barrierRoot, false); b.transform.position = c; b.layer = 12;   // blocks the hero, not the camera
                var col = b.AddComponent<BoxCollider>(); col.size = size; col.center = new Vector3(0, size.y / 2, 0);
                if (fence) for (float x = -size.x / 2 + 1.5f; x < size.x / 2; x += 3) { var f = Kit("fence-straight", b.transform, new Vector3(x, 0, 0), 3); Recolor(f, M("Assets/Materials/Barrier.mat")); }
                barriers.Add(b); return b;
            }
            Barrier(new Vector3(0, 7.5f, 146.6f), new Vector3(30, 6, .8f), true);
            Barrier(new Vector3(0, 7.5f, 175.6f), new Vector3(30, 8, .8f), false);
            var side1 = Barrier(new Vector3(-14.6f, 7.5f, 161), new Vector3(.8f, 8, 30), false);
            var side2 = Barrier(new Vector3(14.6f, 7.5f, 161), new Vector3(.8f, 8, 30), false);
            var centre = new GameObject("ArenaCentre").transform; centre.SetParent(root, false); centre.position = new Vector3(0, 7.5f, 162);
            var reward = Star("L1_S5", "דרקוני הבלבולי", new Vector3(0, 7.5f, 162), true);
            var dragon = Put(P("Dragon"), new Vector3(0, 16, 171), 180).GetComponent<DragonBoss>();
            dragon.arenaCenter = centre; dragon.arenaRadius = 11; dragon.rewardStar = reward; dragon.barriers = barriers.ToArray();
            var trig = new GameObject("BossTrigger"); trig.transform.SetParent(root, false); trig.transform.position = new Vector3(0, 9, 154f);
            var tb = trig.AddComponent<BoxCollider>(); tb.isTrigger = true; tb.size = new Vector3(28, 5, 2);
            trig.AddComponent<BossTrigger>().boss = dragon;
            var zone = new GameObject("ArenaCamZone"); zone.transform.SetParent(root, false); zone.transform.position = new Vector3(0, 10, 161);
            var zcol = zone.AddComponent<BoxCollider>(); zcol.size = new Vector3(30, 14, 28);
            var cz = zone.AddComponent<CameraZone>(); cz.radius = 13; cz.lockPitch = true; cz.pitch = 24;
            var home = Put(P("Portal"), new Vector3(-10, 7.5f, 172), 150).GetComponent<Portal>(); home.scene = Game.HubScene; home.label = "העולם המרכזי";
            foreach (var p in new[] { new Vector3(-12, 7.5f, 149), new Vector3(12, 7.5f, 149), new Vector3(-12.5f, 7.5f, 173), new Vector3(12.5f, 7.5f, 173) }) RockAt(p, .9f);
            Tree(new Vector3(-12.5f, 7.5f, 161), .8f, true); Tree(new Vector3(12.5f, 7.5f, 161), .8f, true);
            keepClear.Add(new Rect(-11, 151, 22, 20));
            Scatter(new Vector3(0, 7.5f, 161), 30, 30, 90, 20, 8);
            CoinRing(new Vector3(0, 8.5f, 162), 6, 12);

            // distant scenery
            root = Group("Scenery", null);
            Island("FarA", new Vector3(-45, -6, 40), 3, 3); Tree(new Vector3(-45, -6, 40), 1.1f);
            Island("FarB", new Vector3(48, -2, 110), 3, 2); Tree(new Vector3(46, -2, 110), 1.1f, true);
            Island("FarC", new Vector3(-40, 10, 150), 2, 2); Tree(new Vector3(-40, 10, 150), 1f);
            Column("FarCol", new Vector3(40, 14, 40), -20, true);
            Island("FarD", new Vector3(30, -8, 190), 4, 3);
            SaveScene(s, "Level1");
        }
    }
}
