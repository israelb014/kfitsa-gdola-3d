using System.Collections.Generic;
using UnityEngine;

namespace Kfitsa3D.Side
{
    public enum Ev
    {
        Jump, Land, Skid, WallSlide, WallJump, PoundStart, Pound, Bump, BrickBreak, CoinBlock, Coin, Special, Stomp, Kick,
        EnemyFly, Hurt, ShieldPop, Die, Spring, PickupOut, PowerUp, Shield, LifeUp, CrumbleShake, CrumbleFall, Checkpoint,
        Door, Gate, Magic, MagicStar, MagicEnd, Secret,
    }

    public struct Event { public Ev type; public float x, y; public int a; }

    public enum Phase { Play, Dead, Won }

    public class Enemy : Body
    {
        public char kind;               // e slime, n snail, y fly, j frog, p spike slime
        public bool awake, alive = true, flying;
        public int state;               // snail: 0 walking, 1 in shell, 2 sliding
        public float flat, safe, t, shellT, hop = .8f;
        public int dir = -1;
        float baseX, baseY;
        public int id;

        public void Init() { baseX = x; baseY = y + 2; if (kind == 'y') y = baseY; }

        public void Step(float dt, float heroX)
        {
            t += dt; safe = Mathf.Max(0, safe - dt);
            if (flying) { vy -= 40f * dt; x += vx * dt; y += vy * dt; return; }
            if (!alive) { flat -= dt; return; }
            switch (kind)
            {
                case 'y':
                    float nx = baseX + Mathf.Sin(t * .9f) * 3.5f;
                    dir = nx > x ? 1 : -1;
                    x = nx; y = baseY + Mathf.Sin(t * 2.2f) * .6f;
                    return;
                case 'j':
                    vy = Mathf.Max(vy - 40f * dt, -Tune.MaxFall);
                    if (grounded)
                    {
                        vx = 0; hop -= dt;
                        if (hop <= 0) { hop = 1.3f; dir = heroX < x ? -1 : 1; vx = dir * 4.2f; vy = 12.5f; }
                    }
                    if (MoveX(vx * dt)) { vx = -vx; dir = -dir; }
                    MoveY(vy * dt);
                    return;
            }
            float speed = Tune.EnemySpeed;
            if (kind == 'n')
            {
                if (state == 1) { speed = 0; shellT -= dt; if (shellT <= 0) state = 0; }
                else if (state == 2) speed = 9.5f;
                else speed = 1.3f;
            }
            vy = Mathf.Max(vy - Tune.EnemyGravity * dt, -Tune.MaxFall);
            if (speed > 0 && MoveX(dir * speed * dt)) dir = -dir;
            MoveY(vy * dt);
            if (grounded && state == 0 && (kind == 'n' || kind == 'p'))
            {
                int ahead = Mathf.FloorToInt(x + dir * (wdt / 2 + .1f));
                if (!w.Solid(ahead, Mathf.FloorToInt(y - .1f))) dir = -dir;
            }
        }
    }

    public class Pickup : Body
    {
        public string type;             // grow, shield, life
        public float rise = .45f, t; public int dir = 1; public bool taken; public int id;
        public void Step(float dt)
        {
            t += dt;
            if (rise > 0) { rise -= dt; y += dt / .45f; return; }
            if (type == "shield") { y += Mathf.Sin(t * 3) * .4f * dt; return; }
            vy = Mathf.Max(vy - 40f * dt, -14f);
            if (MoveX(dir * Tune.PickupSpeed * dt)) dir = -dir;
            MoveY(vy * dt);
        }
    }

    /// The whole level simulation, stepped at 120 Hz with one Pad per step. The map (LevelGrid) never changes; this
    /// class holds everything that does, small enough that the route search can copy it for every explored spot.
    public class World
    {
        public readonly LevelGrid g;
        public Hero hero;
        public float time;
        public Phase phase;
        public readonly List<Platform> platforms;
        public byte[] blockState;           // 0 normal, 1 used / revealed, 2 broken
        public float[] crumbleT; public bool[] crumbleDown;
        public bool[] coinTaken, specialTaken;
        public bool magicOn, magicDone, magicStarTaken; public float magicT;
        public int flagAt = -1, coins, score, lives = 5;
        public bool roomFound;
        public float doorWait, springWait;
        public bool ghost, god, search;     // ghost: enemies and pickups don't touch the hero (route replay); search: no events
        public readonly List<Enemy> enemies = new List<Enemy>();
        public readonly List<Pickup> pickups = new List<Pickup>();
        public readonly List<Event> events = new List<Event>();
        int nextId;

