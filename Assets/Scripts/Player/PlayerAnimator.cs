using UnityEngine;

namespace Kfitsa3D
{
    /// Drives the hero's Animator from the controller state, plus procedural motion on the "Visual" pivot:
    /// somersaults (triple jump, backflip, side flip, ground pound), run lean, dive pitch, squash & stretch, damage blink.
    [DefaultExecutionOrder(50)]
    public class PlayerAnimator : MonoBehaviour
    {
        public Transform visual;          // pivot at body centre
        public Animator animator;
        PlayerController pc;
        Renderer[] renderers;
        string current = "";
        float speedParam, lean, pitch, flip, squashV, squash = 1;
        Vector3 lastFacing;
        string overrideState; float overrideUntil;
        static readonly int SpeedHash = Animator.StringToHash("Speed");
        public bool punchAlt;

        void Awake()
        {
            pc = GetComponent<PlayerController>();
            renderers = GetComponentsInChildren<Renderer>();
            pc.StateChanged += OnStateChanged;
            pc.Landed += f => { if (f > 4) { squash = Mathf.Lerp(1, .72f, Mathf.InverseLerp(4, 30, f)); squashV = 0; } };
            lastFacing = transform.forward;
        }

        void OnStateChanged(PState from, PState to)
        {
            flip = 0;
            if (to == PState.Air && (pc.Air == AirKind.Jump1 || pc.Air == AirKind.Jump2 || pc.Air == AirKind.Jump3 || pc.Air == AirKind.LongJump || pc.Air == AirKind.Backflip || pc.Air == AirKind.SideFlip || pc.Air == AirKind.WallJump || pc.Air == AirKind.PoundJump || pc.Air == AirKind.Spring || pc.Air == AirKind.Bounce || pc.Air == AirKind.RollJump))
            { squash = 1.18f; squashV = 0; }
            if (to == PState.Punch) punchAlt = !punchAlt;
        }

        /// Plays a state for a while regardless of movement (celebration, door, checkpoint).
        public void Override(string state, float seconds)
        {
            overrideState = state; overrideUntil = Time.time + seconds;
            Play(state, .15f);
        }
        public void ClearOverride() { overrideState = null; }

        void Play(string s, float fade = .12f, float normalizedTime = float.NegativeInfinity)
        {
            if (s == current || !animator) return;
            current = s;
            if (float.IsNegativeInfinity(normalizedTime)) animator.CrossFadeInFixedTime(s, fade, 0);
            else animator.CrossFadeInFixedTime(s, fade, 0, normalizedTime * .0f);
        }

