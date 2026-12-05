using System.Collections.Generic;
using UnityEngine;

namespace Kfitsa3D
{
    /// Particle effects. One world-space system per effect type, emitting at any point (no pooling needed).
    /// Materials live in Resources/FX (created by the editor setup so builds include the shaders).
    public class FX : MonoBehaviour
    {
        static FX inst;
        readonly Dictionary<string, ParticleSystem> sys = new Dictionary<string, ParticleSystem>();
        static float Quality => QualitySettings.GetQualityLevel() == 0 ? .5f : QualitySettings.GetQualityLevel() == 1 ? .8f : 1f;

        static FX Get()
        {
            if (inst) return inst;
            var go = new GameObject("FX"); DontDestroyOnLoad(go); inst = go.AddComponent<FX>(); inst.Build();
            return inst;
        }

        static Material Mat(string n) => Resources.Load<Material>("FX/" + n);

        ParticleSystem Make(string name, string mat, System.Action<ParticleSystem> cfg, ParticleSystemRenderMode mode = ParticleSystemRenderMode.Billboard)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600; main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission; em.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.renderMode = mode; r.sharedMaterial = Mat(mat);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            if (mode == ParticleSystemRenderMode.HorizontalBillboard) r.alignment = ParticleSystemRenderSpace.World;
            cfg(ps);
            sys[name] = ps;
            return ps;
        }

        static ParticleSystem.MinMaxCurve Curve(params float[] kv)
        {
            var c = new AnimationCurve();
            for (int i = 0; i < kv.Length; i += 2) c.AddKey(kv[i], kv[i + 1]);
            return new ParticleSystem.MinMaxCurve(1, c);
        }

