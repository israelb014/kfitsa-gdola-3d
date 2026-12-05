using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    public class Heart : MonoBehaviour, ITouchable
    {
        bool taken;
        void Awake() { gameObject.layer = Layers.Trigger; }
        void Update() { transform.Rotate(0, 90 * Time.deltaTime, 0, Space.World); }
        public void OnTouch(PlayerController p)
        {
            if (taken || p.Health >= p.maxHealth) return;
            taken = true; p.Heal(1);
            AudioManager.Play("heart", .9f); FX.Twinkle(transform.position + Vector3.up * .4f, new Color(1, .4f, .5f), 10);
            Destroy(gameObject);
        }
    }
}
