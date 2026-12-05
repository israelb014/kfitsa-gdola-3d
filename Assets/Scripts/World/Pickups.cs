using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    /// The short "big star" celebration: freeze, close-up camera, dance, jingle, banner.
    public static class StarCelebration
    {
        public static bool Running;
        public static void Play(BigStar star, bool isNew) => Game.I.StartCoroutine(Run(star, isNew));

        static IEnumerator Run(BigStar star, bool isNew)
        {
            Running = true; Game.Busy = true;
            var p = PlayerController.I;
            Vector3 pos = star.transform.position + Vector3.up * .9f;
            FX.StarBurst(pos);
            AudioManager.Play("star_collect", 1f);
            Haptics.Pulse(.6f, .8f, .35f);
            star.Consume();
            p.Lock(true);
            // wait until on the ground (or 1.2 s), so the dance happens on the floor
            float w = 0; while (!p.Grounded && w < 1.2f && p.State != PState.Swim) { w += Time.deltaTime; yield return null; }
            var anim = p.GetComponent<PlayerAnimator>();
            var cam = CelebrationCam.I;
            if (cam) cam.Begin(p.transform);
            AudioManager.Jingle("jingle_star", 4.6f);
            anim.Override("Dance", 3.4f);
            UIRoot.I.Hud.StarBanner(star.title, isNew, Game.Save.StarCount(Level.I ? Level.I.levelId : "L1"), Level.I ? Level.I.starsInLevel : 5);
            for (float t = 0; t < 3.4f; t += Time.deltaTime)
            {
                if (Mathf.Repeat(t, .5f) < Time.deltaTime) FX.Confetti(p.transform.position + Vector3.up * 2.5f, 12);
                yield return null;
            }
            if (cam) cam.End();
            anim.ClearOverride();
            p.Lock(false);
            Game.Busy = false; Running = false;
        }
    }
}
