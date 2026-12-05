using UnityEngine;

namespace Kfitsa3D.Side
{
    /// The 3D hero following the simulated body: animation state, 3/4 facing, squash and stretch, a face that blinks,
    /// smiles while running and gasps while falling, the big form, invulnerability flicker and the shield bubble.
    public class HeroView : MonoBehaviour
    {
        Hero h; Animator anim; Transform squash, turn, model;
        Renderer[] rends; GameObject bubble;
        Transform lidL, lidR; GameObject mSmile, mNeutral, mO;
        float s, sv;                     // squash spring: >0 stretched, <0 squashed
        float yaw = 125, blinkT = 2, blink, landT, spinT = -1, growT = -1, hurtT, scale = 1;
        string current; bool frozen, pole, dead, won; float lidClose;
        public static float BigScale = 1.58f;

        public static HeroView Create(Hero hero)
        {
            var go = new GameObject("HeroView");
            var v = go.AddComponent<HeroView>(); v.h = hero;
            v.squash = new GameObject("Squash").transform; v.squash.SetParent(go.transform, false);
            v.turn = new GameObject("Turn").transform; v.turn.SetParent(v.squash, false);
            var m = SideArt.Spawn("Hero", v.turn, Vector3.zero);
            m.transform.localPosition = Vector3.zero; m.transform.localRotation = Quaternion.identity;
            v.model = m.transform;
            v.anim = m.GetComponentInChildren<Animator>();
            v.rends = m.GetComponentsInChildren<Renderer>();
            v.lidL = Find(m.transform, "LidL"); v.lidR = Find(m.transform, "LidR");     // lid bones: +160° about local X closes the eye
            v.mSmile = Find(m.transform, "MouthSmile")?.gameObject; v.mNeutral = Find(m.transform, "MouthNeutral")?.gameObject; v.mO = Find(m.transform, "MouthO")?.gameObject;
            v.bubble = SideArt.Spawn("Bubble", go.transform, Vector3.zero);
            v.bubble.transform.localPosition = new Vector3(0, .6f, 0); v.bubble.SetActive(false);
            return v;
        }

        public static Transform Find(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var r = Find(c, n); if (r) return r; }
            return null;
        }

        void Play(string state, float fade = .08f, float speed = 1)
        {
            if (!anim) return;
            anim.speed = frozen ? 0 : speed;
            if (current == state) return;
            int hash = Animator.StringToHash(state);
            if (!anim.HasState(0, hash)) return;
            anim.CrossFadeInFixedTime(hash, fade); current = state;
        }

        public void Freeze(bool f) { frozen = f; if (anim) anim.speed = f ? 0 : 1; }
        public void Stretch() { s = .24f; sv = 0; }
        public void Squash(float k) { s = -Mathf.Lerp(.12f, .3f, k); sv = 0; landT = .12f; }
        public void Spin() { spinT = 0; }
        public void Grow() { growT = 0; }
        public void Hurt() { hurtT = .4f; }
        public void Die() { dead = true; }
        public void Win() { won = true; }
        public void Pole(bool on) { pole = on; }

        void LateUpdate()
        {
            if (lidClose <= 0) return;
            var r = Quaternion.Euler(lidClose * 160, 0, 0);
            if (lidL) lidL.localRotation *= r;
            if (lidR) lidR.localRotation *= r;
        }

        void Face(bool smile, bool o)
        {
            if (mSmile) mSmile.SetActive(smile && !o);
            if (mO) mO.SetActive(o);
            if (mNeutral) mNeutral.SetActive(!smile && !o);
        }

