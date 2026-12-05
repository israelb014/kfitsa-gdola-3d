using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    /// Base enemy: stompable from above, hurts the hero from the side, dies with a poof and coins.
    public abstract class Enemy : MonoBehaviour, IStompable, IPlayerHazard, IPunchable, IGroundPoundable
    {
        public int hp = 1;
        public int coinDrop = 2;
        public GameObject coinPrefab;
        public Animator animator;
        public Collider body;
        protected bool dead;
        protected Vector3 home; protected Quaternion homeRot;
        protected float stunT;

        public virtual bool Stompable => !dead;
        public Bounds StompBounds => body ? body.bounds : new Bounds(transform.position, Vector3.one);

        protected virtual void Awake()
        {
            home = transform.position; homeRot = transform.rotation;
            if (!body) body = GetComponentInChildren<Collider>();
            gameObject.layer = Layers.Enemy;
            foreach (var c in GetComponentsInChildren<Collider>()) c.gameObject.layer = Layers.Enemy;
            if (!animator) animator = GetComponentInChildren<Animator>();
        }

        public virtual void OnStomp(PlayerController p) => Damage(1, p.transform.position, true);
        public virtual void OnPunch(PlayerController p, Vector3 dir) => Damage(1, p.transform.position, false);
        public virtual void OnGroundPound(PlayerController p) => Damage(hp, p.transform.position, true);
        public virtual void OnPlayerTouch(PlayerController p) { if (!dead && stunT <= 0) p.Hurt(transform.position); }

        protected virtual void Damage(int n, Vector3 from, bool fromAbove)
        {
            if (dead) return;
            hp -= n;
            AudioManager.PlayAt("enemy_hit", transform.position, .9f);
            if (hp <= 0) StartCoroutine(Die(fromAbove));
        }

        protected virtual IEnumerator Die(bool squashed)
        {
            dead = true;
            AudioManager.PlayAt(squashed ? "stomp" : "enemy_die", transform.position, .9f);
            if (animator) animator.CrossFadeInFixedTime("Death", .05f);
            float t = 0; Vector3 s = transform.localScale;
            while (t < .25f)
            {
                t += Time.deltaTime;
                transform.localScale = squashed ? new Vector3(s.x * (1 + t * 2), s.y * Mathf.Lerp(1, .15f, t / .25f), s.z * (1 + t * 2)) : s * (1 - t * 2);
                yield return null;
            }
            FX.Poof(transform.position + Vector3.up * .5f, new Color(.85f, .8f, 1f));
            AudioManager.PlayAt("enemy_die", transform.position, .7f);
            for (int i = 0; i < coinDrop && coinPrefab; i++)
            {
                var c = Instantiate(coinPrefab, transform.position + Vector3.up * .6f, Quaternion.identity).GetComponent<Coin>();
                float a = Random.value * 6.28f; c.Launch(new Vector3(Mathf.Cos(a) * 2.5f, 8f, Mathf.Sin(a) * 2.5f));
            }
            gameObject.SetActive(false);
        }

        /// Enemies come back when the hero respawns (like most 3D platformers).
        public virtual void OnPlayerRespawn()
        {
            StopAllCoroutines();
            transform.SetPositionAndRotation(home, homeRot);
            transform.localScale = Vector3.one * baseScale;
            hp = maxHp; dead = false; gameObject.SetActive(true);
            OnReset();
        }
        protected float baseScale = 1; protected int maxHp = 1;
        protected virtual void Start() { baseScale = transform.localScale.x; maxHp = hp; }
        protected virtual void OnReset() { }

        protected static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
        protected PlayerController Player => PlayerController.I;
        protected float DistToPlayer => Player ? Vector3.Distance(Flat(Player.transform.position), Flat(transform.position)) : 999;
        protected void Anim(string s, float fade = .15f) { if (animator) animator.CrossFadeInFixedTime(s, fade); }
    }
}
