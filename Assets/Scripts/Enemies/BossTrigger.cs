using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    /// Trigger that wakes the boss when the hero steps into the arena.
    public class BossTrigger : MonoBehaviour, ITouchable
    {
        public DragonBoss boss;
        void Awake() { gameObject.layer = Layers.Trigger; }
        public void OnTouch(PlayerController p) { if (boss && boss.gameObject.activeSelf) boss.StartFight(); }
    }
}
