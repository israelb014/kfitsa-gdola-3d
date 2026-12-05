using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kfitsa3D.Side
{
    /// Automated play-through (run the Linux build with -autotest). For every world-1 level it plans a real route with
    /// the deterministic simulation (special coins, the magic flower and its star, the secret room, the gate), then
    /// plays that route live in the Level scene and checks the outcome. Also checks stomping and growing in the sim,
    /// logs the detected input devices and frame rates, and takes the screenshots for the visual comparison.
    public class SideAutoTest : MonoBehaviour
    {
        public static bool Active;
        static List<Pad> route; static int routeAt;
        public static Pad NextPad() => route != null && routeAt < route.Count ? route[routeAt++] : default;
        string dir; int fails; float fpsAcc; int fpsN; float fpsMin = 999; int skipMin;
        readonly List<string> report = new List<string>();

        public static void Create()
        {
            if (!Game.AutoTest) return;
            Active = true;
            var go = new GameObject("SideAutoTest"); DontDestroyOnLoad(go); go.AddComponent<SideAutoTest>();
        }

        static string Arg(string name, string def)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return def;
        }

        void Log(string s) { Debug.Log("AUTO " + s); report.Add(s); }
        void Fail(string s) { fails++; Log("FAIL " + s); }

        void Update()
        {
            float d = Time.unscaledDeltaTime;
            if (d > 0 && Time.frameCount > 30) { fpsAcc += d; fpsN++; if (skipMin > 0) skipMin--; else fpsMin = Mathf.Min(fpsMin, 1 / d); }
        }

        (float avg, float min) TakeFps() { var r = (fpsN > 0 ? fpsN / fpsAcc : 0, fpsMin); fpsAcc = 0; fpsN = 0; fpsMin = 999; return r; }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            skipMin = 4;     // writing the PNG stalls a frame or two: not a game hitch
            Log($"shot {name} scene={SceneManager.GetActiveScene().name}");
            yield return null;
        }

        IEnumerator WaitScene(string s) { while (SceneManager.GetActiveScene().name != s || Game.Busy) yield return null; yield return new WaitForSecondsRealtime(.6f); }

        IEnumerator Start()
        {
            dir = Arg("-shots", Path.Combine(Application.persistentDataPath, "shots"));
            Directory.CreateDirectory(dir);
            int q = int.Parse(Arg("-quality", "-1"));
            if (q >= 0) QualityManager.Apply(q);
            string only = Arg("-levels", "all");
            Game.Save.ResetProgress(); Game.Save.Write();
            // the window opens on the real desktop: stray clicks and keys must not steer the test
            var es = UnityEngine.EventSystems.EventSystem.current; if (es) es.gameObject.SetActive(false);
            yield return new WaitForSecondsRealtime(2.5f);
            var pads = string.Join(", ", UnityEngine.InputSystem.Gamepad.all.Select(g => g.displayName + (g is UnityEngine.InputSystem.DualShock.DualShockGamepad ? " (DualSense/DualShock)" : g is UnityEngine.InputSystem.XInput.XInputController ? " (Xbox)" : "")));
            Log($"INPUT device={GameInput.I.Kind} keyboard={UnityEngine.InputSystem.Keyboard.current != null} pads=[{pads}]");
            Log($"quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} screen={Screen.width}x{Screen.height}");
            yield return Shot("00_title");
            var th = GameObject.Find("TitleHero");
            if (th) foreach (var r in th.GetComponentsInChildren<Renderer>(true))
                Log($"TITLEHERO {r.name} en={r.enabled} active={r.gameObject.activeInHierarchy} vis={r.isVisible} b={r.bounds.center}/{r.bounds.size} layer={r.gameObject.layer} mat={(r.sharedMaterial ? r.sharedMaterial.name + "/" + r.sharedMaterial.shader.name + "/" + r.sharedMaterial.renderQueue : "none")}");
            else Log("TITLEHERO missing");
            var tf = TakeFps(); Log($"PERF title fps={tf.avg:F0}");

            SimChecks();

            Game.Load(Game.MapScene);
            yield return WaitScene(Game.MapScene);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot("01_map");

            if (only == "none") { Log("DONE title/map only"); Application.Quit(0); yield break; }
            for (int i = 0; i < SideGame.Levels.Length; i++)
            {
                if (only != "all" && !only.Split(',').Contains((i + 1).ToString())) continue;
                yield return PlayLevel(i);
            }

            // the map again with stars over the cleared stops
            Game.Load(Game.MapScene);
            yield return WaitScene(Game.MapScene);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot("90_map_after");
            Log(fails == 0 ? "ALL PASS" : $"DONE with {fails} failures");
            File.WriteAllLines(Path.Combine(dir, "report.txt"), report);
            Application.Quit(fails == 0 ? 0 : 1);
        }

        // ---------------------------------------------------------------- simulation checks

        void SimChecks()
        {
            foreach (var d in SideGame.Levels)
            {
                var g = LevelGrid.Parse(SideGame.Text(d));
                // stomp: drop the hero onto the first slime
                int ei = g.Enemies.FindIndex(e => e.kind == 'e' || e.kind == 'n');
                if (ei >= 0)
                {
                    var w = new World(g);
                    var e = w.enemies[ei];
                    for (int t = 0; t < 240 && !e.grounded; t++) w.Step(default);
                    w.hero.x = e.x; w.hero.y = e.y + 2.2f; w.hero.vy = 0; w.hero.grounded = false;
                    bool stomp = false;
                    for (int t = 0; t < 120 && !stomp; t++) { w.Step(default); stomp = w.events.Any(v => v.type == Ev.Stomp); w.events.Clear(); }
                    if (stomp) Log($"sim {d.file} stomp ok"); else Fail($"sim {d.file} stomp");
                }
                // grow: jump into the first grow block from below, then walk into the pickup
                int bi = g.Blocks.FindIndex(b => b.kind == BlockKind.Grow);
                if (bi >= 0)
                {
                    var w = new World(g); var (c, r, _) = g.Blocks[bi];
                    w.hero.x = c + .5f; w.hero.y = r - 3; w.hero.vx = 0;
                    for (int t = 0; t < 60; t++) w.Step(default);
                    w.hero.x = c + .5f; w.hero.y = Mathf.Max(w.hero.y, r - 3f);
                    bool grew = false, bumped = false;
                    for (int t = 0; t < 900 && !grew; t++)
                    {
                        var p = new Pad { jumpPressed = t == 2, jumpHeld = t < 40 };
                        if (bumped && w.pickups.Count > 0) { var k = w.pickups[0]; p.x = (sbyte)(k.x > w.hero.x + .2f ? 1 : k.x < w.hero.x - .2f ? -1 : 0); if (k.y > w.hero.y + .5f && w.hero.grounded && t % 30 == 0) p.jumpPressed = true; p.jumpHeld = true; }
                        w.Step(p);
                        foreach (var v in w.events) { if (v.type == Ev.PickupOut) bumped = true; if (v.type == Ev.PowerUp) grew = true; }
                        w.events.Clear();
                    }
                    if (grew && w.hero.big) Log($"sim {d.file} grow ok"); else Fail($"sim {d.file} grow (bumped={bumped})");
                }
            }
        }

        // ---------------------------------------------------------------- planning

        // ---------------------------------------------------------------- live play

        IEnumerator PlayLevel(int i)
        {
            var d = SideGame.Levels[i];
            var g = LevelGrid.Parse(SideGame.Text(d));
            Log($"level {d.file}: planning");
            var task = Task.Run(() => Planner.Plan(g));
            while (!task.IsCompleted) yield return null;
            if (task.IsFaulted) { Fail($"{d.file} planner crashed: {task.Exception}"); yield break; }
            var (pads, plog, ok) = task.Result;
            foreach (var l in plog) Log($"  {d.file} plan {l}");
            if (!ok) Fail($"{d.file} plan incomplete");
            route = null; routeAt = 0;

            SideGame.Current = i;
            var old = LevelRunner.I;     // level -> level reloads the same scene: wait for the new runner, not the old one
            Game.Load(Game.LevelScene);
            yield return WaitScene(Game.LevelScene);
            var run = LevelRunner.I;
            while (!run || run == old || run.world == null) { yield return null; run = LevelRunner.I; }
            route = pads; routeAt = 0;
            run.BotPad = NextPad;
            TakeFps(); skipMin = 10;   // the first frames after loading
            float t0 = Time.time; bool magicShot = false, midShot = false, magicSeen = false;
            float limit = pads.Count * Tune.Dt * 1.6f + 25;
            while (run.world.phase != Phase.Won && Time.time - t0 < limit)
            {
                if (run.world.magicOn) magicSeen = true;
                if (!midShot && routeAt > pads.Count * .3f && !run.world.magicOn) { midShot = true; yield return Shot($"{10 + i * 10}_{d.file}_play"); }
                if (!magicShot && run.world.magicOn && (run.world.magicT < Tune.MagicSeconds - 1.4f || run.world.magicStarTaken)) { magicShot = true; yield return Shot($"{11 + i * 10}_{d.file}_magic"); }
                if (run.world.phase == Phase.Dead) { Fail($"{d.file} hero died live at x={run.world.hero.x:F1} y={run.world.hero.y:F1} tick={routeAt}"); break; }
                yield return null;
            }
            var w = run.world;
            var fps = TakeFps();
            Log($"PERF {d.file} fps avg={fps.avg:F0} min={fps.min:F0}");
            bool won = w.phase == Phase.Won;
            int specials = w.specialTaken.Count(x => x);
            Log($"{d.file} result won={won} specials={specials}/{g.Specials.Count} magic={magicSeen} magicStar={w.magicStarTaken} room={w.roomFound} coins={w.coins} score={w.score} deaths={run.Deaths} ticks={routeAt}/{pads.Count}");
            if (!won) Fail($"{d.file} did not reach the gate");
            if (g.HasFlower && !w.magicStarTaken) Fail($"{d.file} magic star not taken");
            if (specials < g.Specials.Count) Log($"WARN {d.file} specials {specials}/{g.Specials.Count}");
            if (g.HasDoor && !w.roomFound) Log($"WARN {d.file} secret room not reached");
            if (won)
            {
                yield return new WaitForSecondsRealtime(3f);
                yield return Shot($"{12 + i * 10}_{d.file}_clear");
                yield return new WaitForSecondsRealtime(1.5f);
            }
            route = null;
        }
    }
}
