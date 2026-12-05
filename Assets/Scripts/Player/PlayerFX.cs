using UnityEngine;

namespace Kfitsa3D
{
    /// Sound, particles, rumble and camera shake for every hero action. Called by PlayerController.
    public class PlayerFX : MonoBehaviour
    {
        PlayerController pc;
        AudioSource wallLoop;
        bool skidding; float skidDustT;
        TrailRenderer trail;

        void Awake()
        {
            pc = GetComponent<PlayerController>();
            var t = new GameObject("Trail"); t.transform.SetParent(transform, false); t.transform.localPosition = new Vector3(0, .7f, 0);
            trail = t.AddComponent<TrailRenderer>();
            trail.time = .22f; trail.minVertexDistance = .1f; trail.widthMultiplier = .55f;
            trail.widthCurve = AnimationCurve.EaseInOut(0, 1, 1, 0);
            trail.sharedMaterial = Resources.Load<Material>("FX/Trail");
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(.7f, .95f, 1), 1) }, new[] { new GradientAlphaKey(.55f, 0), new GradientAlphaKey(0, 1) });
            trail.colorGradient = g; trail.emitting = false;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        Vector3 Feet => transform.position;

        void Update()
        {
            if (skidding)
            {
                skidDustT -= Time.deltaTime;
                if (skidDustT <= 0) { skidDustT = .05f; FX.Dust(Feet + pc.Facing * .3f, 2, pc.GroundTag); }
            }
            var s = pc.State;
            trail.emitting = s == PState.Dive || s == PState.Roll || (s == PState.Air && (pc.Air == AirKind.LongJump || pc.Air == AirKind.Jump3 || pc.Air == AirKind.Backflip || pc.Air == AirKind.SideFlip)) || s == PState.PoundFall;
            if (wallLoop) wallLoop.volume = Mathf.Lerp(wallLoop.volume, s == PState.WallSlide && pc.StateTime > .15f ? .6f * Vol : 0, Time.deltaTime * 10);
            if (s == PState.WallSlide && pc.StateTime > .15f && Time.frameCount % 5 == 0) FX.Dust(transform.position + Vector3.up * 1.1f - pc.WallNormal * .3f, 1, "Stone");
        }

        static float Vol => Game.Save != null ? Game.Save.settings.sfx : 1;

        public void Jump(AirKind k)
        {
            switch (k)
            {
                case AirKind.Jump1: AudioManager.Play("jump_1", .8f); break;
                case AirKind.Jump2: AudioManager.Play("jump_2", .85f); break;
                case AirKind.Jump3: AudioManager.Play("jump_3", .9f); AudioManager.Play("spin", .5f, 1.1f); FX.Twinkle(Feet + Vector3.up * .3f, Color.white, 6); break;
                case AirKind.LongJump: AudioManager.Play("long_jump", .9f); break;
                case AirKind.Backflip: AudioManager.Play("backflip", .9f); break;
                case AirKind.SideFlip: AudioManager.Play("side_flip", .9f); break;
                case AirKind.WallJump: AudioManager.Play("wall_jump", .9f); FX.Dust(transform.position + Vector3.up * .8f, 6, "Stone"); break;
                case AirKind.PoundJump: AudioManager.Play("jump_3", .9f, 1.1f); FX.Ring(Feet, 2.5f, Color.white); break;
                case AirKind.RollJump: AudioManager.Play("jump_2", .8f, 1.1f); break;
                case AirKind.Spring: AudioManager.Play("bounce_pad", .9f); break;
                default: AudioManager.Play("jump_1", .7f); break;
            }
            if (pc.Grounded || k != AirKind.WallJump) FX.Dust(Feet, k == AirKind.Jump3 || k == AirKind.LongJump ? 10 : 5, pc.GroundTag);
            if (k == AirKind.Jump3 || k == AirKind.Backflip || k == AirKind.SideFlip || k == AirKind.LongJump) Haptics.Light();
        }

        public void Land(float fallSpeed, string tag)
        {
            if (fallSpeed > 22) { AudioManager.Play("land_hard", .9f); FX.DustBig(Feet, tag); FX.Ring(Feet, 2.6f, new Color(1, 1, 1, .7f)); Haptics.Medium(); CameraRig.Shake(.12f); }
            else if (fallSpeed > 6) { AudioManager.Play("land_soft", .8f); FX.Dust(Feet, 8, tag); FX.Ring(Feet, 1.5f, new Color(1, 1, 1, .5f)); Haptics.Light(); }
            else AudioManager.Play("land_soft", .4f);
        }

        public void Footstep(string tag, float speed)
        {
            AudioManager.Play(tag == "Stone" ? "step_stone" : "step_grass", Mathf.Lerp(.25f, .5f, speed / 10f));
            if (speed > 6) FX.Dust(Feet, 1, tag);
        }

        public void Skid(bool on)
        {
            if (on && !skidding) { AudioManager.Play("skid", .8f); Haptics.Light(); }
            skidding = on;
        }

        public void WallSlide(bool on)
        {
            if (on && !wallLoop) { wallLoop = AudioManager.Loop("wall_slide", transform, 0); }
            if (on) Haptics.Light();
        }

        public void LedgeGrab() { AudioManager.Play("ledge_grab", .8f); Haptics.Light(); }
        public void Climb() => AudioManager.Play("ledge_climb", .8f);
        public void PoundSpin() { AudioManager.Play("ground_pound_spin", .9f); FX.Twinkle(transform.position + Vector3.up * .8f, Color.white, 6); }

        public void PoundLand(string tag)
        {
            AudioManager.Play("ground_pound_land", 1f);
            FX.PoundShock(Feet, tag);
            Haptics.Heavy();
            CameraRig.Shake(.32f);
        }

        public void Dive() { AudioManager.Play("dive", .9f); Haptics.Light(); }
        public void BellyLand(string tag) { AudioManager.Play("land_soft", .8f); FX.Dust(Feet + pc.Facing * .5f, 10, tag); }
        public void Roll() { AudioManager.Play("roll", .8f); FX.Dust(Feet, 6, pc.GroundTag); }
        public void Punch() => AudioManager.Play("punch", .7f);
        public void PunchHit(Vector3 p) { FX.Sparks(p, new Color(1, .9f, .5f), 10); CameraRig.Shake(.08f); }
        public void Splash(Vector3 p, float speed) { AudioManager.Play("splash", Mathf.Clamp(speed / 20f, .4f, 1f)); FX.Splash(new Vector3(p.x, pc.WaterSurface, p.z), speed); }
        public void Hurt() { AudioManager.Play("hurt", 1f); CameraRig.Shake(.25f); FX.Sparks(transform.position + Vector3.up, new Color(1, .4f, .3f), 10); }
        public void Bonk() { AudioManager.Play("enemy_hit", .8f, .8f); FX.Twinkle(transform.position + Vector3.up * 1.4f, Color.white, 8); CameraRig.Shake(.15f); }
        public void Die(bool fell) { AudioManager.Play(fell ? "water_out" : "death", .9f); Haptics.Heavy(); }
        public void Stomp(Vector3 p) { AudioManager.Play("stomp", 1f); FX.Ring(p, 2f, Color.white); CameraRig.Shake(.1f); }
    }
}