        public void Sync(float dt)
        {
            if (frozen) return;
            if (h.dead) dead = true; else if (dead && !h.dead) { dead = false; won = false; }
            // position
            transform.position = new Vector3(h.x, h.y, 0);
            // facing: 3/4 towards the camera, turning through the front
            float want = dead || won ? 180 : pole ? 90 : h.wallSliding ? (h.wallDir > 0 ? -125 : 125) : (h.facing > 0 ? 125 : 235);
            if (want < 0) want += 360;
            yaw = Mathf.MoveTowardsAngle(yaw, want, 900 * dt);
            turn.localRotation = Quaternion.Euler(0, yaw, 0);
            // ground-pound spin (a forward flip) and the run lean
            if (spinT >= 0) { spinT += dt; float k = Mathf.Clamp01(spinT / Tune.PoundHover); model.localRotation = Quaternion.Euler(k * 360, 0, 0); if (k >= 1) { spinT = -1; model.localRotation = Quaternion.identity; } }
            // scale: big form, growth flicker
            float target = h.big ? BigScale : 1;
            if (growT >= 0) { growT += dt; float k = Mathf.Clamp01(growT / .6f); scale = Mathf.Lerp(1, BigScale, Mathf.Round(k * 6) / 6f * (Mathf.Sin(k * 40) > 0 ? 1 : .8f)); if (k >= 1) growT = -1; }
            else scale = Mathf.MoveTowards(scale, target, dt * 3);
            // squash & stretch spring
            sv += (-s * 260 - sv * 18) * dt; s += sv * dt;
            float st = Mathf.Clamp(s + (h.grounded ? 0 : Mathf.Clamp(h.vy / 60f, -.06f, .1f)), -.35f, .35f);
            if (h.crouching) st = Mathf.Min(st, -.18f);
            squash.localScale = new Vector3(1 - st * .5f, 1 + st, 1 - st * .5f) * scale;
            // animation state
            landT -= dt; hurtT -= dt;
            float speed = Mathf.Abs(h.vx);
            if (dead) Play("Hit", .05f);
            else if (won) Play("Win", .15f);
            else if (pole) Play("Fall", .1f, .2f);
            else if (hurtT > 0) Play("Hit", .05f);
            else if (h.pounding) Play("GroundPound", .05f);
            else if (h.wallSliding) Play("WallJump", .08f, .3f);
            else if (!h.grounded) Play(h.vy > 0 ? "Jump" : "Fall", .1f);
            else if (h.crouching) Play("Crouch", .08f);
            else if (landT > 0) Play("Land", .04f);
            else if (h.skidding) Play("Skid", .06f);
            else if (speed > .4f) Play("Run", .12f, Mathf.Lerp(.55f, 1.5f, speed / Tune.RunSpeed));
            else Play("Idle", .18f);
            // face: blink, smile while running fast or winning, gasp while falling far or hurt
            blinkT -= dt;
            if (blinkT <= 0) { blink = .14f; blinkT = Random.Range(1.8f, 4.5f); }
            blink -= dt;
            lidClose = dead ? .45f : blink > 0 ? Mathf.Sin(Mathf.Clamp01(blink / .14f) * Mathf.PI) : won ? .25f : 0;
            bool falling = !h.grounded && h.vy < -9f && h.airTime > .35f && !h.pounding;
            Face(won || (h.grounded && speed > 6f) || h.vy > 12, falling || dead || hurtT > 0);
            // invulnerability flicker, shield bubble
            bool show = h.invuln <= 0 || dead || Mathf.Repeat(Time.time, .12f) > .05f;
            foreach (var r in rends) if (r) r.enabled = show;
            bubble.SetActive(h.shield && !dead);
            if (bubble.activeSelf) { bubble.transform.localScale = Vector3.one * (h.big ? 2.3f : 1.6f) * (1 + Mathf.Sin(Time.time * 5) * .03f); bubble.transform.localPosition = new Vector3(0, h.h * .5f, 0); }
            // dust behind a fast run
            if (h.grounded && speed > 7.5f && Random.value < dt * 10) FX.Dust(new Vector3(h.x - Mathf.Sign(h.vx) * .3f, h.y, -.2f), 1);
            if (h.wallSliding && Random.value < dt * 14) FX.Dust(new Vector3(h.x + h.wallDir * h.wdt * .5f, h.y + h.h * .6f, -.2f), 1);
        }
    }

    /// An enemy model following its simulated body, with walk/squash/shell/fly animation and dust behind it.
    public class EnemyView : MonoBehaviour
    {
        Enemy e; Animator anim; Transform turn; string current; float dustT, flatT;

        public static EnemyView Create(Enemy e, Transform parent)
        {
            string p = e.kind == 'e' ? "Slime" : e.kind == 'p' ? "SpikeSlime" : e.kind == 'n' ? "Snail" : e.kind == 'y' ? "Fly" : "Frog";
            var go = new GameObject("Enemy_" + e.kind); go.transform.SetParent(parent, false);
            var v = go.AddComponent<EnemyView>(); v.e = e;
            v.turn = new GameObject("Turn").transform; v.turn.SetParent(go.transform, false);
            var m = SideArt.Spawn(p, v.turn, Vector3.zero); m.transform.localPosition = Vector3.zero; m.transform.localRotation = Quaternion.identity;
            v.anim = m.GetComponentInChildren<Animator>();
            v.Sync(0, false);
            return v;
        }

        void Play(string s, float speed = 1)
        {
            if (!anim) return;
            anim.speed = speed;
            if (current == s) return;
            int h = Animator.StringToHash(s);
            if (!anim.HasState(0, h)) return;
            anim.CrossFadeInFixedTime(h, .1f); current = s;
        }

        public void Sync(float dt, bool reduced)
        {
            transform.position = new Vector3(e.x, e.y, 0);
            float yaw = e.dir > 0 ? 125 : 235;
            if (e.flying) { turn.localRotation = Quaternion.Euler(0, yaw, 180 + e.t * 400); return; }
            if (!e.alive)
            {
                flatT += dt;
                turn.localScale = new Vector3(1.25f, Mathf.Lerp(1, .3f, flatT * 10), 1.25f);
                Play("Squashed");
                return;
            }
            turn.localRotation = Quaternion.Slerp(turn.localRotation, Quaternion.Euler(0, yaw, 0), dt * 10);
            switch (e.kind)
            {
                case 'n': Play(e.state > 0 ? "Shell" : "Walk", e.state == 2 ? 2 : 1); if (e.state == 2) turn.localRotation = Quaternion.Euler(0, Time.time * 900, 0); break;
                case 'y': Play("Fly"); break;
                case 'j': Play(e.grounded ? "Idle" : "Jump"); break;
                default: Play("Walk", 1.2f); break;
            }
            // squash-and-stretch waddle and dust puffs while walking
            if (e.kind == 'e' || e.kind == 'p') { float k = Mathf.Sin(Time.time * 12 + e.id) * .06f; turn.localScale = new Vector3(1 - k, 1 + k, 1 - k); }
            dustT -= dt;
            if (e.grounded && e.kind != 'y' && (e.kind != 'n' || e.state != 1) && dustT <= 0)
            {
                dustT = reduced ? .6f : .28f;
                FX.Dust(new Vector3(e.x - e.dir * .35f, e.y, -.15f), 1);
            }
        }
    }
}
