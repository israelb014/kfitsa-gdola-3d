using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace Kfitsa3D.Side
{
    /// Finds button presses that take the hero from the current state to a goal, by simulating the real World
    /// (copied for every explored spot) under human-sized plans: walk, or jump with a held time and an optional
    /// change of direction in the air. Explores best-first towards the goal and keeps one arrival per spot.
    /// Pure C# (no Unity objects), so it can run on a worker thread. Same idea as the original game's Reach search.
    public class RouteSearch
    {
        public struct Plan
        {
            public sbyte d1, d2; public bool run, jump, up, held; public short hold, split, walk;
            public Pad At(int t) => new Pad
            {
                x = t < split ? d1 : d2, run = run, up = up && t < 3,
                jumpPressed = jump && t == 0, jumpHeld = jump ? t < hold : held,
            };
            /// After the plan's own steps: keep drifting the same way until landing (holding jump for a spring if 'held').
            public Pad Tail => new Pad { x = d2, run = run, jumpHeld = held };
        }

        /// Lower = greedier towards the target (fewer spots); higher = closer to the fastest route.
        public float costWeight = 2.5f;
        class Node { public World w; public int parent, plan, ticks; public float cost; }

        public string name; public Func<World, bool> reached; public Func<World, Vector2> target;
        public int maxNodes = 60000; public double maxSeconds = 90;
        public int explored; public bool found; public string why = "";
        readonly List<Node> nodes = new List<Node>();
        readonly List<Plan> plans = new List<Plan>();
        readonly HashSet<long> seen = new HashSet<long>();
        readonly List<(float pri, int node)> heap = new List<(float, int)>();
        public List<Pad> route;

        public RouteSearch()
        {
            short[] holds = { 6, 14, 26, 42, 70, 120 };
            foreach (sbyte d in new sbyte[] { 1, -1 })
            {
                plans.Add(new Plan { d1 = d, d2 = d, run = true, walk = 12, split = 999 });
                plans.Add(new Plan { d1 = d, d2 = d, run = true, walk = 36, split = 999 });
                plans.Add(new Plan { d1 = d, d2 = d, run = false, walk = 10, split = 999 });
                // walking with jump held: a spring underfoot then throws the hero to full height, as for a player
                plans.Add(new Plan { d1 = d, d2 = d, run = true, walk = 12, split = 999, held = true });
                plans.Add(new Plan { d1 = d, d2 = d, run = false, walk = 10, split = 999, held = true });
            }
            foreach (sbyte d in new sbyte[] { 1, -1, 0 })
                foreach (var hold in holds)
                {
                    plans.Add(new Plan { d1 = d, d2 = d, run = true, jump = true, hold = hold, split = 999 });
                    if (d == 0) { plans.Add(new Plan { d1 = 0, d2 = 1, run = true, jump = true, hold = hold, split = 30 }); plans.Add(new Plan { d1 = 0, d2 = -1, run = true, jump = true, hold = hold, split = 30 }); continue; }
                    foreach (short split in new short[] { 18, 45 })
                    {
                        plans.Add(new Plan { d1 = d, d2 = 0, run = true, jump = true, hold = hold, split = split });
                        plans.Add(new Plan { d1 = d, d2 = (sbyte)-d, run = true, jump = true, hold = hold, split = split });
                    }
                    plans.Add(new Plan { d1 = d, d2 = d, run = false, jump = true, hold = hold, split = 999 });
                }
            plans.Add(new Plan { up = true, walk = 4, split = 999 });       // through a door
        }

        long Key(World w)
        {
            var h = w.hero;
            long k = Mathf.RoundToInt(h.x * 5);
            k = k * 4096 + Mathf.RoundToInt(h.y * 4);
            k = k * 16 + Mathf.Clamp(Mathf.RoundToInt(h.vx / 2.4f) + 7, 0, 15);
            k = k * 4 + (w.magicOn ? 1 : 0) + (w.magicStarTaken ? 2 : 0);
            k = k * 2 + (h.big ? 1 : 0);
            int timed = 0;
            foreach (var p in w.platforms) if (!p.magic && p.period > 0 && Mathf.Abs(p.baseX - h.x) < Mathf.Abs(p.moveX) + 12 && Mathf.Abs(p.baseY - h.y) < Mathf.Abs(p.moveY) + 8) { timed = 1 + (int)(Mathf.Repeat(w.time, p.period) / p.period * 12); break; }
            k = k * 16 + timed;
            int cr = 0;
            for (int i = 0; i < w.crumbleDown.Length; i++) if (w.crumbleDown[i] || w.crumbleT[i] > 0) cr = cr * 31 + i + 1;
            for (int i = 0; i < w.blockState.Length; i++) if (w.blockState[i] != 0) cr = cr * 17 + i * 3 + w.blockState[i];
            return k * 1000003 + cr;
        }

        float Heuristic(World w)
        {
            var t = target(w); var h = w.hero;
            return Mathf.Abs(t.x - h.x) + Mathf.Abs(t.y - h.y) * 1.3f;
        }

        void Push(int i) { var n = nodes[i]; heap.Add((Heuristic(n.w) + n.cost * costWeight, i)); int c = heap.Count - 1; while (c > 0) { int p = (c - 1) / 2; if (heap[p].pri <= heap[c].pri) break; (heap[p], heap[c]) = (heap[c], heap[p]); c = p; } }
        int Pop()
        {
            var top = heap[0].node; var last = heap[heap.Count - 1]; heap.RemoveAt(heap.Count - 1);
            if (heap.Count > 0)
            {
                heap[0] = last; int c = 0;
                while (true) { int l = c * 2 + 1, r = l + 1, m = c; if (l < heap.Count && heap[l].pri < heap[m].pri) m = l; if (r < heap.Count && heap[r].pri < heap[m].pri) m = r; if (m == c) break; (heap[m], heap[c]) = (heap[c], heap[m]); c = m; }
            }
            return top;
        }

        /// Runs the search from a copy of the given world. On success 'route' holds one Pad per simulation step.
        public bool Run(World start)
        {
            var sw = Stopwatch.StartNew();
            var root = start.CloneForSearch();
            var settle = new List<Pad>();
            if (reached(root)) { route = settle; found = true; return true; }
            for (int t = 0; t < 600 && !(root.hero.grounded && root.hero.vx == 0) && root.phase == Phase.Play; t++)
            {
                var b = Brake(root); root.Step(b); settle.Add(b);
                if (reached(root)) { route = settle; found = true; return true; }
            }
            nodes.Add(new Node { w = root, parent = -1, plan = -1 });
            seen.Add(Key(root)); Push(0);
            var tail = new List<Pad>();
            while (heap.Count > 0)
            {
                if (nodes.Count > maxNodes) { why = "node limit"; break; }
                if (sw.Elapsed.TotalSeconds > maxSeconds) { why = "time limit"; break; }
                int ni = Pop(); var n = nodes[ni]; explored++;
                var hero = n.w.hero;
                for (int pi = 0; pi < plans.Count; pi++)
                {
                    var plan = plans[pi];
                    if (plan.up && !NearDoor(n.w)) continue;
                    var w = n.w.CloneForSearch();
                    int t = 0; bool hit = false;
                    int limit = plan.jump ? 480 : plan.walk;
                    for (; ; t++)
                    {
                        var pad = t < limit ? plan.At(t) : plan.Tail;
                        w.Step(pad);
                        if (reached(w)) { hit = true; t++; break; }
                        if (w.phase != Phase.Play) break;
                        if (t >= limit - 1 && !plan.jump && w.hero.grounded) { t++; break; }
                        if (plan.jump && t > 3 && w.hero.grounded) { t++; break; }
                        if (t > 900) break;
                    }
                    if (hit && w.phase == Phase.Play && !w.hero.grounded)
                    {
                        // reached in the air: only counts if the rest of the move lands safely
                        for (int extra = 0; extra < 600 && w.phase == Phase.Play && !w.hero.grounded; extra++, t++) w.Step(t < limit ? plan.At(t) : plan.Tail);
                        if (w.phase == Phase.Dead || (w.phase == Phase.Play && !w.hero.grounded)) hit = false;
                        if (!hit) continue;
                    }
                    if (hit && w.phase == Phase.Play && !SettlesSafely(w)) continue;   // e.g. a coin on a narrow ledge, then sliding off
                    if (hit)
                    {
                        nodes.Add(new Node { w = w, parent = ni, plan = pi, ticks = t });
                        route = Build(nodes.Count - 1, settle);
                        found = true; why = $"{explored} spots, {sw.Elapsed.TotalSeconds:F1}s";
                        return true;
                    }
                    if (w.phase != Phase.Play || !w.hero.grounded) continue;
                    long k = Key(w);
                    if (!seen.Add(k)) continue;
                    nodes.Add(new Node { w = w, parent = ni, plan = pi, ticks = t, cost = n.cost + t * Tune.Dt });
                    Push(nodes.Count - 1);
                }
            }
            if (why == "") why = "no more spots";
            float bx = -1, by = 0; foreach (var nd in nodes) if (nd.w.hero.x > bx) { bx = nd.w.hero.x; by = nd.w.hero.y; }
            why += $" ({explored} spots, {sw.Elapsed.TotalSeconds:F1}s, farthest x={bx:F1} y={by:F1})";
            return false;
        }

        /// Stops on the spot: steer against the slide (no jump).
        public static Pad Brake(World w) => new Pad { x = (sbyte)(w.hero.vx > .3f ? -1 : w.hero.vx < -.3f ? 1 : 0) };

        static bool SettlesSafely(World w)
        {
            var c = w.CloneForSearch();
            for (int t = 0; t < 360 && c.phase == Phase.Play; t++)
            {
                if (c.hero.grounded && Mathf.Abs(c.hero.vx) < .01f) return true;
                c.Step(Brake(c));
            }
            return c.phase == Phase.Won || (c.phase == Phase.Play && c.hero.grounded);
        }

        bool NearDoor(World w)
        {
            var h = w.hero; var g = w.g;
            return g.HasDoor && Mathf.Abs(h.x - g.Door.x) < .6f && Mathf.Abs(h.y - g.Door.y) < .3f
                || g.HasRoomDoor && Mathf.Abs(h.x - g.RoomDoor.x) < .6f && Mathf.Abs(h.y - g.RoomDoor.y) < .3f;
        }

        List<Pad> Build(int last, List<Pad> settle)
        {
            var chain = new List<int>();
            for (int i = last; nodes[i].parent >= 0; i = nodes[i].parent) chain.Add(i);
            chain.Reverse();
            var r = new List<Pad>(settle);
            foreach (int i in chain)
            {
                var plan = plans[nodes[i].plan];
                int limit = plan.jump ? 480 : plan.walk;
                for (int t = 0; t < nodes[i].ticks; t++) r.Add(t < limit ? plan.At(t) : plan.Tail);
            }
            return r;
        }
    }
}