        public World(LevelGrid grid, bool big = false)
        {
            g = grid;
            platforms = new List<Platform>();
            foreach (var p in g.Platforms) platforms.Add(p.Clone());
            foreach (var p in g.MagicPath) platforms.Add(p.Clone());
            blockState = new byte[g.Blocks.Count];
            crumbleT = new float[g.Crumbles.Count]; crumbleDown = new bool[g.Crumbles.Count];
            coinTaken = new bool[g.Coins.Count]; specialTaken = new bool[g.Specials.Count];
            hero = new Hero { w = this, x = g.Start.x, y = g.Start.y };
            hero.SetBig(big);
            foreach (var (at, kind) in g.Enemies) AddEnemy(at, kind);
            foreach (var p in platforms) p.At(0);
        }

        World(World o)
        {
            g = o.g; time = o.time; phase = o.phase;
            platforms = new List<Platform>(o.platforms.Count);
            foreach (var p in o.platforms) platforms.Add(p.Clone());
            blockState = (byte[])o.blockState.Clone(); crumbleT = (float[])o.crumbleT.Clone(); crumbleDown = (bool[])o.crumbleDown.Clone();
            coinTaken = o.coinTaken; specialTaken = (bool[])o.specialTaken.Clone();
            magicOn = o.magicOn; magicDone = o.magicDone; magicStarTaken = o.magicStarTaken; magicT = o.magicT;
            flagAt = o.flagAt; doorWait = o.doorWait; springWait = o.springWait; roomFound = o.roomFound;
            ghost = true; search = true; god = true;
            hero = o.hero.Copy(this);
            if (o.hero.on != null) hero.on = platforms[o.platforms.IndexOf(o.hero.on)];
        }

        /// A copy for the route search: same map and clock, no enemies or pickups, no events.
        public World CloneForSearch() => new World(this);

        void AddEnemy(Vector2 at, char kind)
        {
            var e = new Enemy { w = this, kind = kind, x = at.x, y = at.y, wdt = .8f, h = kind == 'n' ? .7f : .75f, id = nextId++ };
            e.Init(); enemies.Add(e);
        }

        public void Emit(Ev t, float x, float y, int a = 0) { if (!search) events.Add(new Event { type = t, x = x, y = y, a = a }); }

        // ---- the map, with the state of blocks and crumbling ledges ----

        public bool Solid(int c, int r)
        {
            if (c < 0 || c >= g.W) return true;
            if (r < 0 || r >= g.H) return false;
            char ch = g.At(c, r);
            switch (ch)
            {
                case '#': case 'g': case 'X': return true;
                case '?': case '!': case '*': case '+': case 'b': return blockState[g.IndexAt(c, r)] != 2;
                case 'h': case 'H': return blockState[g.IndexAt(c, r)] == 1;
                case 'u': return !crumbleDown[g.IndexAt(c, r)];
                default: return false;
            }
        }

        public bool SolidFromBelow(int c, int r)
        {
            char ch = g.At(c, r);
            return Solid(c, r) || (ch == 'h' || ch == 'H') && r >= 0 && r < g.H;
        }

        // ---- one step ----

        public void Step(Pad p, float dt = Tune.Dt)
        {
            time += dt;
            for (int i = 0; i < platforms.Count; i++) platforms[i].At(time);
            var h = hero;
            if (phase == Phase.Play && h.grounded && h.on != null && (!h.on.magic || magicOn))
            {
                h.MoveX(h.on.dx);
                h.y += h.on.dy;
            }
            if (phase == Phase.Won) return;
            h.Step(dt, p);
            if (phase == Phase.Dead) return;

            doorWait -= dt; springWait -= dt;
            StepCrumbles(dt);
            Springs();
            Collect();
            Doors(p);
            Magic(dt);
            if (!search) { StepPickups(dt); StepEnemies(dt); }
            if (h.y < -3f) Die(false);
            if (h.Right >= g.GateX - .05f && h.Left <= g.GateX + .45f && h.y >= g.GateY - .5f && h.x < g.MainW && h.y < g.GateY + 11)
            {
                phase = Phase.Won; Emit(Ev.Gate, g.GateX, h.y, Mathf.RoundToInt((h.y - g.GateY) * 10));
            }
        }

