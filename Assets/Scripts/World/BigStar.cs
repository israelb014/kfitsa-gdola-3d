using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    /// Big star (5 per level). Collecting it plays a short celebration and is saved immediately.
    public class BigStar : MonoBehaviour, ITouchable
    {
        public string id = "L1_S1";
        public string title = "כוכב";
        public bool hiddenUntilRevealed;
        bool taken;
        Transform model;
        Renderer[] rends;

        void Awake()
        {
            gameObject.layer = Layers.Trigger;
            model = transform.childCount > 0 ? transform.GetChild(0) : transform;
            rends = GetComponentsInChildren<Renderer>();
        }

        void Start()
        {
            if (Game.Save.HasStar(id)) SetGhost();
            if (hiddenUntilRevealed) gameObject.SetActive(false);
        }

        void SetGhost()
        {
            // already collected: translucent blue copy, still collectable for the celebration but no new count
            var m = Resources.Load<Material>("Materials/StarGhost");
            if (m) foreach (var r in rends) { var mats = r.sharedMaterials; for (int i = 0; i < mats.Length; i++) mats[i] = m; r.sharedMaterials = mats; }
        }

        public void Reveal()
        {
            gameObject.SetActive(true);
            hiddenUntilRevealed = false;
            AudioManager.PlayAt("star_appear", transform.position, 1f);
            FX.StarBurst(transform.position + Vector3.up * .8f);
            StartCoroutine(PopIn());
        }

        IEnumerator PopIn()
        {
            float t = 0; Vector3 s = model.localScale;
            while (t < .5f) { t += Time.deltaTime; model.localScale = s * Mathf.Clamp01(Elastic(t / .5f)); yield return null; }
            model.localScale = s;
        }
        static float Elastic(float x) => x >= 1 ? 1 : 1 - Mathf.Pow(2, -10 * x) * Mathf.Cos(x * 10.5f);

        void Update()
        {
            if (taken) return;
            model.Rotate(0, 120 * Time.deltaTime, 0, Space.World);
            model.localPosition = new Vector3(0, .9f + Mathf.Sin(Time.time * 2.2f) * .18f, 0);
            if (Time.frameCount % 12 == 0) FX.Twinkle(transform.position + Vector3.up * .9f + Random.insideUnitSphere * .6f, new Color(1, .95f, .55f), 1);
        }

        public void OnTouch(PlayerController p)
        {
            if (taken || Game.Busy || p.State == PState.Dead) return;
            taken = true;
            bool isNew = !Game.Save.HasStar(id);
            if (isNew) Game.Save.stars.Add(id);
            Game.Save.Write();
            StarCelebration.Play(this, isNew);
        }

        public void Consume() { gameObject.SetActive(false); }
    }
}
