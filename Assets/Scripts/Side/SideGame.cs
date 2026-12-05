using UnityEngine;

namespace Kfitsa3D.Side
{
    public class LevelDef
    {
        public string file, name; public int stage;
        public string Code => "1-" + stage;
    }

    /// World 1 (the original game's world 1, rebuilt in 2.5D) and the progress kept for it.
    public static class SideGame
    {
        public static readonly LevelDef[] Levels =
        {
            new LevelDef { file = "w1l1", name = "כר הקפיצים", stage = 1 },
            new LevelDef { file = "w1l2", name = "יער המעליות", stage = 2 },
            new LevelDef { file = "w1l3", name = "מעלה ההר", stage = 3 },
        };

        public static int Current;            // index into Levels for the Level scene
        public static LevelDef Def => Levels[Mathf.Clamp(Current, 0, Levels.Length - 1)];

        public static string Text(LevelDef d) => Resources.Load<TextAsset>("Side/Levels/" + d.file).text;

        public static bool Cleared(int i) => Game.Save.cleared.Contains(Levels[i].file);
        public static bool Open(int i) => i == 0 || Cleared(i - 1) || Cleared(i);
        public static bool HasSpecial(int i, int k) => Game.Save.HasStar(Levels[i].file + ":s" + k);
        public static bool HasMagic(int i) => Game.Save.HasStar(Levels[i].file + ":magic");
        public static int Specials(int i) { int n = 0; for (int k = 0; k < 3; k++) if (HasSpecial(i, k)) n++; return n; }

        public static void Play(int i) { Current = i; Game.Load("Level"); }
    }
}
