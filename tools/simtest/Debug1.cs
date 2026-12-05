using System; using System.IO; using Kfitsa3D.Side;
static class Debug1
{
    public static void Run(string f)
    {
        var g = LevelGrid.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "../../../../../Assets/Resources/Side/Levels", f + ".txt")));
        var w = new World(g).CloneForSearch();
        Console.WriteLine($"springs: {string.Join(" ", g.Springs)}");
        for (int t = 0; t < 900; t++)
        {
            w.Step(new Pad { x = 1, run = false });
            var h = w.hero;
            if (h.x > 38 && h.x < 46 && t % 4 == 0) Console.WriteLine($"t={t} x={h.x:F2} y={h.y:F2} vx={h.vx:F2} vy={h.vy:F2} gr={h.grounded} spw={w.springWait:F2} phase={w.phase}");
            if (h.x > 46) break;
        }
    }
}
