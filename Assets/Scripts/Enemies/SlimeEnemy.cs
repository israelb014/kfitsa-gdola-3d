using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    /// Slime: wanders around its home, hops towards the hero when it notices them, stompable.
    public class SlimeEnemy : Enemy
    {
        public float wanderRadius = 4f, speed = 2.2f, chaseSpeed = 4.2f, noticeRange = 9f;
        Vector3 target; float waitT, hopT; bool chasing; string anim = "";
        CharacterController cc;
        float vy;

        protected override void Awake() { base.Awake(); cc = GetComponent<CharacterController>(); PickTarget(); }

        void PickTarget()
        {
            Vector2 r = Random.insideUnitCircle * wanderRadius;
            target = home + new Vector3(r.x, 0, r.y); waitT = Random.Range(.5f, 1.8f);
        }

        void SetAnim(string s) { if (anim != s) { anim = s; Anim(s); } }

        void Update()
        {
            if (dead || Game.Busy) return;
            float dt = Time.deltaTime;
            stunT -= dt;
            bool see = Player && DistToPlayer < noticeRange && Mathf.Abs(Player.transform.position.y - transform.position.y) < 3 && Player.State != PState.Dead;
            if (see && !chasing) { chasing = true; hopT = .35f; AudioManager.PlayAt("slime_move", transform.position, .7f, 1.3f); }
            if (!see && chasing && DistToPlayer > noticeRange * 1.4f) { chasing = false; PickTarget(); }
            Vector3 goal = chasing ? Player.transform.position : target;
            if (chasing && (goal - home).magnitude > wanderRadius * 3) goal = home + (goal - home).normalized * wanderRadius * 3;
            Vector3 to = Flat(goal - transform.position);
            float spd = chasing ? chaseSpeed : speed;
            Vector3 move = Vector3.zero;
            if (hopT > 0) { hopT -= dt; SetAnim("Idle"); }   // little surprised pause when noticing
            else if (!chasing && to.magnitude < .5f) { waitT -= dt; SetAnim("Idle"); if (waitT <= 0) PickTarget(); }
            else
            {
                Vector3 dir = to.normalized;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), dt * 6);
                move = transform.forward * spd;
                SetAnim("Walk");
                // don't walk off ledges
                Vector3 ahead = transform.position + transform.forward * .9f + Vector3.up * .5f;
                if (!Physics.Raycast(ahead, Vector3.down, 1.6f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) { move = Vector3.zero; if (!chasing) PickTarget(); }
            }
            vy = cc && cc.isGrounded ? -2 : vy - 30 * dt;
            if (cc && cc.enabled) cc.Move((move + Vector3.up * vy) * dt);
            else transform.position += move * dt;
        }

        protected override void OnReset() { chasing = false; PickTarget(); anim = ""; }
    }
}
