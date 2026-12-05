// Offline check of the world-1 levels: plans a full route with the same planner as the in-game test and prints it.
// Usage: dotnet run -c Release --project tools/simtest -- [w1l1 w1l2 ...]
using System;
using System.IO;
using Kfitsa3D.Side;

class Program
{
    static void Main(string[] args)
    {
        if (args.Length > 1 && args[0] == "debug1") { Debug1.Run(args[1]); return; }
        string dir = Path.Combine(AppContext.BaseDirectory, "../../../../../Assets/Resources/Side/Levels");
        if (Environment.GetEnvironmentVariable("CW") is string cw) Planner.CW = float.Parse(cw);
        var levels = args.Length > 0 ? args : new[] { "w1l1", "w1l2", "w1l3" };
        foreach (var f in levels)
        {
            var g = LevelGrid.Parse(File.ReadAllText(Path.Combine(dir, f + ".txt")));
            Console.WriteLine($"== {f} {g.W}x{g.H} start={g.Start} gate=({g.GateX},{g.GateY}) flower={g.Flower} star={g.MagicStar}");
            var t0 = DateTime.Now;
            var (pads, log, ok) = Planner.Plan(g);
            foreach (var l in log) Console.WriteLine("  " + l);
            // replay in a plain (non-search) world like the game does, with and without coins carried over
            foreach (int c0 in new[] { 0, 15 })
            {
                var w = new World(g) { coins = c0, lives = 5, ghost = true };
                int t = 0;
                for (; t < pads.Count && w.phase == Phase.Play; t++) { w.jumpHeldNow = pads[t].jumpHeld; w.Step(pads[t]); w.events.Clear(); }
                Console.WriteLine($"  replay coins0={c0}: phase={w.phase} at tick {t} x={w.hero.x:F2} y={w.hero.y:F2}");
            }
            Console.WriteLine($"  => ok={ok} ticks={pads.Count} ({pads.Count / 120f:F0}s of play) in {(DateTime.Now - t0).TotalSeconds:F0}s");
        }
    }
}