        void StepCrumbles(float dt)
        {
            var h = hero;
            for (int i = 0; i < g.Crumbles.Count; i++)
            {
                var (c, r) = g.Crumbles[i];
                bool stood = h.grounded && h.on == null && Mathf.FloorToInt(h.y - .05f) == r && h.Left < c + 1 && h.Right > c;
                if (crumbleDown[i])
                {
                    crumbleT[i] -= dt;
                    bool clear = !(h.Left < c + 1 && h.Right > c && h.y < r + 1 && h.Top > r);
                    if (crumbleT[i] <= 0 && clear) { crumbleDown[i] = false; crumbleT[i] = 0; }
                }
                else if (crumbleT[i] > 0 || stood)
                {
                    if (crumbleT[i] == 0) Emit(Ev.CrumbleShake, c + .5f, r + .5f, i);
                    crumbleT[i] += dt;
                    if (crumbleT[i] >= Tune.CrumbleDelay) { crumbleDown[i] = true; crumbleT[i] = Tune.CrumbleBack; Emit(Ev.CrumbleFall, c + .5f, r + .5f, i); }
                }
            }
        }

        void Springs()
        {
            var h = hero;
            if (h.vy > 0 || springWait > 0) return;
            for (int i = 0; i < g.Springs.Count; i++)
            {
                var (c, r) = g.Springs[i];
                if (h.Right > c + .1f && h.Left < c + .9f && h.y <= r + .55f && h.y >= r - .2f)
                {
                    h.Launch(Tune.SpringSpeed); springWait = .15f;
                    Emit(Ev.Spring, c + .5f, r, i);
                    return;
                }
            }
        }

        void Collect()
        {
            var h = hero;
            if (!search)
                for (int i = 0; i < g.Coins.Count; i++)
                    if (!coinTaken[i] && h.Overlaps(g.Coins[i], .35f, .35f)) { coinTaken[i] = true; AddCoin(); Emit(Ev.Coin, g.Coins[i].x, g.Coins[i].y, i); }
            for (int i = 0; i < g.Specials.Count; i++)
                if (!specialTaken[i] && h.Overlaps(g.Specials[i], .45f, .45f)) { specialTaken[i] = true; score += 1000; Emit(Ev.Special, g.Specials[i].x, g.Specials[i].y, i); }
            for (int i = 0; i < g.Flags.Count; i++)
                if (i > flagAt && h.x >= g.Flags[i].x - .4f && Mathf.Abs(h.y - g.Flags[i].y) < 3.5f && !g.InRoom(h.x))
                {
                    // flags are met in order along the level; a later one may be passed while an earlier one is skipped
                    flagAt = i; Emit(Ev.Checkpoint, g.Flags[i].x, g.Flags[i].y, i);
                }
        }

        public void AddCoin()
        {
            coins++; score += 100;
            if (coins >= 100) { coins -= 100; lives++; Emit(Ev.LifeUp, hero.x, hero.Top); }
        }

        void Doors(Pad p)
        {
            var h = hero;
            if (!p.up || doorWait > 0 || !h.grounded) return;
            if (g.HasDoor && Mathf.Abs(h.x - g.Door.x) < .6f && Mathf.Abs(h.y - g.Door.y) < .3f && g.HasRoomDoor)
            {
                h.x = g.RoomDoor.x; h.y = g.RoomDoor.y; h.vx = 0; h.vy = 0; doorWait = .6f;
                if (!roomFound) { roomFound = true; Emit(Ev.Secret, h.x, h.y, -1); }
                Emit(Ev.Door, h.x, h.y, 1);
            }
            else if (g.HasRoomDoor && Mathf.Abs(h.x - g.RoomDoor.x) < .6f && Mathf.Abs(h.y - g.RoomDoor.y) < .3f && g.HasDoor)
            {
                h.x = g.Door.x; h.y = g.Door.y; h.vx = 0; h.vy = 0; doorWait = .6f;
                Emit(Ev.Door, h.x, h.y, 0);
            }
        }

        void Magic(float dt)
        {
            var h = hero;
            if (!g.HasFlower) return;
            if (!magicOn && !magicDone && h.Overlaps(g.Flower + new Vector2(0, .45f), .4f, .5f))
            {
                magicOn = true; magicT = Tune.MagicSeconds;
                Emit(Ev.Magic, g.Flower.x, g.Flower.y);
            }
            if (!magicOn) return;
            if (!magicStarTaken && h.Overlaps(g.MagicStar, .6f, .6f))
            {
                magicStarTaken = true; score += 5000;     // the magic runs its full time: the path must lead back to safe ground
                Emit(Ev.MagicStar, g.MagicStar.x, g.MagicStar.y);
            }
            magicT -= dt;
            if (magicT <= 0) { magicOn = false; magicDone = true; Emit(Ev.MagicEnd, h.x, h.y); }
        }

