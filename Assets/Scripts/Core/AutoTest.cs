using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kfitsa3D
{
    /// Only with the -autotest argument: tours the game with scripted input, logs movement numbers and fps,
    /// and saves screenshots to the folder given by -shots (default: persistentDataPath/shots). Then quits.
    public class AutoTest : MonoBehaviour
    {
        string dir; GameInput gi; float fpsAcc; int fpsN;

        public static void Create()
        {
            if (!Game.AutoTest) return;
            var go = new GameObject("AutoTest"); DontDestroyOnLoad(go); go.AddComponent<AutoTest>();
        }

        static string Arg(string name, string def)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return def;
        }

        static void Log(string s) => Debug.Log("AUTO " + s);

        IEnumerator Start()
        {
            dir = Arg("-shots", Path.Combine(Application.persistentDataPath, "shots"));
            Directory.CreateDirectory(dir);
            string only = Arg("-tour", "all");
            int q = int.Parse(Arg("-quality", "-1"));
            if (q >= 0) QualityManager.Apply(q);
            Game.Save.ResetProgress();
            yield return new WaitForSecondsRealtime(3f);
            gi = GameInput.I;
            yield return Shot("00_menu");
            if (only == "all" || only == "level") yield return LevelTour();
            if (only == "all" || only == "move") yield return MoveTests();
            if (only == "all" || only == "hub") { Game.Load(Game.HubScene, null); yield return Wait(3.5f); yield return Shot("60_hub"); yield return Hold(new Vector2(0, 1), 1.6f); yield return Shot("61_hub_run"); gi.NoteTouch(); yield return Wait(1f); yield return Shot("62_hub_touch"); }
            Log("DONE");
            Application.Quit();
        }

        void Update() { if (Time.unscaledDeltaTime > 0) { fpsAcc += Time.unscaledDeltaTime; fpsN++; } }

        IEnumerator Wait(float s) { yield return new WaitForSecondsRealtime(s); }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            float fps = fpsN > 0 ? fpsN / fpsAcc : 0; fpsAcc = 0; fpsN = 0;
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            Log($"shot {name} fps={fps:F0} scene={SceneManager.GetActiveScene().name}" + (PlayerController.I ? $" pos={PlayerController.I.transform.position:F1} state={PlayerController.I.State}" : ""));
            yield return null;
        }

        PlayerController P => PlayerController.I;

        IEnumerator Hold(Vector2 move, float sec, bool jumpHeld = false)
        {
            float t = 0;
            while (t < sec) { gi.touchMove = move; gi.touchJumpHeld = jumpHeld; t += Time.deltaTime; yield return null; }
            gi.touchMove = Vector2.zero; gi.touchJumpHeld = false;
        }

        IEnumerator Press(System.Action set) { set(); yield return null; }

        IEnumerator Warp(Vector3 pos, float yaw, float settle = 1.4f)
        {
            P.Warp(pos); P.FaceTowards(pos + Quaternion.Euler(0, yaw, 0) * Vector3.forward);
            yield return null;
            CameraRig.I?.SnapBehind();
            yield return Wait(settle);
        }

        IEnumerator LevelTour()
        {
            Game.Load(Game.LevelScene, null);
            yield return Wait(4f);
            yield return Shot("10_l1_spawn");
            if (CelebrationCam.I) { CelebrationCam.I.Begin(P.transform, 2.6f, 1.0f); yield return Wait(1.2f); yield return Shot("05_hero_closeup"); P.FaceTowards(P.transform.position + Vector3.right); yield return Wait(.8f); yield return Shot("06_hero_side"); CelebrationCam.I.End(); yield return Wait(1f); }
            yield return Hold(new Vector2(0, 1), 1.2f);
            yield return Shot("11_l1_run");
            (string, Vector3, float)[] spots =
            {
                ("12_cliff", new Vector3(-6, 4.5f, 40), 90),
                ("13_river", new Vector3(0, 4.6f, 44), 0),
                ("14_bank", new Vector3(0, 3, 79), 0),
                ("15_secret", new Vector3(-20, 0, 86), -90),
                ("16_shaft", new Vector3(16, 3, 101), 0),
                ("17_slopes", new Vector3(0, 3, 107), 0),
                ("18_hill", new Vector3(-6, 7.5f, 121), 30),
                ("19_floatisle", new Vector3(12, 14, 131.5f), 0),
                ("20_bridge", new Vector3(0, 7.5f, 128), 0),
                ("21_arena", new Vector3(0, 7.5f, 146.8f), 0),
            };
            foreach (var (n, pos, yaw) in spots) { yield return Warp(pos, yaw); yield return Shot(n); }
            // collect star 1: celebration
            yield return Warp(new Vector3(11, 9, 40), 90, .4f);
            yield return Run(Vector3.right, .5f); gi.touchMove = Vector2.zero;
            yield return Wait(1.2f);
            var pr = P.GetComponentInChildren<SkinnedMeshRenderer>();
            Log($"celebration cam={Camera.main.transform.position:F1} fwd={Camera.main.transform.forward:F2} celcam={(CelebrationCam.I ? CelebrationCam.I.transform.position.ToString("F1") : "-")} hero={P.transform.position:F1} rendererOn={(pr ? pr.enabled : false)} invuln={P.Invulnerable}");
            yield return Shot("25_star_celebration");
            yield return Wait(3.5f);
            Log($"stars saved={Game.Save.stars.Count}");
            // boss intro
            yield return Warp(new Vector3(0, 7.5f, 152.2f), 0, .3f);
            yield return Hold(new Vector2(0, 1), .5f);
            yield return Wait(1f);
            yield return Shot("22_boss_intro");
            var boss = FindFirstObjectByType<DragonBoss>();
            int stomps = 0; float bt = 0; bool shotFight = false, shotDizzy = false;
            while (boss && boss.isActiveAndEnabled && bt < 90f && stomps < 6)
            {
                P.Heal(P.maxHealth);
                if (!shotFight && bt > 3f) { shotFight = true; yield return Shot("23_boss_fight"); }
                if (boss.Dizzy)
                {
                    if (!shotDizzy)
                    {
                        shotDizzy = true;
                        foreach (var r in boss.GetComponentsInChildren<Renderer>(true)) Log($"dragon renderer {r.name} enabled={r.enabled} active={r.gameObject.activeInHierarchy} visible={r.isVisible} bounds={r.bounds.center:F1}/{r.bounds.size:F1} scale={boss.transform.localScale}");
                        Log($"dragon pos={boss.transform.position:F1} player={P.transform.position:F1}");
                        yield return Shot("24_boss_dizzy");
                    }
                    P.Warp(boss.transform.position + Vector3.up * 2.6f);
                    stomps++;
                    for (int f = 0; f < 50; f++) { yield return null; P.Heal(P.maxHealth); }
                    Log($"boss stomp {stomps} hp={boss.Hp}");
                }
                bt += Time.deltaTime; yield return null;
            }
            Log($"boss fight time={bt:F1}s stomps={stomps} defeated={Game.Save.Flag("L1_boss")}");
            yield return Wait(3f);
            var s5 = FindObjectsByType<BigStar>().FirstOrDefault(b => b.id == "L1_S5");
            Log($"reward star active={(s5 && s5.gameObject.activeInHierarchy)}");
            if (s5) { yield return Warp(s5.transform.position + Vector3.back * 2.5f, 0, .2f); yield return Run(Vector3.forward, .5f); gi.touchMove = Vector2.zero; yield return Wait(1.5f); yield return Shot("26_boss_star"); yield return Wait(3f); }
            Log($"stars={Game.Save.stars.Count}");
        }

        Vector2 In(Vector3 worldDir)
        {
            var cam = Camera.main.transform;
            Vector3 f = cam.forward; f.y = 0; f.Normalize(); Vector3 r = cam.right; r.y = 0; r.Normalize();
            worldDir.y = 0; if (worldDir.sqrMagnitude > 1) worldDir.Normalize();
            return new Vector2(Vector3.Dot(worldDir, r), Vector3.Dot(worldDir, f));
        }

        IEnumerator Run(Vector3 dir, float sec) { float t = 0; while (t < sec) { gi.touchMove = In(dir); t += Time.deltaTime; yield return null; } }

        /// Presses jump (optionally holding crouch first) while running along dir; returns when landed.
        IEnumerator JumpOnce(string label, Vector3 dir, bool crouch = false, bool action = false, string shot = null)
        {
            float y0 = P.transform.position.y; Vector3 p0 = P.transform.position; float top = y0;
            if (crouch) { gi.touchCrouch = true; gi.touchCrouchHeld = true; gi.touchMove = In(dir); yield return null; yield return null; }
            gi.touchJump = true; gi.touchJumpHeld = true;
            bool left = false; string kinds = "";
            for (int f = 0; f < 300; f++)
            {
                gi.touchMove = In(dir); gi.touchJumpHeld = true;
                if (f == 3) gi.touchCrouchHeld = false;
                if (action && f == 8) gi.touchAction = true;
                yield return null;
                top = Mathf.Max(top, P.transform.position.y);
                if (P.State == PState.Air && !kinds.Contains(P.Air.ToString())) kinds += P.Air + " ";
                if (P.State != PState.Ground) left = true;
                if (shot != null && f == 14) yield return Shot(shot);
                if (left && f > 4 && (P.State == PState.Ground || P.State == PState.Crouch || P.State == PState.BellySlide || P.State == PState.Roll) && P.Grounded) break;
            }
            Vector3 d = P.transform.position - p0; d.y = 0;
            Log($"{label}: kinds=[{kinds.Trim()}] height={top - y0:F2} dist={d.magnitude:F2} end={P.State} speed={P.HSpeed:F1} from={p0:F1} to={P.transform.position:F1}");
        }

        IEnumerator MoveTests()
        {
            Game.Load(Game.LevelScene, null);
            yield return Wait(4f);
            Vector3 X = Vector3.right;
            foreach (var po in FindObjectsByType<Portal>()) po.gameObject.SetActive(false);
            var keepSlime = FindObjectsByType<SlimeEnemy>().OrderBy(e => e.transform.position.z).LastOrDefault();
            foreach (var e in FindObjectsByType<Enemy>()) if (e != keepSlime && !(e is DragonBoss)) e.gameObject.SetActive(false);
            // flat run speed
            yield return Warp(new Vector3(-12, 0, 1), 90, .6f);
            yield return Run(X, 1.6f);
            Log($"run hspeed={P.HSpeed:F2}");
            // single, double, triple jump combo
            yield return Warp(new Vector3(-13, 0, 1), 90, .6f);
            yield return Run(X, .7f);
            yield return JumpOnce("jump1", X);
            yield return JumpOnce("jump2", X);
            yield return JumpOnce("jump3", X, shot: "30_triple_jump");
            gi.touchMove = Vector2.zero; yield return Wait(.6f);
            // long jump
            yield return Warp(new Vector3(-13, 0, 1), 90, .5f);
            yield return Run(X, .7f);
            yield return JumpOnce("longjump", X, crouch: true, shot: "31_long_jump");
            gi.touchMove = Vector2.zero; yield return Wait(.6f);
            // backflip from standstill
            yield return Warp(new Vector3(0, 0, 1), 90, .6f);
            gi.touchCrouch = true; gi.touchCrouchHeld = true; yield return Wait(.15f);
            yield return JumpOnce("backflip", Vector3.zero, crouch: true, shot: "37_backflip");
            gi.touchCrouchHeld = false; yield return Wait(.5f);
            // side flip: run one way, reverse and jump during the skid
            yield return Warp(new Vector3(-12, 0, 1), 90, .5f);
            yield return Run(X, .9f);
            yield return Run(-X, .08f);
            Log($"skid state={P.State}");
            yield return JumpOnce("sideflip", -X);
            gi.touchMove = Vector2.zero; yield return Wait(.5f);
            // ground pound
            yield return Warp(new Vector3(0, 0, 1), 0, .5f);
            gi.touchJump = true; gi.touchJumpHeld = true; yield return Wait(.3f);
            gi.touchCrouch = true; gi.touchCrouchHeld = true; yield return Wait(.2f);
            Log($"pound state={P.State}");
            yield return Shot("32_pound");
            yield return Wait(.6f);
            Log($"pound landed state={P.State}");
            gi.touchCrouchHeld = false; gi.touchJumpHeld = false;
            yield return Wait(.6f);
            // dive and roll
            yield return Warp(new Vector3(-12, 0, 1), 90, .5f);
            yield return Run(X, .7f);
            yield return JumpOnce("dive", X, action: true, shot: "33_dive");
            gi.touchMove = Vector2.zero; yield return Wait(.8f);
            // wall jumps in the shaft: start between the walls, jump at wall A, then keep bouncing
            yield return Warp(new Vector3(16, 3, 104), 0, .5f);
            float wy = P.transform.position.y, maxY = wy; int walljumps = 0; Vector3 push = -X;
            gi.touchJump = true; gi.touchJumpHeld = true;
            for (int f = 0; f < 900 && walljumps < 7; f++)
            {
                if (P.State == PState.WallSlide && P.StateTime > .05f) { gi.touchJump = true; walljumps++; push = new Vector3(Mathf.Sign(P.WallNormal.x), 0, 0); }
                gi.touchMove = In(push); gi.touchJumpHeld = true;
                yield return null;
                maxY = Mathf.Max(maxY, P.transform.position.y);
                if (f == 150) yield return Shot("34_walljump");
            }
            gi.touchMove = Vector2.zero; gi.touchJumpHeld = false;
            Log($"walljumps={walljumps} climbed={maxY - wy:F2} state={P.State}");
            yield return Wait(1f);
            // ledge grab: jump at the cliff from B2 towards the pillar
            yield return Warp(new Vector3(0, 1.5f, 31.5f), 0, .5f);
            gi.touchJump = true; gi.touchJumpHeld = true;
            bool hung = false;
            for (int f = 0; f < 120; f++) { gi.touchMove = In(Vector3.forward); yield return null; if (P.State == PState.LedgeHang || P.State == PState.LedgeClimb) hung = true; if (f == 40) yield return Shot("36_ledge"); }
            Log($"ledge grabbed={hung} y={P.transform.position.y:F1} state={P.State}");
            gi.touchMove = Vector2.zero; gi.touchJumpHeld = false;
            yield return Wait(.5f);
            // steep slope: stand on the slide slope
            yield return Warp(new Vector3(5, 6.6f, 114.6f), 180, .05f);
            string seen = "";
            for (int f = 0; f < 50; f++) { yield return null; if (!seen.Contains(P.State.ToString())) seen += P.State + " "; }
            Log($"slope states=[{seen.Trim()}] y={P.transform.position.y:F1}");
            yield return Wait(1f);
            // swimming
            yield return Warp(new Vector3(0, -2, 60), 0, 1.2f);
            Log($"swim state={P.State} inWater={P.InWater}");
            yield return Shot("35_swim");
            // stomp a slime
            var slime = keepSlime;
            if (slime)
            {
                P.Warp(slime.transform.position + Vector3.up * 3.5f);
                for (int f = 0; f < 90; f++) { yield return null; }
                Log($"stomp: slime alive={(slime != null && slime.isActiveAndEnabled)} state={P.State}");
            }
        }
    }
}
