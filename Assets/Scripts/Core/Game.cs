using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kfitsa3D
{
    /// Boots the persistent services before the first scene and moves between scenes with a fade.
    public class Game : MonoBehaviour
    {
        public static Game I { get; private set; }
        public static SaveData Save { get; private set; }
        public static bool Paused { get; private set; }
        public static bool Busy;                         // a cutscene or celebration owns the player
        public static string PendingCheckpoint;          // checkpoint id to spawn at after a scene load
        public static bool AutoTest => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-autotest") >= 0;

        public const string MenuScene = "Menu", HubScene = "Hub", LevelScene = "Level1";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (I) return;
            var go = new GameObject("Game"); DontDestroyOnLoad(go); go.AddComponent<Game>();
        }

        void Awake()
        {
            I = this;
            if (AutoTest) SaveData.FileName = "save3d_test.json";
            Save = SaveData.Load();
            if (Save.settings.quality < 0) { Save.settings.quality = QualityManager.Detect(); Save.Write(); }
            QualityManager.Apply(Save.settings.quality);
            Application.runInBackground = false;
            GameInput.Create();
            Haptics.Create();
            AudioManager.Create();
            UIRoot.Create();
            UpdateChecker.Create();
            Kfitsa3D.AutoTest.Create();
            SceneManager.sceneLoaded += (s, m) => { Paused = false; Time.timeScale = 1; Busy = false; QualityManager.ApplyCamera(Camera.main); };
        }

        void Update()
        {
            if (!Paused && SceneManager.GetActiveScene().name != MenuScene) Save.playTime += Time.unscaledDeltaTime;
        }

        public static void SetPaused(bool p)
        {
            Paused = p;
            Time.timeScale = p ? 0 : 1;
            AudioListener.pause = false;
            if (!Application.isMobilePlatform)
                Cursor.lockState = p || SceneManager.GetActiveScene().name == MenuScene ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = Cursor.lockState != CursorLockMode.Locked;
        }

        public static void Load(string scene, string checkpoint = null)
        {
            if (!I) return;
            I.StartCoroutine(I.LoadRoutine(scene, checkpoint));
        }

        IEnumerator LoadRoutine(string scene, string checkpoint)
        {
            Busy = true;
            yield return UIRoot.I.Fade(1, .35f);
            PendingCheckpoint = checkpoint;
            if (scene != MenuScene) { Save.scene = scene; Save.checkpoint = checkpoint ?? ""; Save.started = true; Save.Write(); }
            float t0 = Time.realtimeSinceStartup;
            var op = SceneManager.LoadSceneAsync(scene);
            while (!op.isDone) yield return null;
            Debug.Log($"Loaded {scene} in {Time.realtimeSinceStartup - t0:F2}s");
            SetPaused(false);
            yield return null;
            yield return UIRoot.I.Fade(0, .45f);
        }

        void OnApplicationPause(bool p) { if (p && Save != null) Save.Write(); }
        void OnApplicationQuit() { Save?.Write(); }
    }
}
