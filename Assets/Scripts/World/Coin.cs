using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    /// Coin. Spins, gets magnetised a little when close, sparkles. Pitch rises when coins are taken in a row.
    public class Coin : MonoBehaviour, ITouchable
    {
        public int value = 1;
        public bool fromSpawn;           // spawned by a crate/enemy: hops out first
        static float lastTime; static int streak;
        bool taken; Vector3 vel; float life;
        Transform model;

        void Awake() { gameObject.layer = Layers.Trigger; model = transform.childCount > 0 ? transform.GetChild(0) : transform; }

        void Update()
        {
            model.Rotate(0, 180 * Time.deltaTime, 0, Space.World);
            if (fromSpawn && !taken)
            {
                life += Time.deltaTime;
                vel.y -= 30 * Time.deltaTime;
                transform.position += vel * Time.deltaTime;
                if (Physics.Raycast(transform.position + Vector3.up * .3f, Vector3.down, out var h, .35f, Layers.WorldMask, QueryTriggerInteraction.Ignore) && vel.y < 0)
                { transform.position = h.point; vel = vel.y < -4 ? new Vector3(vel.x * .5f, -vel.y * .4f, vel.z * .5f) : Vector3.zero; }
                if (life > 10) Destroy(gameObject);
            }
            var p = PlayerController.I;
            if (p && !taken && life > .35f || p && !taken && !fromSpawn)
            {
                Vector3 target = p.transform.position + Vector3.up * .8f;
                float d = Vector3.Distance(transform.position, target);
                if (d < 1.6f) transform.position = Vector3.MoveTowards(transform.position, target, (1.6f - d) * 14 * Time.deltaTime);
            }
        }

        public void Launch(Vector3 v) { fromSpawn = true; vel = v; }

        public void OnTouch(PlayerController p)
        {
            if (taken || (fromSpawn && life < .3f)) return;
            taken = true;
            streak = Time.time - lastTime < .6f ? Mathf.Min(streak + 1, 12) : 0; lastTime = Time.time;
            AudioManager.Play("coin", .55f, 1f + streak * .045f);
            FX.CoinSparkle(transform.position + Vector3.up * .3f);
            Game.Save.coins += value; Game.Save.totalCoins += value;
            UIRoot.I?.Hud.CoinBump();
            Destroy(gameObject);
        }
    }
}
