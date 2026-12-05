using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Kfitsa3D.Side
{
    public enum BlockKind { Coin, Grow, Life, Brick, HiddenCoin, HiddenLife, Shield }

    /// A moving ledge you land on from above. Its position depends only on the clock (same as the original).
    public class Platform
    {
        public float x, y, dx, dy;
        public readonly float baseX, baseY, halfW, moveX, moveY, period, phase;
        public bool magic;              // part of the glowing path: only there while the magic lasts

        public float Left => x - halfW;
        public float Right => x + halfW;
        public float Top => y;

        public Platform(float cx, float top, float rangeX, float rangeY, float seconds, float start, float width)
        {
            x = baseX = cx; y = baseY = top; moveX = rangeX; moveY = rangeY; period = seconds; phase = start; halfW = width / 2;
            dx = dy = 0;
        }

        public Platform Clone() => (Platform)MemberwiseClone();

        public void At(float time)
        {
            if (period <= 0) { dx = dy = 0; return; }
            float o = Mathf.Sin((time / period + phase) * 2 * Mathf.PI);
            float nx = baseX + o * moveX, ny = baseY + o * moveY;
            dx = nx - x; dy = ny - y; x = nx; y = ny;
        }
    }

    /// The level as data, parsed from the original game's text format (row 0 at the bottom; the file is written top row first).
    /// Immutable after parsing: everything that changes during play lives in World, so the route search can copy it cheaply.
    public class LevelGrid
    {
        public int W, H, MainW, RoomStart = -1;
        public Vector2 Start, Door, RoomDoor;
        public bool HasDoor, HasRoomDoor;
        public float GateX, GateY;
        public string Idea = "", RoomMode = "";
        public readonly List<Vector2> Coins = new List<Vector2>(), Specials = new List<Vector2>(), Flags = new List<Vector2>();
        public readonly List<(Vector2 at, char kind)> Enemies = new List<(Vector2, char)>();
        public readonly List<(int c, int r, BlockKind kind)> Blocks = new List<(int, int, BlockKind)>();
        public readonly List<(int c, int r)> Springs = new List<(int, int)>(), Crumbles = new List<(int, int)>();
        public readonly List<(int c, int r, char ch)> Decor = new List<(int, int, char)>();
        public readonly List<Platform> Platforms = new List<Platform>();
        // the magic flower (this game's addition, from "@magic", "@wpath" and "@wstar" lines)
        public Vector2 Flower, MagicStar; public bool HasFlower;
        public readonly List<Platform> MagicPath = new List<Platform>();
        char[,] cells;
        int[,] index;            // block or crumble index for a cell (-1 if none)
        public bool Tall => H > 16;

        public static LevelGrid Parse(string text)
        {
            var all = text.Replace("\r", "").TrimEnd('\n').Split('\n');
            var rows = new List<string>(); var notes = new List<string>();
            foreach (var line in all) (line.StartsWith("@") ? notes : rows).Add(line);
            var g = new LevelGrid { H = rows.Count };
            foreach (var row in rows) g.W = Mathf.Max(g.W, row.Length);
            g.cells = new char[g.W, g.H]; g.index = new int[g.W, g.H];
            g.MainW = g.W;
            for (int r = 0; r < g.H; r++)
                for (int c = 0; c < g.W; c++)
                {
                    g.index[c, r] = -1;
                    string line = rows[g.H - 1 - r];
                    char ch = c < line.Length ? line[c] : ' ';
                    var cell = new Vector2(c + .5f, r);
                    switch (ch)
                    {
                        case 'S': g.Start = cell; ch = ' '; break;
                        case 'G': g.GateX = c + .5f; g.GateY = r; ch = ' '; break;
                        case 'C': g.Flags.Add(cell); ch = ' '; break;
                        case 'D': g.Door = cell; g.HasDoor = true; ch = ' '; break;
                        case 'E': g.RoomDoor = cell; g.HasRoomDoor = true; ch = ' '; break;
                        case 'R': g.RoomStart = c; g.MainW = c; ch = 'g'; break;
                        case 'o': g.Coins.Add(new Vector2(c + .5f, r + .5f)); ch = ' '; break;
                        case 's': g.Specials.Add(new Vector2(c + .5f, r + .5f)); ch = ' '; break;
                        case 'e': case 'n': case 'y': case 'j': case 'p': g.Enemies.Add((cell, ch)); ch = ' '; break;
                        case '?': g.index[c, r] = g.Blocks.Count; g.Blocks.Add((c, r, BlockKind.Coin)); break;
                        case '!': case 'Y': g.index[c, r] = g.Blocks.Count; g.Blocks.Add((c, r, BlockKind.Grow)); ch = '!'; break;   // Y (an animal ride in the original) is a power-up here
                        case '*': g.index[c, r] = g.Blocks.Count; g.Blocks.Add((c, r, BlockKind.Life)); break;
                        case '+': g.index[c, r] = g.Blocks.Count; g.Blocks.Add((c, r, BlockKind.Shield)); break;
                        case 'b': g.index[c, r] = g.Blocks.Count; g.Blocks.Add((c, r, BlockKind.Brick)); break;
                        case 'h': g.index[c, r] = g.Blocks.Count; g.Blocks.Add((c, r, BlockKind.HiddenCoin)); break;
                        case 'H': g.index[c, r] = g.Blocks.Count; g.Blocks.Add((c, r, BlockKind.HiddenLife)); break;
                        case 'u': g.index[c, r] = g.Crumbles.Count; g.Crumbles.Add((c, r)); break;
                        case 'T': g.Springs.Add((c, r)); ch = ' '; break;
                        case ',': case '%': case '>': case '|': g.Decor.Add((c, r, ch)); ch = ' '; break;
                    }
                    g.cells[c, r] = ch;
                }
            foreach (var n in notes) g.Note(n.Substring(1).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries));
            return g;
        }

        void Note(string[] a)
        {
            float F(int i) => float.Parse(a[i], CultureInfo.InvariantCulture);
            switch (a[0])
            {
                case "idea": Idea = a[1]; break;
                case "room": RoomMode = a[1]; break;
                case "plat": Platforms.Add(new Platform(F(1), F(2), F(3), F(4), F(5), F(6), F(7))); break;
                case "easyflag": Flags.Add(new Vector2(F(1) + .5f, F(2))); break;     // the original's easy checkpoints are always on here
                case "magic": Flower = new Vector2(F(1) + .5f, F(2)); HasFlower = true; break;
                case "wstar": MagicStar = new Vector2(F(1) + .5f, F(2) + .5f); break;
                case "wpath": MagicPath.Add(new Platform(F(1) + F(3) / 2, F(2), 0, 0, 0, 0, F(3)) { magic = true }); break;
                default: break;     // notes for mechanics of later worlds are ignored
            }
        }

        public char At(int c, int r) => c < 0 || c >= W || r < 0 || r >= H ? ' ' : cells[c, r];
        public int IndexAt(int c, int r) => c < 0 || c >= W || r < 0 || r >= H ? -1 : index[c, r];
        public bool InRoom(float x) => RoomStart >= 0 && x >= MainW;

        /// Solid by the map alone (blocks and crumbles are asked through World, which knows their state).
        public static bool SolidChar(char ch) => ch == '#' || ch == 'g' || ch == 'X';
    }
}
