using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kfitsa3D.Side
{
    /// The magic-flower moment: the sky turns to the magic sky, the colours shift purple-turquoise, blocks lift and
    /// sway, glowing cubes swirl in the air, a glowing path appears, the music changes and a big star waits at the end.
    public class MagicDirector : MonoBehaviour
    {
        LevelRunner run; float k, target; public bool On => k > .001f;
        Volume vol; Light sun; Color sunColor; float sunIntensity; Color ambSky, ambEq, ambGround;
        readonly List<Transform> swirl = new List<Transform>(); Transform swirlRoot;
        float pathShow; bool active;

        public void Init(LevelRunner r)
        {
            run = r;
            foreach (var v in FindObjectsByType<Volume>(FindObjectsSortMode.None)) if (v.name == "MagicVolume") vol = v;
            if (vol) vol.weight = 0;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) { sun = l; sunColor = l.color; sunIntensity = l.intensity; }
            ambSky = RenderSettings.ambientSkyColor; ambEq = RenderSettings.ambientEquatorColor; ambGround = RenderSettings.ambientGroundColor;
        }

        public void Begin()
        {
            active = true; target = 1; pathShow = 0;
            var f = run.flowerView;
            if (f) { FX.StarBurst(f.position + Vector3.up * .5f); f.gameObject.SetActive(false); }
            AudioManager.Play("star_appear", 1f); AudioManager.Play("secret", .8f, 1.2f);
            AudioManager.Music("magic", .8f);
            run.cam.Shake(run.Reduced ? .05f : .2f);
            run.hud.Banner("פרח הקסם!", 1.8f);
            run.hud.MagicTimer(true);
            if (run.magicStarView) { run.magicStarView.gameObject.SetActive(true); FX.Twinkle(run.magicStarView.position, new Color(1, .9f, .5f), 30); }
            BuildSwirl();
            Haptics.SetLightBar(new Color(.7f, .3f, 1f));
            Haptics.Pulse(.4f, .7f, .3f);
        }

        public void StarTaken()
        {
            var s = run.magicStarView;
            if (s) { FX.StarBurst(s.position); FX.Confetti(s.position, 80); s.gameObject.SetActive(false); }
            AudioManager.Jingle("jingle_star");
            run.hud.Popup(s ? s.position + Vector3.up : Vector3.zero, "5000", true);
            run.hud.Toast("כוכב הקסם!");
            run.cam.Shake(run.Reduced ? .05f : .25f);
        }

        public void End()
        {
            target = 0; active = false;
            run.hud.MagicTimer(false);
            AudioManager.Music("level", 1.2f);
            if (run.magicStarView) run.magicStarView.gameObject.SetActive(false);
            Haptics.SetLightBar(new Color(.2f, .9f, .45f));
        }

        public void ForceEnd()
        {
            if (!run.world.magicOn) { target = 0; active = false; run.hud.MagicTimer(false); }
            // a death during the magic: the flower is used up; the world's magicDone stays as it was
            if (run.flowerView) run.flowerView.gameObject.SetActive(!run.world.magicDone && !run.world.magicOn);
        }

        void BuildSwirl()
        {
            if (swirlRoot) return;
            swirlRoot = new GameObject("MagicSwirl").transform;
            var box = MeshKit.RoundedBox(.12f, 3);
            var mat = SideArt.Mat("MagicCube");
            int n = run.Reduced ? 10 : 22;
            for (int i = 0; i < n; i++)
            {
                var o = SideArt.MeshObject("Cube", swirlRoot, box, mat, Vector3.zero, false);
                o.transform.localScale = Vector3.one * Random.Range(.35f, .8f);
                swirl.Add(o.transform);
            }
        }

        /// How far block i is lifted right now (0 outside the magic).
        public float Float(int i) => k <= 0 ? 0 : k * (.22f + Mathf.Sin(Time.time * 1.7f + i * 1.31f) * .16f);
        public Quaternion Swirl(int i) => k <= 0 ? Quaternion.identity : Quaternion.Euler(Mathf.Sin(Time.time * 1.3f + i) * 14 * k, Mathf.Sin(Time.time * .9f + i * 2.1f) * 25 * k, Mathf.Sin(Time.time * 1.1f + i * .7f) * 12 * k);

        void Update()
        {
            if (!run) return;
            k = Mathf.MoveTowards(k, target, Time.deltaTime / (target > k ? .9f : 1.6f));
            float e = Mathf.SmoothStep(0, 1, k);
            run.backdrop?.SetMagic(e, new Color(.62f, .5f, 1f), new Color(.38f, .62f, .9f));
            if (vol) vol.weight = e;
            if (sun) { sun.color = Color.Lerp(sunColor, new Color(.8f, .65f, 1f), e); sun.intensity = Mathf.Lerp(sunIntensity, sunIntensity * .85f, e); }
            RenderSettings.ambientSkyColor = Color.Lerp(ambSky, new Color(.55f, .45f, .95f), e);
            RenderSettings.ambientEquatorColor = Color.Lerp(ambEq, new Color(.35f, .55f, .75f), e);
            RenderSettings.ambientGroundColor = Color.Lerp(ambGround, new Color(.3f, .2f, .45f), e);
            // the glowing path builds itself plank by plank
            var paths = run.pathViews;
            if (active) pathShow += Time.deltaTime * 14; else pathShow -= Time.deltaTime * 20;
            pathShow = Mathf.Clamp(pathShow, 0, paths.Count + 1);
            for (int i = 0; i < paths.Count; i++)
            {
                bool show = i < pathShow && (run.world.magicOn || !active && i < pathShow);
                var p = paths[i];
                if (show != p.gameObject.activeSelf) { p.gameObject.SetActive(show); if (show) FX.Twinkle(p.position, new Color(.7f, 1, 1), 3); }
                if (show) p.localScale = new Vector3(1, 1 + Mathf.Sin(Time.time * 3 + i) * .06f, 1);
            }
            bool blink = run.world.magicOn && run.world.magicT < 4 && run.world.magicT > 0;   // warns that the path is about to go
            foreach (var p in paths) p.GetComponent<Renderer>().enabled = !blink || Mathf.Repeat(Time.time, .25f) > .08f;
            // swirling cubes around the view
            if (swirlRoot)
            {
                swirlRoot.gameObject.SetActive(e > .01f);
                var c = run.cam.Center;
                for (int i = 0; i < swirl.Count; i++)
                {
                    float a = Time.time * (.25f + (i % 5) * .05f) + i * 2.4f;
                    float rx = 9 + (i % 4) * 2.5f, ry = 3.5f + (i % 3) * 1.4f;
                    swirl[i].position = new Vector3(c.x + Mathf.Cos(a) * rx, c.y + 1 + Mathf.Sin(a * 1.3f) * ry, 3 + (i % 6) * 1.6f);
                    swirl[i].rotation = Quaternion.Euler(a * 70, a * 110, a * 40);
                    swirl[i].localScale = Vector3.one * (.35f + (i % 4) * .14f) * e;
                }
            }
            if (run.magicStarView && run.magicStarView.gameObject.activeSelf)
            {
                run.magicStarView.rotation = Quaternion.Euler(0, Time.time * 140, 0);
                run.magicStarView.localScale = Vector3.one * (1.6f + Mathf.Sin(Time.time * 4) * .1f);
                if (Random.value < Time.deltaTime * 8) FX.Twinkle(run.magicStarView.position, new Color(1, .9f, .5f), 1);
            }
            if (run.world.magicOn) run.hud.MagicFill(run.world.magicT / Tune.MagicSeconds);
        }
    }
}
