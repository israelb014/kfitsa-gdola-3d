using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    /// Per-scene settings and respawn flow. One per scene.
    public class Level : MonoBehaviour
    {
        public static Level I { get; private set; }
        public static float KillY => I ? I.killY : -50f;
        public string levelId = "L1";
        public string displayName = "עמק הקפיצות";
        public float killY = -12f;
        public string music = "level";
        public Color lightBar = new Color(.2f, .85f, .45f);
        public Transform defaultSpawn;
        public int starsInLevel = 5;
        public Checkpoint Current { get; private set; }
        public int CoinsHere { get; set; }

        void Awake() { I = this; }

        void Start()
        {
            AudioManager.Music(music);
            Haptics.SetLightBar(lightBar);
            var pc = PlayerController.I;
            string want = Game.PendingCheckpoint;
            Game.PendingCheckpoint = null;
            if (string.IsNullOrEmpty(want) && Game.Save.scene == gameObject.scene.name) want = Game.Save.checkpoint;
            Checkpoint cp = null;
            if (!string.IsNullOrEmpty(want)) foreach (var c in FindObjectsByType<Checkpoint>()) if (c.id == want) cp = c;
            if (cp) { Current = cp; cp.SetActiveSilently(); }
            if (pc)
            {
                Transform t = cp ? cp.spawnPoint : defaultSpawn;
                if (t) pc.Respawn(t.position, t.forward);
                CameraRig.I?.SnapBehind();
            }
            Game.SetPaused(false);
        }

        public void SetCheckpoint(Checkpoint c)
        {
            Current = c;
            Game.Save.scene = gameObject.scene.name; Game.Save.checkpoint = c.id; Game.Save.Write();
        }

        public void PlayerDied(bool fell) => StartCoroutine(DeathRoutine(fell));

        IEnumerator DeathRoutine(bool fell)
        {
            Game.Busy = true;
            AudioManager.Jingle("jingle_death", 2.4f);
            yield return new WaitForSeconds(fell ? .55f : 1.6f);
            yield return UIRoot.I.Fade(1, .4f);
            int lost = Mathf.Min(10, Game.Save.coins);
            Game.Save.coins -= lost;
            Transform t = Current ? Current.spawnPoint : defaultSpawn;
            var pc = PlayerController.I;
            pc.Respawn(t.position, t.forward);
            foreach (var e in FindObjectsByType<Enemy>()) e.OnPlayerRespawn();
            CameraRig.I?.SnapBehind();
            Game.Save.Write();
            yield return new WaitForSeconds(.15f);
            Game.Busy = false;
            yield return UIRoot.I.Fade(0, .45f);
            if (lost > 0) UIRoot.I.Hud.Toast(Rtl.Fix($"-{lost} מטבעות"));
        }
    }
}
