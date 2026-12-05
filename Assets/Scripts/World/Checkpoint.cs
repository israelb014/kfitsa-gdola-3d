using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    /// Checkpoint flag: touching it raises the flag, saves, and becomes the respawn point.
    public class Checkpoint : MonoBehaviour, ITouchable
    {
        public string id = "cp1";
        public Transform spawnPoint, flag;
        bool active;
        float raise;

        void Awake() { gameObject.layer = Layers.Trigger; }

        public void SetActiveSilently() { active = true; raise = 1; ApplyFlag(); }

        public void OnTouch(PlayerController p)
        {
            if (active) return;
            active = true;
            Level.I?.SetCheckpoint(this);
            AudioManager.PlayAt("checkpoint", transform.position, 1f);
            FX.Confetti(transform.position + Vector3.up * 2.5f, 40);
            FX.Ring(transform.position, 4, new Color(1, .95f, .6f));
            p.Heal(p.maxHealth);
            UIRoot.I?.Hud.Toast(Rtl.Fix("נקודת ביקורת!"));
            Haptics.Light();
        }

        void Update()
        {
            if (active && raise < 1) { raise = Mathf.MoveTowards(raise, 1, Time.deltaTime * 1.5f); ApplyFlag(); }
            if (flag && active) flag.localRotation = Quaternion.Euler(0, Mathf.Sin(Time.time * 3) * 8, 0);
        }

        void ApplyFlag()
        {
            if (!flag) return;
            var lp = flag.localPosition; lp.y = Mathf.Lerp(.4f, 2.6f, Mathf.SmoothStep(0, 1, raise)); flag.localPosition = lp;
        }
    }
}
