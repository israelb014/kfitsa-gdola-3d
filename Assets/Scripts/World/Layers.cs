using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    /// Physics layers (names are set in TagManager by the editor setup).
    public static class Layers
    {
        public const int Default = 0, Water = 4, Player = 8, Enemy = 9, Trigger = 10, Deco = 11;
        public static int WorldMask => (1 << Default);
        public static int TouchMask => (1 << Trigger);
        public static int EnemyMask => (1 << Enemy);
        public static int WaterMask => (1 << Water);
    }
}