        // ---- blocks ----

        public void Bump(int c, int r)
        {
            if (!search)
                foreach (var e in enemies)
                    if (e.alive && e.grounded && Mathf.Abs(e.x - (c + .5f)) < .9f && Mathf.Abs(e.y - (r + 1)) < .1f) KillFlying(e, 1);
            int i = g.IndexAt(c, r);
            char ch = g.At(c, r);
            bool block = i >= 0 && ch != 'u';
            if (!block) { Emit(Ev.Bump, c + .5f, r, -1); return; }
            var kind = g.Blocks[i].kind;
            if (kind == BlockKind.Brick)
            {
                if (blockState[i] == 2) return;
                if (hero.big) { blockState[i] = 2; score += 50; Emit(Ev.BrickBreak, c + .5f, r + .5f, i); }
                else Emit(Ev.Bump, c + .5f, r, i);
                return;
            }
            if (blockState[i] != 0) { Emit(Ev.Bump, c + .5f, r, i); return; }
            blockState[i] = 1;
            Emit(Ev.Bump, c + .5f, r, i);
            if (kind == BlockKind.HiddenCoin || kind == BlockKind.HiddenLife) Emit(Ev.Secret, c + .5f, r + .5f, i);
            switch (kind)
            {
                case BlockKind.Grow: SpawnPickup("grow", c, r); break;
                case BlockKind.Shield: SpawnPickup("shield", c, r); break;
                case BlockKind.Life: case BlockKind.HiddenLife: SpawnPickup("life", c, r); break;
                default: if (!search) AddCoin(); Emit(Ev.CoinBlock, c + .5f, r + 1, i); break;
            }
        }

        void SpawnPickup(string type, int c, int r)
        {
            if (search) return;
            pickups.Add(new Pickup { w = this, type = type, x = c + .5f, y = r, wdt = .8f, h = .8f, id = nextId++, dir = hero.x <= c + .5f ? 1 : -1 });
            Emit(Ev.PickupOut, c + .5f, r + .5f);
        }

        public void PoundLanded(Hero h)
        {
            Emit(Ev.Pound, h.x, h.y, h.big ? 1 : 0);
            int row = Mathf.FloorToInt(h.y - .5f);
            for (int c = Mathf.FloorToInt(h.Left + .05f); c <= Mathf.FloorToInt(h.Right - .05f); c++)
            {
                int i = g.IndexAt(c, row);
                if (i < 0 || g.At(c, row) == 'u') continue;
                var kind = g.Blocks[i].kind;
                if (kind == BlockKind.Brick && blockState[i] != 2)
                {
                    blockState[i] = 2; score += 50; Emit(Ev.BrickBreak, c + .5f, row + .5f, i);
                    h.grounded = false; h.vy = 0;          // keep falling through the broken brick
                }
                else if (blockState[i] == 0 && kind != BlockKind.HiddenCoin && kind != BlockKind.HiddenLife)
                {
                    blockState[i] = 1; Emit(Ev.Bump, c + .5f, row, i);
                    if (kind == BlockKind.Grow) SpawnPickup("grow", c, row + 1);
                    else if (kind == BlockKind.Shield) SpawnPickup("shield", c, row + 1);
                    else if (kind == BlockKind.Life) SpawnPickup("life", c, row + 1);
                    else { if (!search) AddCoin(); Emit(Ev.CoinBlock, c + .5f, row + 1, i); }
                }
            }
            if (!search)
                foreach (var e in enemies)
                    if (e.alive && e.grounded && Mathf.Abs(e.x - h.x) < 3f && Mathf.Abs(e.y - h.y) < .6f && e.kind != 'y') KillFlying(e, e.x < h.x ? -1 : 1);
        }

        // ---- pickups and enemies (live game only) ----

        void StepPickups(float dt)
        {
            var h = hero;
            for (int i = pickups.Count - 1; i >= 0; i--)
            {
                var k = pickups[i];
                k.Step(dt);
                if (k.y < -3) { pickups.RemoveAt(i); continue; }
                if (ghost || k.rise > .2f || !h.Overlaps(k)) continue;
                pickups.RemoveAt(i);
                if (k.type == "grow")
                {
                    if (!h.big) { h.SetBig(true); h.invuln = Mathf.Max(h.invuln, .5f); }
                    else score += 1000;
                    Emit(Ev.PowerUp, k.x, k.y, k.id);
                }
                else if (k.type == "shield") { h.shield = true; Emit(Ev.Shield, k.x, k.y, k.id); }
                else { lives++; Emit(Ev.LifeUp, k.x, k.y, k.id); }
            }
        }

