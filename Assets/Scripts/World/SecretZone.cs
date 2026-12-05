using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    /// Entering reveals the secret area: chime, toast, saved flag, optional objects shown.
    public class SecretZone : MonoBehaviour, ITouchable
    {
        public string flagId = "L1_secret";
        public GameObject[] reveal;
        public GameObject[] hide;
        void Awake() { gameObject.layer = Layers.Trigger; GetComponent<Collider>().isTrigger = true; }
        void Start() { if (Game.Save.Flag(flagId)) Apply(); }
        void Apply()
        {
            foreach (var g in reveal) if (g) g.SetActive(true);
            foreach (var g in hide) if (g) g.SetActive(false);
        }
        public void OnTouch(PlayerController p)
        {
            if (Game.Save.Flag(flagId)) return;
            Game.Save.SetFlag(flagId); Game.Save.Write();
            AudioManager.Play("secret", 1f);
            UIRoot.I?.Hud.Toast(Rtl.Fix("מצאת אזור סודי!"));
            FX.Twinkle(p.transform.position + Vector3.up, new Color(.6f, .9f, 1), 20);
            Apply();
        }
    }
}
