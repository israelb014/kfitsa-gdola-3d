using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    /// Ground-pound post: pound it into the ground to reveal a star or raise platforms.
    public class PoundSwitch : MonoBehaviour, IGroundPoundable
    {
        public string flagId = "";
        public string revealStar = "";
        public GameObject[] show;
        public Transform post;
        bool done;
        void Start()
        {
            if (!string.IsNullOrEmpty(flagId) && Game.Save.Flag(flagId)) { done = true; Apply(true); }
            else foreach (var g in show) if (g) g.SetActive(false);
        }
        public void OnGroundPound(PlayerController p)
        {
            if (done) return; done = true;
            if (!string.IsNullOrEmpty(flagId)) { Game.Save.SetFlag(flagId); Game.Save.Write(); }
            AudioManager.PlayAt("door_open", transform.position, 1f);
            AudioManager.Play("secret", .8f);
            FX.Ring(transform.position, 3, Color.white);
            Apply(false);
            if (!string.IsNullOrEmpty(revealStar)) foreach (var s in Object.FindObjectsByType<BigStar>(FindObjectsInactive.Include)) if (s.id == revealStar && !Game.Save.HasStar(s.id)) s.Reveal();
        }
        void Apply(bool instant)
        {
            if (post) post.localPosition = new Vector3(post.localPosition.x, -.45f, post.localPosition.z);
            foreach (var g in show) if (g) { g.SetActive(true); if (!instant) FX.Poof(g.transform.position, Color.white); }
        }
    }
}