        void StepEnemies(float dt)
        {
            var h = hero;
            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                var e = enemies[i];
                if (!e.awake) { e.awake = Mathf.Abs(e.x - h.x) < 17f && Mathf.Abs(e.y - h.y) < 12f; if (!e.awake) continue; }
                e.Step(dt, h.x);
                if (e.y < -4 || !e.alive && !e.flying && e.flat <= 0) { enemies.RemoveAt(i); continue; }
                if (!e.alive) continue;
                if (e.kind == 'n' && e.state == 2)
                    foreach (var o in enemies)
                        if (o != e && o.alive && e.Overlaps(o)) KillFlying(o, e.dir);
                if (ghost || !h.Overlaps(e) || phase != Phase.Play) continue;
                bool stomp = (h.vy < 0 && h.y > e.y + e.h * .35f) || h.pounding;
                if (e.kind == 'p') { Hurt(); continue; }
                if (h.pounding) { KillFlying(e, e.x < h.x ? -1 : 1); continue; }
                if (e.kind == 'n' && e.state == 1)
                {
                    e.state = 2; e.dir = h.x < e.x ? 1 : -1; e.safe = .25f;
                    Emit(Ev.Kick, e.x, e.y + .3f, e.id);
                    if (stomp) Stomped(e, false);
                }
                else if (e.kind == 'n' && e.state == 2)
                {
                    if (stomp) { e.state = 1; e.shellT = 6; Stomped(e, false); }
                    else if (e.safe <= 0) Hurt();
                }
                else if (stomp)
                {
                    if (e.kind == 'n') { e.state = 1; e.shellT = 6; Stomped(e, false); }
                    else if (e.kind == 'y') { e.alive = false; e.flying = true; e.vy = 0; Stomped(e, true); }
                    else { e.alive = false; e.flat = .45f; Stomped(e, true); }
                }
                else Hurt();
            }
        }

        public bool jumpHeldNow;
        void Stomped(Enemy e, bool kill)
        {
            hero.Stomped(jumpHeldNow);
            score += 200;
            Emit(Ev.Stomp, e.x, e.y + e.h, e.id * 2 + (kill ? 1 : 0));
        }

        void KillFlying(Enemy e, int by)
        {
            e.alive = false; e.flying = true; e.vy = 9; e.vx = by * 3;
            score += 200;
            Emit(Ev.EnemyFly, e.x, e.y + .4f, e.id);
        }

        public void Hurt()
        {
            var h = hero;
            if (god || h.invuln > 0 || phase != Phase.Play) return;
            if (h.shield) { h.shield = false; h.invuln = Tune.Invulnerable; Emit(Ev.ShieldPop, h.x, h.y + h.h / 2); return; }
            if (h.big) { h.SetBig(false); h.invuln = Tune.Invulnerable; Emit(Ev.Hurt, h.x, h.y + h.h / 2, 1); return; }
            Die(true);
        }

        public void Die(bool popUp)
        {
            if (phase != Phase.Play) return;
            var h = hero;
            if (god && !popUp && search) { phase = Phase.Dead; return; }
            phase = Phase.Dead; h.dead = true; h.vy = popUp ? 14f : 0; h.vx = 0; h.pounding = false;
            Emit(Ev.Die, h.x, h.y, popUp ? 1 : 0);
        }

        /// Back to life at the last flag (or the start), with the level's state kept.
        public void Respawn()
        {
            var at = flagAt >= 0 ? g.Flags[flagAt] : g.Start;
            var h = hero;
            h.dead = false; h.x = at.x; h.y = at.y; h.vx = h.vy = 0; h.SetBig(false); h.shield = false; h.pounding = false; h.crouching = false;
            h.invuln = 1.2f; h.grounded = false; h.wasGrounded = true; phase = Phase.Play;
            magicOn = false; magicT = 0;
            // enemies come back as they were at the start, away from the hero
            enemies.Clear(); nextId = 1000;
            foreach (var (pos, kind) in g.Enemies) if (Mathf.Abs(pos.x - at.x) > 6) AddEnemy(pos, kind);
            pickups.Clear();
        }
    }
}
