using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Kfitsa3D
{
    [Serializable]
    public class Settings
    {
        public float music = .7f, sfx = .85f;
        public int quality = -1;             // -1 = not chosen yet (auto-detect on first launch)
        public float camSensitivity = 1f;
        public bool invertX, invertY;
        public bool vibration = true;
        public bool touchAlways;             // keep touch buttons visible even with a controller
        public int juice;                    // 0 full effects, 1 reduced (less shake, no hit-stop, fewer particles)
        public string skippedVersion = "";
    }

    [Serializable]
    public class SaveData
    {
        public int version = 2;
        public bool started;                 // a game exists to continue
        public int coins;                    // coins held right now
        public int totalCoins;               // collected over all time (stats)
        public List<string> stars = new List<string>();    // ids of collected big stars
        public List<string> flags = new List<string>();    // secrets found, cutscenes seen, coin ids taken
        public string scene = "Map";
        public int lives = 5;                // v0.2: the side-scrolling game
        public int mapAt;                    // world map stop the hero stands on
        public List<string> cleared = new List<string>();     // level files finished
        public string checkpoint = "";       // checkpoint id inside 'scene'
        public float playTime;
        public Settings settings = new Settings();

        public bool HasStar(string id) => stars.Contains(id);
        public bool Flag(string f) => flags.Contains(f);
        public void SetFlag(string f) { if (!flags.Contains(f)) flags.Add(f); }
        public int StarCount(string prefix) { int n = 0; foreach (var s in stars) if (s.StartsWith(prefix)) n++; return n; }

        static string PathFor(string name) => System.IO.Path.Combine(Application.persistentDataPath, name);
        public static string FileName = "save3d.json";

        public static SaveData Load()
        {
            try
            {
                var p = PathFor(FileName);
                if (File.Exists(p))
                {
                    var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(p));
                    if (d != null && d.version >= 2) { d.settings ??= new Settings(); return d; }
                    if (d != null) return new SaveData { settings = d.settings ?? new Settings() };   // v0.1 open-world progress doesn't carry over
                }
            }
            catch (Exception e) { Debug.LogWarning("Save load failed: " + e.Message); }
            return new SaveData();
        }

        public void Write()
        {
            try
            {
                var p = PathFor(FileName); var tmp = p + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(this, true));
                if (File.Exists(p)) File.Delete(p);
                File.Move(tmp, p);
#if UNITY_WEBGL && !UNITY_EDITOR
                PlayerPrefs.Save();   // flushes IndexedDB-backed storage in the browser
#endif
            }
            catch (Exception e) { Debug.LogWarning("Save write failed: " + e.Message); }
        }

        /// New game keeps settings.
        public void ResetProgress()
        {
            var s = settings;
            var fresh = new SaveData { settings = s };
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(fresh), this);
        }
    }
}