        void LateUpdate()
        {
            if (!animator || !visual) return;
            float dt = Time.deltaTime;
            var s = pc.State; float t = pc.StateTime;
            speedParam = Mathf.Lerp(speedParam, pc.HSpeed, 1 - Mathf.Exp(-12 * dt));
            animator.SetFloat(SpeedHash, speedParam);
            animator.speed = 1;

            // damage blink (always visible during overrides such as the star dance)
            bool show = !pc.Invulnerable || pc.State == PState.Dead || pc.State == PState.Locked || Mathf.Repeat(pc.InvulnT, .14f) > .06f;
            foreach (var r in renderers) if (r) r.enabled = show;

            if (overrideState != null && Time.time < overrideUntil) { Play(overrideState, .15f); ApplyVisual(dt, 0, 0, 0, Vector3.forward); return; }
            overrideState = null;

            float targetPitch = 0, targetLean = 0, flipTarget = 0; Vector3 flipAxis = Vector3.right;
            switch (s)
            {
                case PState.Ground:
                case PState.Locked:
                    Play(pc.State == PState.Ground && t < .12f && squash < .9f ? "Land" : "Locomotion", .1f);
                    targetLean = TurnLean(dt) * Mathf.InverseLerp(3, 9, pc.HSpeed);
                    targetPitch = Mathf.InverseLerp(4, 10, pc.HSpeed) * 6f;
                    break;
                case PState.Crouch: Play(pc.HSpeed > .6f ? "CrouchWalk" : "Crouch", .1f); break;
                case PState.Skid: Play("Skid", .06f); targetPitch = -12; break;
                case PState.SlopeSlide: Play("Skid", .1f); targetPitch = -8; break;
                case PState.Air: AirAnim(t, ref targetPitch, ref flipTarget, ref flipAxis); break;
                case PState.WallSlide: Play("WallSlide", .08f); animator.speed = .25f; break;
                case PState.LedgeHang: Play("Hang", .08f); animator.speed = 0; break;
                case PState.LedgeClimb: Play("Climb", .05f); animator.speed = 1.05f / Mathf.Max(.2f, pc.tune.ledgeClimbTime); break;
                case PState.PoundStart:
                    Play("Tuck", .05f);
                    flipTarget = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / (pc.tune.poundHang * .85f))) * 360f; flipAxis = Vector3.right; break;
                case PState.PoundFall: Play("PoundFall", .05f); break;
                case PState.PoundLand: Play("Land", .02f); break;
                case PState.Dive: Play("Dive", .08f); targetPitch = 0; break;
                case PState.BellySlide: Play("Dive", .1f); targetPitch = 0; break;
                case PState.Roll: Play("Roll", .05f); animator.speed = 1.25f; break;
                case PState.Punch: Play(punchAlt ? "Punch" : "Punch2", .05f); break;
                case PState.Swim: Play(pc.HSpeed > .8f ? "Swim" : "SwimIdle", .2f); break;
                case PState.Hurt: case PState.Bonk: Play("Hurt", .05f); break;
                case PState.Dead: Play("Death", .1f); break;
            }
            ApplyVisual(dt, targetPitch, targetLean, flipTarget, flipAxis);

        }

        void AirAnim(float t, ref float pitchT, ref float flipT, ref Vector3 axis)
        {
            switch (pc.Air)
            {
                case AirKind.Jump3:
                    Play("Tuck", .06f);
                    flipT = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / .62f)) * 360f; axis = Vector3.right;
                    if (t > .62f) Play("JumpLoop", .2f);
                    break;
                case AirKind.Backflip:
                    Play("Tuck", .06f);
                    flipT = -Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - .05f) / .7f)) * 360f; axis = Vector3.right;
                    if (t > .75f) Play("JumpLoop", .2f);
                    break;
                case AirKind.SideFlip:
                    Play("Tuck", .06f);
                    flipT = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / .6f)) * 360f; axis = Vector3.forward;
                    if (t > .6f) Play("JumpLoop", .2f);
                    break;
                case AirKind.LongJump: Play("LongJump", .08f); pitchT = 28; break;
                case AirKind.Hurt: Play("Hurt", .05f); break;
                case AirKind.PoundJump:
                    Play("Tuck", .05f); flipT = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / .5f)) * 360f; axis = Vector3.up;
                    if (t > .5f) Play("JumpLoop", .2f);
                    break;
                case AirKind.Fall: Play("JumpLoop", .2f); break;
                default:
                    if (t < .05f) { current = ""; Play("JumpStart", .04f); }
                    else if (current != "JumpStart" || t > .45f || pc.VVel < 0) Play("JumpLoop", .25f);
                    break;
            }
        }

        float TurnLean(float dt)
        {
            Vector3 f = pc.Facing;
            float yawRate = Vector3.SignedAngle(lastFacing, f, Vector3.up) / Mathf.Max(dt, 1e-4f);
            lastFacing = f;
            return Mathf.Clamp(-yawRate * .045f, -22f, 22f);
        }

        void ApplyVisual(float dt, float targetPitch, float targetLean, float flipTarget, Vector3 axis)
        {
            pitch = Mathf.Lerp(pitch, targetPitch, 1 - Mathf.Exp(-14 * dt));
            lean = Mathf.Lerp(lean, targetLean, 1 - Mathf.Exp(-10 * dt));
            flip = flipTarget;
            // spring back to scale 1
            float k = 260f, damp = 16f;
            squashV += (-(squash - 1) * k - squashV * damp) * dt;
            squash += squashV * dt;
            float sq = Mathf.Clamp(squash, .6f, 1.4f);
            visual.localScale = new Vector3(1 / Mathf.Sqrt(sq), sq, 1 / Mathf.Sqrt(sq));
            visual.localRotation = Quaternion.Euler(pitch, 0, lean) * Quaternion.AngleAxis(flip, axis);
        }
    }
}
