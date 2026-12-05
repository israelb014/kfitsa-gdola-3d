using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    /// Damages the hero on contact (spikes, fire, thorns).
    public class Hazard : MonoBehaviour, IPlayerHazard
    {
        public int damage = 1;
        public bool instantKill;
        void Awake() { if (GetComponent<Collider>()) GetComponent<Collider>().isTrigger = true; gameObject.layer = Layers.Trigger; }
        public void OnPlayerTouch(PlayerController p)
        {
            if (instantKill) p.Die(true);
            else p.Hurt(transform.position, damage);
        }
    }
}
