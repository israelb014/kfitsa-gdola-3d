using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    /// Dragon fireball: lobbed arc, leaves a burning patch for a moment.
    public class Fireball : MonoBehaviour
    {
        Vector3 vel; bool landed; float life;
        const float G = 18f;
        public void Launch(Vector3 target, float time)
        {
            Vector3 d = target - transform.position;
            vel = new Vector3(d.x / time, (d.y + .5f * G * time * time) / time, d.z / time);
        }
        void Update()
        {
            float dt = Time.deltaTime; life += dt;
            if (!landed)
            {
                vel.y -= G * dt;
                Vector3 step = vel * dt;
                if (Physics.Raycast(transform.position, step.normalized, out var h, step.magnitude + .3f, Layers.WorldMask, QueryTriggerInteraction.Ignore))
                {
                    transform.position = h.point + Vector3.up * .1f; landed = true; life = 0;
                    AudioManager.PlayAt("boss_stomp", transform.position, .4f, 1.6f);
                    FX.Ring(transform.position, 2.4f, new Color(1, .6f, .2f)); FX.Sparks(transform.position, new Color(1, .6f, .2f), 10);
                }
                else transform.position += step;
                if (Time.frameCount % 2 == 0) FX.Fire(transform.position, 2);
            }
            else
            {
                if (Time.frameCount % 3 == 0) FX.Fire(transform.position + Random.insideUnitSphere * .4f, 1);
                transform.localScale = Vector3.one * Mathf.Lerp(1, 0, life / 2.2f);
                if (life > 2.2f) Destroy(gameObject);
            }
            if (life > 6) Destroy(gameObject);
            var p = PlayerController.I;
            if (p && (p.transform.position + Vector3.up * .7f - transform.position).sqrMagnitude < (landed ? .9f : .8f)) p.Hurt(transform.position);
        }
    }
}
