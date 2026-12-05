using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    /// Walk-in portal / door to another scene.
    public class Portal : MonoBehaviour, ITouchable
    {
        public string scene = "Level1";
        public string checkpoint = "";
        public int starsRequired;
        public string label = "";
        bool used;
        void Awake() { gameObject.layer = Layers.Trigger; }
        public void OnTouch(PlayerController p)
        {
            if (used || Game.Busy) return;
            if (Game.Save.stars.Count < starsRequired) { UIRoot.I?.Hud.Toast(Rtl.Fix($"צריך {starsRequired} כוכבים גדולים")); return; }
            used = true;
            Debug.Log($"Portal {name} -> {scene} touched at {p.transform.position}");
            AudioManager.Play("door_open", 1f);
            p.Lock(true);
            Game.Load(scene, checkpoint);
        }
    }
}
