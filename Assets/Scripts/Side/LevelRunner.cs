using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Kfitsa3D.Side
{
    /// Runs one level: builds the 3D play line from the level text, steps the World at 120 Hz from the buttons
    /// (or from the test bot's route), and turns simulation events into animation, sound and juice.
    public class LevelRunner : MonoBehaviour
    {
        public static LevelRunner I { get; private set; }
        public World world; public LevelGrid g; public LevelDef def;
        public HeroView heroV; public SideCamera cam; public Backdrop backdrop; public SideHud hud; public MagicDirector magic;
        Transform root, decor;
        readonly Dictionary<int, EnemyView> enemyViews = new Dictionary<int, EnemyView>();
        readonly Dictionary<int, GameObject> pickupViews = new Dictionary<int, GameObject>();
        public Transform[] blockViews; Transform[] crumbleViews; Transform[] coinViews; Transform[] specialViews; Transform[] springViews; Transform[] flagViews;
        public Transform flowerView, magicStarView; public List<Transform> pathViews = new List<Transform>();
        readonly List<(Transform t, Platform p)> platViews = new List<(Transform, Platform)>();
        float[] bumpT; float[] springT; float[] flagRaise;
        GameObject falseWalls; Bounds falseBounds;
        float acc, hitStop, deadT, wonT, coinStreakT; int coinStreak, stompChain; float stompChainT;
        bool prevDown, started;
        public bool Bot; public System.Func<Pad> BotPad;          // the autotest drives the hero through this
        public System.Action<Event> OnEvent;
        public bool Finished; public bool Reduced => Game.Save.settings.juice == 1;
        public int Deaths;

        void Awake() { I = this; }

        void Start()
        {
            def = SideGame.Def;
            g = LevelGrid.Parse(SideGame.Text(def));
            world = new World(g) { coins = Game.Save.coins, lives = Mathf.Max(1, Game.Save.lives) };
            // the test bot replays a route planned without enemies: enemies and pickups don't touch the hero then
            if (SideAutoTest.Active) { Bot = true; world.ghost = true; }
            root = new GameObject("Level").transform;
            BuildTerrain(); BuildThings(); BuildDecor();
            heroV = HeroView.Create(world.hero);
            cam = SideCamera.Create(this);
            backdrop = Backdrop.Create(cam);
            hud = SideHud.Create(this);
            magic = gameObject.AddComponent<MagicDirector>(); magic.Init(this);
            AudioManager.Music("level", 1f);
            hud.Banner(def.Code + "  " + def.name, 2.2f);
            Haptics.SetLightBar(new Color(.2f, .9f, .45f));
            Debug.Log($"LEVEL {def.file} built: {g.W}x{g.H}, {g.Blocks.Count} blocks, {g.Coins.Count} coins, {g.Enemies.Count} enemies, flower={g.HasFlower} path={g.MagicPath.Count}");
            started = true;
        }

        // ---------------- building ----------------

        void BuildTerrain()
        {
            var t = new GameObject("Terrain").transform; t.SetParent(root, false);
            Mat("Terrain"); Mat("Stone");
            void Group(char ch, string mat, Color top, Color deep, Color moss, bool lip, float zBack)
            {
                for (int c0 = 0; c0 < g.W; c0 += 32)
                {
                    var mesh = MeshKit.Terrain((c, r) => g.At(c, r) == ch, c0, Mathf.Min(g.W, c0 + 32), g.H, -.95f, zBack, top, deep, moss, lip, c0 + ch);
                    if (mesh.vertexCount == 0) continue;
                    var o = SideArt.MeshObject("Terrain_" + ch + c0, t, mesh, Mat(mat), Vector3.zero);
                    o.GetComponent<MeshRenderer>().sharedMaterials = new[] { Mat(mat), lip ? Mat("Moss") : Mat(mat) };
                    o.isStatic = true;
                }
            }
            // the textures carry the colour; vertex colours darken the earth with depth and vary the moss
            Group('#', "Terrain", new Color(1f, .97f, .94f), new Color(.6f, .55f, .52f), Color.white, true, 2.8f);
            Group('g', "Stone", Color.white, new Color(.78f, .78f, .82f), Color.white, false, 2.8f);
            Group('X', "Planks", Color.white, new Color(.85f, .82f, .8f), Color.white, false, 1.2f);
            // false walls look like ground but hide a secret: they turn see-through when the hero walks in
            var fw = new GameObject("FalseWalls"); fw.transform.SetParent(t, false); falseWalls = fw;
            bool any = false; falseBounds = new Bounds();
            for (int c0 = 0; c0 < g.W; c0 += 32)
            {
                var mesh = MeshKit.Terrain((c, r) => g.At(c, r) == 'Q', c0, Mathf.Min(g.W, c0 + 32), g.H, -.97f, 2.8f, new Color(1f, .97f, .94f), new Color(.6f, .55f, .52f), Color.white, true, 99);
                if (mesh.vertexCount == 0) continue;
                SideArt.MeshObject("Q" + c0, fw.transform, mesh, Mat("Terrain"), Vector3.zero).GetComponent<MeshRenderer>().sharedMaterials = new[] { Mat("Terrain"), Mat("Moss") };
                if (!any) falseBounds = mesh.bounds; else falseBounds.Encapsulate(mesh.bounds); any = true;
            }
        }

        static Material Mat(string n) => SideArt.Mat(n);

        void BuildThings()
        {
            var t = new GameObject("Things").transform; t.SetParent(root, false);
            var box = MeshKit.RoundedBox(.11f, 4);
            blockViews = new Transform[g.Blocks.Count]; bumpT = new float[g.Blocks.Count];
            for (int i = 0; i < g.Blocks.Count; i++)
            {
                var (c, r, kind) = g.Blocks[i];
                string m = kind == BlockKind.Brick ? "Brick" : kind == BlockKind.Grow ? "GrowBlock" : kind == BlockKind.Shield ? "ShieldBlock" : "Question";
                var o = SideArt.MeshObject("Block" + i, t, box, Mat(m), new Vector3(c + .5f, r + .5f, 0));
                o.transform.localScale = Vector3.one * .98f;
                if (kind == BlockKind.HiddenCoin || kind == BlockKind.HiddenLife) o.GetComponent<MeshRenderer>().enabled = false;
                blockViews[i] = o.transform;
            }
            crumbleViews = new Transform[g.Crumbles.Count];
            for (int i = 0; i < g.Crumbles.Count; i++)
            {
                var (c, r) = g.Crumbles[i];
                crumbleViews[i] = SideArt.MeshObject("Crumble" + i, t, box, Mat("Crumble"), new Vector3(c + .5f, r + .5f, 0)).transform;
                crumbleViews[i].localScale = new Vector3(.98f, .98f, 1.6f);
            }
            coinViews = new Transform[g.Coins.Count];
            for (int i = 0; i < g.Coins.Count; i++) coinViews[i] = SideArt.Spawn("Coin", t, g.Coins[i]).transform;
            specialViews = new Transform[g.Specials.Count];
            for (int i = 0; i < g.Specials.Count; i++)
            {
                specialViews[i] = SideArt.Spawn("SpecialCoin", t, g.Specials[i]).transform;
                if (SideGame.HasSpecial(SideGame.Current, i)) SetGhost(specialViews[i].gameObject);
            }
            springViews = new Transform[g.Springs.Count]; springT = new float[g.Springs.Count];
            for (int i = 0; i < g.Springs.Count; i++) springViews[i] = SideArt.Spawn("Spring", t, new Vector3(g.Springs[i].c + .5f, g.Springs[i].r, 0)).transform;
            flagViews = new Transform[g.Flags.Count]; flagRaise = new float[g.Flags.Count];
            for (int i = 0; i < g.Flags.Count; i++) flagViews[i] = SideArt.Spawn("Checkpoint", t, new Vector3(g.Flags[i].x, g.Flags[i].y, .55f)).transform;
            SideArt.Spawn("Goal", t, new Vector3(g.GateX, g.GateY, .2f));
            if (g.HasDoor) SideArt.Spawn("Door", t, new Vector3(g.Door.x, g.Door.y, .7f));
            if (g.HasRoomDoor) SideArt.Spawn("Door", t, new Vector3(g.RoomDoor.x, g.RoomDoor.y, .7f));
            foreach (var p in world.platforms)
            {
                if (p.magic) continue;
                var o = SideArt.MeshObject("Platform", t, MeshKit.Slab(p.halfW * 2, .55f, 2.2f), Mat("PlatformTop"), new Vector3(p.x, p.y - .275f, .3f));
                platViews.Add((o.transform, p));
            }
            if (g.HasFlower)
            {
                flowerView = SideArt.Spawn("MagicFlower", t, new Vector3(g.Flower.x, g.Flower.y, 0)).transform;
                magicStarView = SideArt.Spawn("BigStar", t, new Vector3(g.MagicStar.x, g.MagicStar.y, 0)).transform;
                magicStarView.gameObject.SetActive(false);
                foreach (var p in world.platforms)
                {
                    if (!p.magic) continue;
                    var o = SideArt.MeshObject("MagicPath", t, MeshKit.Slab(p.halfW * 2, .35f, 1.6f), Mat("MagicPath"), new Vector3(p.x, p.y - .175f, 0), false);
                    o.SetActive(false); pathViews.Add(o.transform);
                }
            }
        }

        static void SetGhost(GameObject o)
        {
            var m = Mat("SpecialGhost");
            if (m) foreach (var r in o.GetComponentsInChildren<Renderer>()) r.sharedMaterial = m;
        }

        void BuildDecor()
        {
            decor = new GameObject("Decor").transform; decor.SetParent(root, false);
            var rnd = new System.Random(def.file.GetHashCode());
            float R() => (float)rnd.NextDouble();
            bool Busy(int c, int r) => g.At(c, r) != ' ' || g.IndexAt(c, r) >= 0;
            bool low = QualitySettings.GetQualityLevel() == 0;      // phones: half the small decoration
            foreach (var (c, r, ch) in g.Decor)
            {
                if (ch == ',') SideArt.Spawn(SideArt.Grass[c % 3], decor, new Vector3(c + .5f, r, .1f), .8f, R() * 360);
                else if (ch == '%') SideArt.Spawn("Bush_Common_Flowers", decor, new Vector3(c + .5f, r, .9f), .9f, R() * 360);
                else if (ch == '>') SideArt.Spawn("Sign", decor, new Vector3(c + .5f, r, .8f), 1.1f, 0);
            }
            for (int c = 0; c < g.W; c++)
                for (int r = 0; r < g.H - 1; r++)
                {
                    if (g.At(c, r) != '#' || g.At(c, r + 1) == '#' || g.At(c, r + 1) == 'Q') continue;
                    float top = r + 1;
                    // grass and flowers behind the play line, a few tufts on the front lip
                    for (int k = 0; k < (low ? 1 : 2); k++) SideArt.Spawn(SideArt.Grass[rnd.Next(SideArt.Grass.Length)], decor, new Vector3(c + R(), top, .5f + R() * 2f), .45f + R() * .45f, R() * 360);
                    if (R() < .28f) SideArt.Spawn(SideArt.Flowers[rnd.Next(SideArt.Flowers.Length)], decor, new Vector3(c + R(), top, .9f + R() * 1.4f), .55f + R() * .3f, R() * 360);
                    if (!low && R() < .22f && !Busy(c, r + 1)) SideArt.Spawn(SideArt.Grass[rnd.Next(2)], decor, new Vector3(c + R(), top - .02f, -.72f), .3f + R() * .15f, R() * 360);
                    if (R() < .09f) SideArt.Spawn(SideArt.Bushes[rnd.Next(SideArt.Bushes.Length)], decor, new Vector3(c + R(), top, 2.1f + R() * .6f), .45f + R() * .3f, R() * 360);
                    if (R() < .05f) SideArt.Spawn(SideArt.Rocks[rnd.Next(SideArt.Rocks.Length)], decor, new Vector3(c + R(), top, 1.2f + R()), .5f + R() * .5f, R() * 360);
                    if (R() < .05f && r < 4 && !g.InRoom(c)) SideArt.Spawn(SideArt.Trees[rnd.Next(SideArt.Trees.Length)], decor, new Vector3(c + R(), top - .2f, 6f + R() * 3f), .85f + R() * .5f, R() * 360);
                }
            foreach (Transform ch in decor) ch.gameObject.isStatic = true;
            StaticBatchingUtility.Combine(decor.gameObject);
        }

        // ---------------- the loop ----------------

        Pad ReadPad()
        {
            var gi = GameInput.I; var m = gi.Move;
            bool down = m.y < -.55f || gi.CrouchHeld;
            var p = new Pad
            {
                x = (sbyte)(m.x > .3f ? 1 : m.x < -.3f ? -1 : 0),
                run = gi.ActionHeld || (gi.TouchDriven && Mathf.Abs(m.x) > .8f),      // on touch: past 80% of the stick runs
                up = m.y > .55f, down = down, downPressed = down && !prevDown,
                jumpPressed = gi.JumpDown, jumpHeld = gi.JumpHeld,
            };
            prevDown = down;
            return p;
        }

        void Update()
        {
            if (!started) return;
            float dt = Mathf.Min(Time.deltaTime, .05f);
            if (Game.Paused) return;
            if (hitStop > 0) { hitStop -= dt; heroV.Freeze(true); return; }
            heroV.Freeze(false);
            if (Bot && BotPad == null) { UpdateViews(dt); return; }
            var pad = Bot ? default : ReadPad();
            bool first = true;
            acc += dt;
            while (acc >= Tune.Dt)
            {
                acc -= Tune.Dt;
                var p = Bot ? BotPad() : pad;
                if (!Bot && !first) { p.jumpPressed = false; p.downPressed = false; }
                first = false;
                world.jumpHeldNow = p.jumpHeld;
                world.Step(p);
                foreach (var e in world.events) Handle(e);
                world.events.Clear();
                if (hitStop > 0) { acc = 0; break; }
            }
            Phases(dt);
            UpdateViews(dt);
        }

        void Phases(float dt)
        {
            if (world.phase == Phase.Dead)
            {
                deadT += dt;
                if (deadT > 2.4f && !Finished)
                {
                    deadT = 0; world.lives--; Deaths++;
                    if (world.lives <= 0) { StartCoroutine(GameOver()); Finished = true; return; }
                    StartCoroutine(RespawnRoutine());
                }
            }
            if (world.phase == Phase.Won && !Finished) { Finished = true; StartCoroutine(WinRoutine()); }
        }

        IEnumerator RespawnRoutine()
        {
            Finished = true;
            yield return UIRoot.I.Fade(1, .3f);
            world.Respawn(); SyncEnemies(); cam.Snap();
            foreach (var kv in pickupViews) Destroy(kv.Value); pickupViews.Clear();
            magic.ForceEnd();
            AudioManager.Music("level", .5f);
            AudioManager.Play("respawn", .7f);
            Finished = false;
            yield return UIRoot.I.Fade(0, .35f);
        }

        IEnumerator GameOver()
        {
            AudioManager.Music("", .5f);
            hud.Banner("המשחק נגמר", 2.5f);
            yield return new WaitForSeconds(2.6f);
            Game.Save.lives = 5; Game.Save.coins = 0; Game.Save.Write();
            Game.Load("Map");
        }

        IEnumerator WinRoutine()
        {
            var h = world.hero;
            AudioManager.Music("", .3f);
            AudioManager.Jingle("jingle_clear");
            int heightBonus = Mathf.Clamp(Mathf.RoundToInt((h.y - g.GateY) / 1.5f), 0, 5) * 1000 + 500;
            world.score += heightBonus;
            hud.Popup(new Vector3(g.GateX, h.y + 1.5f, 0), "+" + heightBonus, true);
            Fx(FX.StarBurst, new Vector3(g.GateX, h.y + 1, 0));
            // slide down the pole
            float y0 = h.y; float t = 0;
            heroV.Pole(true);
            while (t < 1) { t += Time.deltaTime / Mathf.Max(.25f, (y0 - g.GateY) / 9f); h.y = Mathf.Lerp(y0, g.GateY, t); h.x = g.GateX - .35f; UpdateViews(Time.deltaTime); yield return null; }
            heroV.Pole(false);
            // hop off and walk on
            t = 0;
            while (t < 1.1f) { t += Time.deltaTime; h.x += 3.2f * Time.deltaTime; h.facing = 1; h.vx = 3.2f; h.grounded = true; UpdateViews(Time.deltaTime); yield return null; }
            h.vx = 0; heroV.Win();
            FX.Confetti(new Vector3(h.x, h.y + 2, -.3f));
            SaveProgress(true);
            hud.Results(world, g, def);
            float wait = 0; while (wait < 3.6f) { wait += Time.deltaTime; UpdateViews(Time.deltaTime); yield return null; }
            if (!Bot) Game.Load("Map");
        }

        /// Writes what the level gave: coins and lives always; on a finish, the clear, the special coins and the magic star.
        public void SaveProgress(bool cleared)
        {
            var s = Game.Save;
            s.coins = world.coins; s.lives = Mathf.Max(1, world.lives);
            for (int i = 0; i < world.specialTaken.Length; i++) if (world.specialTaken[i] && cleared) { var id = def.file + ":s" + i; if (!s.stars.Contains(id)) s.stars.Add(id); }
            if (world.magicStarTaken) { var id = def.file + ":magic"; if (!s.stars.Contains(id)) s.stars.Add(id); }
            if (world.roomFound) s.SetFlag(def.file + ":room");
            if (cleared && !s.cleared.Contains(def.file)) s.cleared.Add(def.file);
            s.Write();
        }

        public void Quit() { SaveProgress(false); Game.Load("Map"); }

        // ---------------- events -> feel ----------------

        float Juice(float full) => Reduced ? full * .3f : full;
        void Stop(float s) { if (!Reduced) hitStop = Mathf.Max(hitStop, s); }
        void Fx(System.Action<Vector3> f, Vector3 p) { f(p); }
        void Fx(System.Action<Vector3> f, float x, float y) { f(new Vector3(x, y, -.2f)); }
        Vector3 P(Event e, float dy = 0) => new Vector3(e.x, e.y + dy, -.2f);

        void Handle(Event e)
        {
            OnEvent?.Invoke(e);
            var h = world.hero;
            switch (e.type)
            {
                case Ev.Jump: AudioManager.Play("jump_1", .7f, e.a == 1 ? .9f : 1.05f); heroV.Stretch(); FX.Dust(P(e), Reduced ? 3 : 6); break;
                case Ev.Land:
                    heroV.Squash(Mathf.Clamp01((e.a - 6) / 14f));
                    FX.Dust(P(e), Reduced ? 3 : Mathf.Clamp(e.a / 2, 4, 12));
                    AudioManager.Play(e.a > 14 ? "land_hard" : "land_soft", .6f);
                    break;
                case Ev.Skid: AudioManager.Play("skid", .55f); FX.Dust(P(e), 5); break;
                case Ev.WallSlide: AudioManager.Play("wall_slide", .25f); break;
                case Ev.WallJump: AudioManager.Play("wall_jump", .7f); FX.Sparks(P(e), new Color(1, .95f, .7f), Reduced ? 4 : 10); FX.Dust(P(e), 5); heroV.Stretch(); break;
                case Ev.PoundStart: AudioManager.Play("ground_pound_spin", .7f); heroV.Spin(); break;
                case Ev.Pound:
                    AudioManager.Play("ground_pound_land", .9f); FX.DustBig(P(e)); FX.Ring(P(e), 3, Color.white);
                    cam.Shake(Juice(.32f)); Stop(.06f); heroV.Squash(1); Haptics.Pulse(.6f, .9f, .18f);
                    break;
                case Ev.Bump:
                    if (e.a >= 0) { bumpT[e.a] = .18f; if (world.blockState[e.a] == 1) { var mr = blockViews[e.a].GetComponent<MeshRenderer>(); mr.enabled = true; mr.sharedMaterial = Mat("Used"); } }
                    AudioManager.Play("punch", .45f, 1.3f); cam.Shake(Juice(.08f));
                    break;
                case Ev.BrickBreak:
                    blockViews[e.a].gameObject.SetActive(false);
                    Debris(new Vector3(e.x, e.y, 0), Mat("Brick"));
                    AudioManager.Play("breakable_crate", .8f); cam.Shake(Juice(.15f)); Stop(.05f); Haptics.Pulse(.4f, .6f, .1f);
                    hud.Popup(P(e, .6f), "50");
                    break;
                case Ev.CoinBlock:
                    if (e.a >= 0) bumpT[e.a] = .18f;
                    if (e.a >= 0) blockViews[e.a].GetComponent<MeshRenderer>().enabled = true;
                    if (e.a >= 0) blockViews[e.a].GetComponent<MeshRenderer>().sharedMaterial = Mat("Used");
                    StartCoroutine(CoinPop(new Vector3(e.x, e.y, 0)));
                    AudioManager.Play("coin", .7f); hud.Popup(P(e, 1.6f), "100");
                    break;
                case Ev.Coin:
                    coinViews[e.a].gameObject.SetActive(false);
                    coinStreak = Time.time - coinStreakT < .45f ? Mathf.Min(coinStreak + 1, 12) : 0; coinStreakT = Time.time;
                    AudioManager.Play("coin", .55f, Mathf.Pow(2, coinStreak / 12f));
                    FX.CoinSparkle(P(e));
                    hud.CoinPulse();
                    break;
                case Ev.Special:
                    specialViews[e.a].gameObject.SetActive(false);
                    AudioManager.Play("star_collect", 1f); FX.StarBurst(P(e)); Stop(.08f);
                    hud.SpecialGot(e.a); hud.Popup(P(e, .8f), "1000", true);
                    Haptics.Pulse(.3f, .5f, .2f);
                    break;
                case Ev.Stomp:
                    stompChain = Time.time - stompChainT < 1.2f ? stompChain + 1 : 0; stompChainT = Time.time;
                    AudioManager.Play("stomp", .8f, 1 + stompChain * .08f); FX.Poof(P(e), new Color(1, .95f, .8f));
                    cam.Shake(Juice(.14f)); Stop(.05f); heroV.Stretch(); Haptics.Pulse(.35f, .5f, .08f);
                    hud.Popup(P(e, .8f), stompChain < 5 ? (200 * (1 << stompChain)).ToString() : "1UP");
                    break;
                case Ev.Kick: AudioManager.Play("punch", .7f); FX.Sparks(P(e), Color.white, 6); break;
                case Ev.EnemyFly: AudioManager.Play("enemy_die", .7f); FX.Sparks(P(e), new Color(1, .9f, .5f), 8); hud.Popup(P(e, .6f), "200"); break;
                case Ev.Hurt: AudioManager.Play("hurt", .9f); cam.Shake(Juice(.22f)); Stop(.08f); heroV.Hurt(); Haptics.Pulse(.7f, .7f, .25f); break;
                case Ev.ShieldPop: AudioManager.Play("splash", .7f, 1.4f); FX.Sparks(P(e), new Color(.6f, .95f, 1), 14); cam.Shake(Juice(.12f)); break;
                case Ev.Die:
                    AudioManager.Music("", .2f); AudioManager.Play("death", .9f); AudioManager.Jingle("jingle_death");
                    heroV.Die(); cam.Shake(Juice(.25f)); Stop(.12f); Haptics.Pulse(.8f, .8f, .4f); deadT = 0;
                    break;
                case Ev.Spring: springT[e.a] = .25f; AudioManager.Play("bounce_pad", .8f); heroV.Stretch(); FX.Dust(P(e), 6); break;
                case Ev.PickupOut: AudioManager.Play("star_appear", .45f, 1.3f); break;
                case Ev.PowerUp: AudioManager.Play("heart", .9f, .9f); heroV.Grow(); FX.Twinkle(new Vector3(h.x, h.y + 1, -.3f), new Color(.6f, .9f, 1), 20); Stop(.1f); break;
                case Ev.Shield: AudioManager.Play("coin_blue", .9f); FX.Twinkle(new Vector3(h.x, h.y + .7f, -.3f), new Color(.6f, 1, 1), 16); break;
                case Ev.LifeUp: AudioManager.Play("heart", 1f); hud.Popup(new Vector3(h.x, h.Top + .6f, -.3f), "1UP", true); break;
                case Ev.CrumbleShake: AudioManager.Play("step_stone_1", .4f, .8f); break;
                case Ev.CrumbleFall: Debris(new Vector3(e.x, e.y, 0), Mat("Crumble")); AudioManager.Play("breakable_crate", .5f, .8f); break;
                case Ev.Checkpoint: flagRaise[e.a] = .01f; AudioManager.Play("checkpoint", .9f); FX.Twinkle(P(e, 2), new Color(.6f, 1, .6f), 16); break;
                case Ev.Door: AudioManager.Play("door_open", .8f); cam.Snap(); break;
                case Ev.Secret: AudioManager.Play("secret", .9f); if (e.a == -1) hud.Toast("מצאת חדר סודי!"); break;
                case Ev.Magic: magic.Begin(); break;
                case Ev.MagicStar: magic.StarTaken(); break;
                case Ev.MagicEnd: magic.End(); break;
            }
        }

        IEnumerator CoinPop(Vector3 at)
        {
            var c = SideArt.Spawn("Coin", root, at + Vector3.up * .5f);
            float t = 0, vy = 13;
            Vector3 p = c.transform.position;
            while (t < .55f)
            {
                t += Time.deltaTime; vy -= 38 * Time.deltaTime; p.y += vy * Time.deltaTime;
                c.transform.position = p; c.transform.rotation = Quaternion.Euler(0, t * 1600, 0);
                yield return null;
            }
            FX.CoinSparkle(p);
            Destroy(c);
        }

        void Debris(Vector3 at, Material m)
        {
            int n = Reduced ? 3 : 6;
            for (int i = 0; i < n; i++)
            {
                var o = SideArt.MeshObject("Debris", root, MeshKit.RoundedBox(.08f, 2), m, at, false);
                o.transform.localScale = Vector3.one * Random.Range(.25f, .4f);
                StartCoroutine(Fly(o.transform, new Vector3((i % 2 * 2 - 1) * Random.Range(2f, 4.5f), Random.Range(7f, 12f), Random.Range(-2f, 1f))));
            }
            FX.Dust(at, 6);
        }

        IEnumerator Fly(Transform o, Vector3 v)
        {
            float t = 0; var spin = Random.onUnitSphere * 720;
            while (t < 1.1f) { t += Time.deltaTime; v.y -= 34 * Time.deltaTime; o.position += v * Time.deltaTime; o.Rotate(spin * Time.deltaTime); yield return null; }
            Destroy(o.gameObject);
        }

        // ---------------- views ----------------

        void SyncEnemies()
        {
            var live = new HashSet<int>();
            foreach (var e in world.enemies)
            {
                live.Add(e.id);
                if (!enemyViews.ContainsKey(e.id)) enemyViews[e.id] = EnemyView.Create(e, root);
            }
            var gone = new List<int>();
            foreach (var kv in enemyViews) if (!live.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var id in gone) { if (enemyViews[id]) Destroy(enemyViews[id].gameObject); enemyViews.Remove(id); }
        }

        void UpdateViews(float dt)
        {
            float time = Time.time;
            SyncEnemies();
            foreach (var e in world.enemies) if (enemyViews.TryGetValue(e.id, out var v) && v) v.Sync(dt, Reduced);
            // pickups
            var seen = new HashSet<int>();
            foreach (var k in world.pickups)
            {
                seen.Add(k.id);
                if (!pickupViews.TryGetValue(k.id, out var o))
                    pickupViews[k.id] = o = SideArt.Spawn(k.type == "grow" ? "Gem" : k.type == "shield" ? "Bubble" : "Heart", root, new Vector3(k.x, k.y, 0));
                o.transform.position = new Vector3(k.x, k.y + .35f + Mathf.Sin(time * 4) * .05f, 0);
                o.transform.rotation = Quaternion.Euler(0, time * 120, 0);
            }
            var gone = new List<int>();
            foreach (var kv in pickupViews) if (!seen.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var id in gone) { Destroy(pickupViews[id]); pickupViews.Remove(id); }

            // blocks bounce when hit from below
            for (int i = 0; i < blockViews.Length; i++)
            {
                if (bumpT[i] <= 0 && !magic.On) continue;
                var (c, r, _) = g.Blocks[i];
                float lift = 0;
                if (bumpT[i] > 0) { bumpT[i] -= dt; float k = 1 - bumpT[i] / .18f; lift = Mathf.Sin(k * Mathf.PI) * .38f; }
                var tr = blockViews[i];
                tr.position = new Vector3(c + .5f, r + .5f + lift + magic.Float(i), 0);
                tr.localScale = Vector3.one * (.98f + lift * .25f);
                tr.rotation = magic.Swirl(i);
            }
            for (int i = 0; i < crumbleViews.Length; i++)
            {
                var (c, r) = g.Crumbles[i];
                bool down = world.crumbleDown[i];
                crumbleViews[i].gameObject.SetActive(!down);
                float shake = !down && world.crumbleT[i] > 0 ? Mathf.Sin(time * 70) * .05f : 0;
                crumbleViews[i].position = new Vector3(c + .5f + shake, r + .5f, 0);
            }
            float spin = time * 160;
            for (int i = 0; i < coinViews.Length; i++)
                if (coinViews[i].gameObject.activeSelf) { coinViews[i].rotation = Quaternion.Euler(0, spin + g.Coins[i].x * 9, 0); coinViews[i].position = new Vector3(g.Coins[i].x, g.Coins[i].y + magic.Float(i + 500) * .6f, 0); }
            for (int i = 0; i < specialViews.Length; i++)
                if (specialViews[i].gameObject.activeSelf) { specialViews[i].rotation = Quaternion.Euler(0, time * 90, 0); specialViews[i].position = new Vector3(g.Specials[i].x, g.Specials[i].y + Mathf.Sin(time * 2 + i) * .1f, 0); }
            for (int i = 0; i < springViews.Length; i++)
            {
                if (springT[i] > 0) springT[i] -= dt;
                float k = springT[i] > 0 ? Mathf.Sin((1 - springT[i] / .25f) * Mathf.PI * 2) * .35f : 0;
                springViews[i].localScale = new Vector3(1 - k * .3f, 1 + k, 1 - k * .3f);
            }
            for (int i = 0; i < flagViews.Length; i++)
                if (flagRaise[i] > 0 && flagRaise[i] < 1)
                {
                    flagRaise[i] = Mathf.Min(1, flagRaise[i] + dt * 2);
                    var cloth = flagViews[i].Find("Cloth");
                    if (cloth) cloth.localPosition = new Vector3(cloth.localPosition.x, Mathf.Lerp(.4f, 1.55f, flagRaise[i]), cloth.localPosition.z);
                    if (flagRaise[i] >= 1 && cloth) foreach (var r in cloth.GetComponentsInChildren<Renderer>()) r.sharedMaterial = Mat("FlagOn");
                }
            foreach (var (t, p) in platViews) t.position = new Vector3(p.x, p.y - .275f, .3f);
            if (flowerView && flowerView.gameObject.activeSelf)
            {
                flowerView.rotation = Quaternion.Euler(0, Mathf.Sin(time * 1.3f) * 25, Mathf.Sin(time * 2.1f) * 6);
                if (Random.value < dt * 3) FX.Twinkle(flowerView.position + Vector3.up * .6f, new Color(1, .6f, 1), 1);
            }
            if (falseWalls)
            {
                var h = world.hero;
                bool inside = falseBounds.size.x > 0 && falseBounds.Contains(new Vector3(h.x, h.y + .5f, 0)) && g.At(Mathf.FloorToInt(h.x), Mathf.FloorToInt(h.y + .5f)) == 'Q';
                if (inside && falseWalls.activeSelf) { falseWalls.SetActive(false); AudioManager.Play("secret", .6f); }
            }
            heroV.Sync(dt);
            cam.Follow(dt);
            backdrop.Follow();
            hud.Sync();
        }
    }
}
