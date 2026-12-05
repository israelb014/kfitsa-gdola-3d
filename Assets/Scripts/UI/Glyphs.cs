using System.Collections.Generic;
using UnityEngine;

namespace Kfitsa3D
{
    /// Button glyph sprites per device (Kenney Input Prompts, CC0). PlayStation shows ✕ ○ □ △, Xbox A B X Y.
    public static class Glyphs
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        static readonly Dictionary<string, string> PS = new Dictionary<string, string>
        {
            ["jump"] = "PS/playstation_button_color_cross", ["action"] = "PS/playstation_button_color_square", ["crouch"] = "PS/playstation_trigger_r2",
            ["crouch2"] = "PS/playstation_trigger_l2", ["camera"] = "PS/playstation_trigger_l1", ["camera2"] = "PS/playstation_button_r3",
            ["pause"] = "PS/playstation5_button_options", ["move"] = "PS/playstation_stick_l", ["look"] = "PS/playstation_stick_r",
            ["confirm"] = "PS/playstation_button_color_cross", ["back"] = "PS/playstation_button_color_circle",
        };
        static readonly Dictionary<string, string> XB = new Dictionary<string, string>
        {
            ["jump"] = "Xbox/xbox_button_a", ["action"] = "Xbox/xbox_button_x", ["crouch"] = "Xbox/xbox_rt", ["crouch2"] = "Xbox/xbox_lt",
            ["camera"] = "Xbox/xbox_lb", ["camera2"] = "Xbox/xbox_stick_r_press", ["pause"] = "Xbox/xbox_button_menu",
            ["move"] = "Xbox/xbox_stick_l", ["look"] = "Xbox/xbox_stick_r", ["confirm"] = "Xbox/xbox_button_a", ["back"] = "Xbox/xbox_button_b",
        };
        static readonly Dictionary<string, string> KB = new Dictionary<string, string>
        {
            ["jump"] = "KBM/keyboard_space", ["action"] = "KBM/mouse_left", ["crouch"] = "KBM/keyboard_shift", ["crouch2"] = "KBM/mouse_right",
            ["camera"] = "KBM/mouse_scroll", ["camera2"] = "KBM/keyboard_q", ["pause"] = "KBM/keyboard_escape", ["move"] = "KBM/keyboard_w",
            ["look"] = "KBM/mouse_move", ["confirm"] = "KBM/keyboard_enter", ["back"] = "KBM/keyboard_escape",
        };

        public static Sprite For(string action) => For(action, GameInput.I ? GameInput.I.Kind : DeviceKind.Keyboard);

        public static Sprite For(string action, DeviceKind kind)
        {
            if (string.IsNullOrEmpty(action) || kind == DeviceKind.Touch) return null;
            var map = kind == DeviceKind.PlayStation ? PS : kind == DeviceKind.Keyboard ? KB : XB;
            if (!map.TryGetValue(action, out var path)) return null;
            if (cache.TryGetValue(path, out var s)) return s;
            s = Resources.Load<Sprite>("Glyphs/" + path);
            cache[path] = s;
            return s;
        }

        /// Names for touch, where there is no glyph.
        public static string TouchName(string action) => action switch
        {
            "jump" => "כפתור הקפיצה", "action" => "כפתור הפעולה", "crouch" => "כפתור הכריעה", "camera" => "כפתור המצלמה",
            "move" => "הג'ויסטיק", "look" => "גרירה בצד ימין", _ => ""
        };
    }
}