        static ParticleSystem.MinMaxGradient Fade(Color c)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0), new GradientColorKey(c, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(c.a, .1f), new GradientAlphaKey(c.a * .6f, .6f), new GradientAlphaKey(0, 1) });
            return new ParticleSystem.MinMaxGradient(g);
        }

        void Build()
        {
            Make("Dust", "Smoke", ps =>
            {
                var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.35f, .7f); m.startSpeed = new ParticleSystem.MinMaxCurve(.6f, 2.4f);
                m.startSize = new ParticleSystem.MinMaxCurve(.35f, .8f); m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); m.gravityModifier = -.05f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = .35f; sh.rotation = new Vector3(-90, 0, 0); sh.radiusThickness = 1;
                var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white);
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = Curve(0, .5f, .3f, 1f, 1, 1.25f);
                var vl = ps.limitVelocityOverLifetime; vl.enabled = true; vl.dampen = .12f; vl.limit = .2f;
                var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            });
            Make("Ring", "Ring", ps =>
            {
                var m = ps.main; m.startLifetime = .38f; m.startSpeed = 0; m.startSize = 1;
                var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white);
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = Curve(0, .25f, .4f, .8f, 1, 1f);
            }, ParticleSystemRenderMode.HorizontalBillboard);
            Make("Sparks", "Spark", ps =>
            {
                var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.25f, .5f); m.startSpeed = new ParticleSystem.MinMaxCurve(4f, 9f);
                m.startSize = new ParticleSystem.MinMaxCurve(.15f, .35f); m.gravityModifier = 1.2f; m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = .15f;
                var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white);
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = Curve(0, 1, 1, 0);
                var vl = ps.limitVelocityOverLifetime; vl.enabled = true; vl.dampen = .08f; vl.limit = 1;
            });
            Make("Twinkle", "Star", ps =>
            {
                var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.35f, .7f); m.startSpeed = new ParticleSystem.MinMaxCurve(1f, 3.5f);
                m.startSize = new ParticleSystem.MinMaxCurve(.2f, .5f); m.gravityModifier = -.1f; m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = .25f;
                var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white);
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = Curve(0, .2f, .2f, 1, 1, 0);
                var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-4, 4);
            });
            Make("Confetti", "Confetti", ps =>
            {
                var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f); m.startSpeed = new ParticleSystem.MinMaxCurve(5f, 11f);
                m.startSize = new ParticleSystem.MinMaxCurve(.12f, .25f); m.gravityModifier = .55f; m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
                var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(new Color(1, .3f, .4f), 0), new GradientColorKey(new Color(1, .85f, .2f), .33f), new GradientColorKey(new Color(.3f, .8f, 1), .66f), new GradientColorKey(new Color(.5f, 1, .4f), 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
                m.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 35; sh.radius = .3f; sh.rotation = new Vector3(-90, 0, 0);
                var vl = ps.limitVelocityOverLifetime; vl.enabled = true; vl.dampen = .06f; vl.limit = 2;
                var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-8, 8);
                var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white);
                var no = ps.noise; no.enabled = true; no.strength = .8f; no.frequency = .6f;
            });
            Make("Splash", "Droplet", ps =>
            {
                var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.4f, .8f); m.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f);
                m.startSize = new ParticleSystem.MinMaxCurve(.12f, .3f); m.gravityModifier = 1.6f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 30; sh.radius = .4f; sh.rotation = new Vector3(-90, 0, 0);
                var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(new Color(.85f, .95f, 1));
            });
            Make("Poof", "Smoke", ps =>
            {
                var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.4f, .8f); m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f);
                m.startSize = new ParticleSystem.MinMaxCurve(.6f, 1.3f); m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); m.gravityModifier = -.2f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = .4f;
                var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white);
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = Curve(0, .4f, .3f, 1, 1, 1.2f);
                var vl = ps.limitVelocityOverLifetime; vl.enabled = true; vl.dampen = .15f; vl.limit = .3f;
            });
            Make("Fire", "Fire", ps =>
            {
                var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.25f, .5f); m.startSpeed = new ParticleSystem.MinMaxCurve(.5f, 2f);
                m.startSize = new ParticleSystem.MinMaxCurve(.5f, 1.1f); m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); m.gravityModifier = -.4f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = .25f;
                var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(new Color(1, .95f, .6f), 0), new GradientColorKey(new Color(1, .5f, .1f), .5f), new GradientColorKey(new Color(.6f, .1f, .05f), 1) },
                    new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .1f), new GradientAlphaKey(0, 1) });
                var col = ps.colorOverLifetime; col.enabled = true; col.color = new ParticleSystem.MinMaxGradient(g);
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = Curve(0, .6f, 1, .1f);
            });
            Make("Glow", "Glow", ps =>
            {
                var m = ps.main; m.startLifetime = .5f; m.startSpeed = 0; m.startSize = 3;
                var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white);
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = Curve(0, .3f, .3f, 1, 1, 1.4f);
            });
            Make("Leaves", "Leaf", ps =>
            {
                var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.8f); m.startSpeed = new ParticleSystem.MinMaxCurve(1f, 3f);
                m.startSize = new ParticleSystem.MinMaxCurve(.15f, .3f); m.gravityModifier = .15f; m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = .6f;
                var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-3, 3);
                var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white);
                var no = ps.noise; no.enabled = true; no.strength = 1f; no.frequency = .5f;
            });
        }

        static void Emit(string n, Vector3 pos, int count, Color color, float sizeMul = 1, Vector3? vel = null)
        {
            var f = Get(); if (!f.sys.TryGetValue(n, out var ps)) return;
            count = Mathf.Max(1, Mathf.RoundToInt(count * Quality));
            var ep = new ParticleSystem.EmitParams { position = pos, applyShapeToPosition = true, startColor = color };
            if (sizeMul != 1) ep.startSize = ps.main.startSize.constantMax * sizeMul * Random.Range(.7f, 1f);
            if (vel.HasValue) ep.velocity = vel.Value;
            ps.Emit(ep, count);
        }

        static Color Ground(string tag) => tag == "Sand" ? new Color(.95f, .85f, .62f, .85f) : tag == "Stone" ? new Color(.85f, .85f, .88f, .8f) : new Color(.93f, .9f, .78f, .8f);

        public static void Dust(Vector3 p, int n = 6, string groundTag = "") => Emit("Dust", p + Vector3.up * .1f, n, Ground(groundTag));
        public static void DustBig(Vector3 p, string groundTag = "") { Emit("Dust", p + Vector3.up * .1f, 16, Ground(groundTag), 1.6f); }
        public static void Ring(Vector3 p, float size, Color c) => Emit("Ring", p + Vector3.up * .06f, 1, c, size);
        public static void Sparks(Vector3 p, Color c, int n = 12) => Emit("Sparks", p, n, c);
        public static void Twinkle(Vector3 p, Color c, int n = 8) => Emit("Twinkle", p, n, c);
        public static void CoinSparkle(Vector3 p) { Emit("Twinkle", p, 7, new Color(1, .9f, .35f)); Emit("Glow", p, 1, new Color(1, .85f, .3f, .7f), .4f); }
        public static void StarBurst(Vector3 p) { Emit("Twinkle", p, 40, new Color(1, .92f, .4f), 1.8f); Emit("Confetti", p, 60, Color.white); Emit("Glow", p, 1, new Color(1, .9f, .5f, .45f), .55f); Ring(p, 3, new Color(1, .95f, .6f)); }
        public static void Confetti(Vector3 p, int n = 50) => Emit("Confetti", p, n, Color.white);
        public static void Splash(Vector3 p, float strength) { Emit("Splash", p, Mathf.RoundToInt(10 + strength * 1.5f), Color.white); Ring(p, 2.5f, new Color(.9f, .97f, 1)); }
        public static void Poof(Vector3 p, Color c) { Emit("Poof", p, 12, c); Emit("Sparks", p, 8, new Color(1, .95f, .7f)); }
        public static void Fire(Vector3 p, int n = 3) => Emit("Fire", p, n, Color.white);
        public static void Glow(Vector3 p, Color c, float size) => Emit("Glow", p, 1, c, size);
        public static void Leaves(Vector3 p, int n = 10) => Emit("Leaves", p, n, new Color(.5f, .85f, .3f));
        public static void PoundShock(Vector3 p, string tag)
        {
            Ring(p, 4.5f, new Color(1, 1, 1, .9f)); Ring(p, 2.6f, new Color(1, .95f, .75f, .8f));
            Emit("Dust", p + Vector3.up * .1f, 22, Ground(tag), 1.5f);
            Emit("Sparks", p + Vector3.up * .2f, 10, new Color(1, .9f, .5f));
        }
    }
}
