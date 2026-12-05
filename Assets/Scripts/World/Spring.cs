using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    /// Spring / bounce pad: launches the hero, squashes visibly.
    public class Spring : MonoBehaviour, ITouchable
    {
        public float up = 26f;
        public Vector3 push;
        public Transform visual;
        float squash;
        void Awake() { gameObject.layer = Layers.Trigger; }
        public void OnTouch(PlayerController p)
        {
            if (p.VVel > 1f && p.State == PState.Air) return;
            p.Spring(up, transform.TransformDirection(push));
            squash = 1; FX.Ring(transform.position + Vector3.up * .3f, 2, Color.white); Haptics.Medium();
        }
        void Update()
        {
            squash = Mathf.MoveTowards(squash, 0, Time.deltaTime * 4);
            if (visual) visual.localScale = new Vector3(1 + squash * .3f, 1 - squash * .45f + Mathf.Sin(squash * 20) * squash * .15f, 1 + squash * .3f);
        }
    }
}
