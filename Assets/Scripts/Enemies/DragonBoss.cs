using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    /// Mini-boss: a dragon in the arena at the end of the level. Three phases:
    /// circles and spits fireballs, then dives to the ground and gets dizzy — stomp or ground-pound its head.
    public class DragonBoss : Enemy
    {
        public Transform arenaCenter;
        public float arenaRadius = 11f;
        public GameObject fireballPrefab;
        public BigStar rewardStar;
        public string defeatedFlag = "L1_boss";
        public GameObject[] barriers;           // close the arena during the fight
        public System.Action Defeated;
        enum Phase { Waiting, Intro, Circling, Diving, Dizzy, Recover, Dead }
        Phase phase = Phase.Waiting;
        float t, angle, shots; int volley;
        Vector3 diveTarget; Vector3 startPos;
        public bool Active => phase != Phase.Waiting && phase != Phase.Dead;
        public bool Dizzy => phase == Phase.Dizzy;
        const float GroundOffset = 1.45f;   // root height above the floor when landed (model hangs below the root)
        public int MaxHp => 3;
        public int Hp => hp;

        public override bool Stompable => phase == Phase.Dizzy;

        protected override void Start()
        {
            base.Start();
            startPos = transform.position;
            if (Game.Save.Flag(defeatedFlag)) { phase = Phase.Dead; gameObject.SetActive(false); if (rewardStar) rewardStar.hiddenUntilRevealed = false; return; }
            foreach (var b in barriers) if (b) b.SetActive(false);
            Anim("Flying", 0);
        }

        public void StartFight()
        {
            if (phase != Phase.Waiting) return;
            StartCoroutine(Intro());
        }

        IEnumerator Intro()
        {
            phase = Phase.Intro; Game.Busy = true;
            foreach (var b in barriers) if (b) { b.SetActive(true); FX.Poof(b.transform.position, Color.white); }
            AudioManager.Music("boss", .6f);
            var cam = CelebrationCam.I;
            if (cam) cam.Look(arenaCenter.position + (Player.transform.position - arenaCenter.position).normalized * 6 + Vector3.up * 3.5f, transform.position);
            Anim("Attack", .1f);
            AudioManager.PlayAt("boss_roar", transform.position, 1f);
            CameraRig.Shake(.4f); Haptics.Heavy();
            UIRoot.I.Hud.BossBar(true, Rtl.Fix("דרקוני הבלבולי"), 1);
            yield return new WaitForSeconds(2.2f);
            if (cam) cam.End();
            Game.Busy = false;
            phase = Phase.Circling; t = 0; Anim("Flying", .2f);
        }

        void Update()
        {
            if (phase == Phase.Waiting || phase == Phase.Intro || phase == Phase.Dead || Game.Busy && phase != Phase.Diving) return;
            float dt = Time.deltaTime; t += dt; stunT -= dt;
            Vector3 c = arenaCenter.position;
            switch (phase)
            {
                case Phase.Circling:
                {
                    float speed = 0.55f + (MaxHp - hp) * .15f;
                    angle += dt * speed;
                    Vector3 p = c + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * arenaRadius + Vector3.up * (6.5f + Mathf.Sin(t * 1.7f) * .8f);
                    transform.position = Vector3.Lerp(transform.position, p, dt * 3);
                    if (Player) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(Flat(Player.transform.position - transform.position)), dt * 4);
                    shots -= dt;
                    if (shots <= 0 && volley < 3 + (MaxHp - hp))
                    {
                        shots = 1.1f - (MaxHp - hp) * .15f; volley++;
                        StartCoroutine(Spit());
                    }
                    if (volley >= 3 + (MaxHp - hp) && shots <= 0) { phase = Phase.Diving; t = 0; diveTarget = Player ? Player.transform.position : c; diveTarget.y = c.y; Anim("Attack2", .1f); AudioManager.PlayAt("boss_roar", transform.position, .8f, 1.2f); }
                    break;
                }
                case Phase.Diving:
                {
                    float k = Mathf.Clamp01(t / 1.1f);
                    Vector3 from = transform.position;
                    transform.position = Vector3.Lerp(from, diveTarget + Vector3.up * GroundOffset, k * k * .35f + dt * 2.5f);
                    if (k >= 1 || transform.position.y - c.y < GroundOffset + .2f)
                    {
                        transform.position = new Vector3(transform.position.x, c.y + GroundOffset, transform.position.z);
                        phase = Phase.Dizzy; t = 0;
                        AudioManager.PlayAt("boss_stomp", transform.position, 1f);
                        FX.PoundShock(transform.position - Vector3.up * GroundOffset, ""); CameraRig.Shake(.45f); Haptics.Heavy();
                        // shock ring hurts when close (jump over it)
                        if (Player && Player.Grounded && DistToPlayer < 3.2f) Player.Hurt(transform.position);
                        Anim("Hit", .1f);
                    }
                    break;
                }
                case Phase.Dizzy:
                    if (Time.frameCount % 10 == 0) FX.Twinkle(transform.position + Vector3.up * 2.4f, new Color(1, 1, .6f), 2);
                    if (t > 3.4f - (MaxHp - hp) * .4f) { phase = Phase.Recover; t = 0; Anim("Flying", .2f); AudioManager.PlayAt("boss_roar", transform.position, .6f, 1.3f); }
                    break;
                case Phase.Recover:
                    transform.position += Vector3.up * dt * 5;
                    if (t > 1.2f) { phase = Phase.Circling; volley = 0; shots = .8f; t = 0; }
                    break;
            }
        }

        IEnumerator Spit()
        {
            Anim("Attack", .05f);
            yield return new WaitForSeconds(.35f);
            if (!fireballPrefab || !Player || phase != Phase.Circling) yield break;
            AudioManager.PlayAt("boss_fireball", transform.position, .9f);
            Vector3 mouth = transform.position + transform.forward * 1.6f + Vector3.up * .6f;
            var fb = Instantiate(fireballPrefab, mouth, Quaternion.identity).GetComponent<Fireball>();
            Vector3 lead = Player.transform.position + Player.HVel * .5f;
            fb.Launch(lead, 1.25f);
            yield return new WaitForSeconds(.4f);
            Anim("Flying", .2f);
        }

        public override void OnPlayerTouch(PlayerController p)
        {
            if (phase == Phase.Dizzy || phase == Phase.Dead || phase == Phase.Waiting || phase == Phase.Intro) return;
            p.Hurt(transform.position);
        }

        public override void OnStomp(PlayerController p) { if (phase == Phase.Dizzy) Hit(); }
        public override void OnGroundPound(PlayerController p) { if (phase == Phase.Dizzy) Hit(); }
        public override void OnPunch(PlayerController p, Vector3 dir) { if (phase == Phase.Dizzy) { AudioManager.PlayAt("enemy_hit", transform.position, .6f); } }

        void Hit()
        {
            hp--;
            AudioManager.PlayAt("boss_hit", transform.position, 1f);
            FX.Sparks(transform.position + Vector3.up * 2, new Color(1, .8f, .3f), 24);
            CameraRig.Shake(.35f); Haptics.Heavy();
            UIRoot.I.Hud.BossBar(true, null, hp / (float)MaxHp);
            if (hp <= 0) { StartCoroutine(Defeat()); return; }
            phase = Phase.Recover; t = 0; Anim("Hit", .05f);
            PlayerController.I.Bounce(true, 16);
        }

        IEnumerator Defeat()
        {
            phase = Phase.Dead; dead = true;
            PlayerController.I.Bounce(true, 14);
            Game.Busy = true;
            Anim("Death", .1f);
            AudioManager.Music(null, .5f);
            AudioManager.PlayAt("boss_roar", transform.position, 1f, .8f);
            var cam = CelebrationCam.I;
            if (cam) cam.Look(transform.position + (Player.transform.position - transform.position).normalized * 7 + Vector3.up * 3, transform.position + Vector3.up);
            for (int i = 0; i < 6; i++) { FX.Poof(transform.position + Random.insideUnitSphere * 1.5f + Vector3.up, Color.white); AudioManager.PlayAt("boss_explode", transform.position, .7f); CameraRig.Shake(.2f); yield return new WaitForSeconds(.3f); }
            AudioManager.Jingle("jingle_clear", 4);
            UIRoot.I.Hud.BossBar(false, null, 0);
            Game.Save.SetFlag(defeatedFlag); Game.Save.Write();
            foreach (var b in barriers) if (b) { FX.Poof(b.transform.position, Color.white); b.SetActive(false); }
            for (int i = 0; i < 10 && coinPrefab; i++)
            {
                var co = Instantiate(coinPrefab, transform.position + Vector3.up, Quaternion.identity).GetComponent<Coin>();
                float a = i * .628f; co.Launch(new Vector3(Mathf.Cos(a) * 4, 10, Mathf.Sin(a) * 4));
            }
            transform.localScale = Vector3.zero;
            yield return new WaitForSeconds(1f);
            if (rewardStar) { rewardStar.transform.position = arenaCenter.position; rewardStar.Reveal(); }
            if (cam) cam.End();
            Game.Busy = false;
            AudioManager.Music(Level.I ? Level.I.music : "level", 2f);
            Defeated?.Invoke();
            gameObject.SetActive(false);
        }

        public override void OnPlayerRespawn() => PlayerRespawned();

        public void PlayerRespawned()
        {
            if (phase == Phase.Dead || phase == Phase.Waiting) return;
            StopAllCoroutines();
            hp = MaxHp; phase = Phase.Waiting; transform.position = startPos; t = 0; volley = 0;
            foreach (var b in barriers) if (b) b.SetActive(false);
            UIRoot.I.Hud.BossBar(false, null, 0);
            AudioManager.Music(Level.I ? Level.I.music : "level", 1f);
            Anim("Flying", .1f);
        }
    }
}
