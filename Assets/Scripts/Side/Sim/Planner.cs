using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Kfitsa3D.Side
{
    /// Plans a full play-through of a level for the test bot: goal after goal (special coins, the magic flower and
    /// its star, the secret room, the gate), each found by RouteSearch from the end state of the previous one.
    /// Pure C#, so it also runs outside Unity (tools/simtest).
    public static class Planner
    {
        public class Goal { public string name; public float x; public System.Func<World, bool> done; public System.Func<World, Vector2> target; public bool required; }

        public static float CW = 2.5f;
        public static List<Goal> Goals(LevelGrid g)
        {
            var list = new List<Goal>();
            var room = new List<Goal>();
            // goals are met in the order the level runs: left to right, or bottom to top in a climbing level
            bool climb = g.H > g.W;
            float P(Vector2 v) => climb ? v.y : v.x;
            for (int k = 0; k < g.Specials.Count; k++)
            {
                int kk = k; var s = g.Specials[k];
                var goal = new Goal { name = "special" + k, x = P(s), done = w => w.specialTaken[kk], target = w => s };
                if (g.InRoom(s.x)) room.Add(goal); else list.Add(goal);
            }
            if (g.HasFlower)
            {
                list.Add(new Goal { name = "flower", x = P(g.Flower), done = w => w.magicOn || w.magicDone, target = w => g.Flower, required = true });
                list.Add(new Goal { name = "magicstar", x = P(g.Flower) + .01f, done = w => w.magicStarTaken, target = w => g.MagicStar, required = true });
            }
            if (g.HasDoor)
            {
                var door = g.Door;
                var seq = new List<Goal> { new Goal { name = "room", x = P(door), done = w => w.roomFound && g.InRoom(w.hero.x), target = w => door } };
                seq.AddRange(room.OrderBy(r => r.x));
                seq.Add(new Goal { name = "roomexit", x = P(door), done = w => w.roomFound && !g.InRoom(w.hero.x), target = w => g.RoomDoor });
                list.Add(new Goal { name = "ROOMSEQ", x = P(door), target = w => door, done = w => false });
                list.Sort((a, b) => a.x.CompareTo(b.x));
                int at = list.FindIndex(x => x.name == "ROOMSEQ");
                list.RemoveAt(at); list.InsertRange(at, seq);
            }
            else list.Sort((a, b) => a.x.CompareTo(b.x));
            list.Add(new Goal { name = "gate", x = g.GateX, done = w => w.phase == Phase.Won, target = w => new Vector2(g.GateX, g.GateY), required = true });
            return list;
        }

        /// Plans goal after goal from the end state of the last one; a failed optional goal is skipped.
        public static (List<Pad> pads, List<string> log, bool ok) Plan(LevelGrid g)
        {
            var log = new List<string>();
            var pads = new List<Pad>();
            var state = new World(g);
            bool ok = true;
            var goals = Goals(g);
            for (int i = 0; i < goals.Count; i++)
            {
                var goal = goals[i];
                if (goal.done(state)) { log.Add($"{goal.name}: already"); continue; }
                var rs = new RouteSearch { name = goal.name, reached = goal.done, target = goal.target, maxSeconds = goal.name == "gate" ? 150 : 240, maxNodes = 120000, costWeight = g.H > g.W ? CW : 2.5f };
                bool found = rs.Run(state);
                if (!found)
                {
                    log.Add($"{goal.name}: NOT FOUND {rs.why}");
                    if (goal.required) ok = false;
                    if (goal.name == "room") { while (i + 1 < goals.Count && goals[i + 1].name != "roomexit") i++; i++; }   // skip the room sequence
                    continue;
                }
                // replay on a copy to get the exact end state
                var w = state.CloneForSearch();
                foreach (var p in rs.route) w.Step(p);
                state = w; pads.AddRange(rs.route);
                log.Add($"{goal.name}: {rs.route.Count} ticks, {rs.why}");
            }
            // the live game replays these pads in a non-search world (ghost: enemies don't touch the hero): check it matches
            var live = new World(g) { ghost = true };
            var sim = new World(g).CloneForSearch();
            for (int t = 0; t < pads.Count; t++)
            {
                live.jumpHeldNow = pads[t].jumpHeld;
                live.Step(pads[t]); live.events.Clear(); sim.Step(pads[t]);
                if (Mathf.Abs(live.hero.x - sim.hero.x) > 1e-3f || Mathf.Abs(live.hero.y - sim.hero.y) > 1e-3f)
                {
                    log.Add($"DESYNC at tick {t}: live ({live.hero.x:F2},{live.hero.y:F2}) v=({live.hero.vx:F2},{live.hero.vy:F2}) big={live.hero.big} vs plan ({sim.hero.x:F2},{sim.hero.y:F2}) v=({sim.hero.vx:F2},{sim.hero.vy:F2})");
                    break;
                }
            }
            return (pads, log, ok);
        }

    }
}
