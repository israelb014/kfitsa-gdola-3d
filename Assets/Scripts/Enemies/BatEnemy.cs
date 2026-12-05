using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    /// Bat: hovers on a figure-eight around its home, swoops at the hero, returns. Stompable mid-air.
    public class BatEnemy : Enemy
    {
        public float radius = 3f, hoverSpeed = 1.1f, swoopRange = 8f;
        float phase, coolT = 2f; bool swooping; Vector3 swoopFrom, swoopTo; float swoopT;
        AudioSource wings;

        protected override void Start() { base.Start(); phase = Random.value * 6; wings = AudioManager.Loop("bat_flap", transform, .35f); Anim("Flying", 0); }

        void Update()
        {
            if (dead || Game.Busy) return;
            float dt = Time.deltaTime;
            coolT -= dt; stunT -= dt;
            if (!swooping)
            {
                phase += dt * hoverSpeed;
                Vector3 p = home + new Vector3(Mathf.Sin(phase) * radius, Mathf.Sin(phase * 2.3f) * .4f, Mathf.Sin(phase * 2) * radius * .5f);
                Vector3 vel = p - transform.position;
                transform.position = p;
                var face = Player && DistToPlayer < swoopRange * 1.5f ? Flat(Player.transform.position - transform.position) : Flat(vel);
                if (face.sqrMagnitude > .0001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face), dt * 5);
                if (coolT <= 0 && Player && DistToPlayer < swoopRange && Player.transform.position.y < transform.position.y + 1 && Player.State != PState.Dead)
                {
                    swooping = true; swoopT = 0; swoopFrom = transform.position; swoopTo = Player.transform.position + Vector3.up * .7f;
                    Anim("Attack", .1f); AudioManager.PlayAt("bat_flap", transform.position, .8f, 1.4f);
                }
            }
            else
            {
                swoopT += dt / 1.5f;
                // dive in, then curve back up to home
                Vector3 mid = swoopTo + Flat(swoopTo - swoopFrom).normalized * 2.5f;
                Vector3 p = swoopT < .5f ? Vector3.Lerp(swoopFrom, swoopTo, Mathf.SmoothStep(0, 1, swoopT * 2)) : Vector3.Lerp(Vector3.Lerp(swoopTo, mid, (swoopT - .5f) * 2), home, Mathf.SmoothStep(0, 1, (swoopT - .5f) * 2));
                var d = Flat(p - transform.position); if (d.sqrMagnitude > .0001f) transform.rotation = Quaternion.LookRotation(d);
                transform.position = p;
                if (swoopT >= 1) { swooping = false; coolT = Random.Range(2.2f, 3.5f); Anim("Flying", .2f); phase = 0; home = transform.position - new Vector3(Mathf.Sin(0) * radius, 0, 0); }
            }
        }

        protected override IEnumerator Die(bool squashed)
        {
            if (wings) wings.Stop();
            return base.Die(squashed);
        }

        protected override void OnReset() { swooping = false; coolT = 2; Anim("Flying", 0); if (wings) wings.Play(); }
    }
}
