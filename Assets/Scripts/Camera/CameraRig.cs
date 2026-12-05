using Unity.Cinemachine;
using UnityEngine;

namespace Kfitsa3D
{
    /// Third-person orbit camera on top of Cinemachine (OrbitalFollow + RotationComposer + Deoccluder).
    /// Right stick / mouse orbit, gentle auto-follow behind the hero, reset behind (L1 / R3 / middle mouse),
    /// pulls back in open areas, CameraZone overrides, and a small shake.
    [DefaultExecutionOrder(100)]
    public class CameraRig : MonoBehaviour
    {
        public static CameraRig I { get; private set; }
        public CinemachineCamera vcam;
        public CinemachineOrbitalFollow orbit;
        public CinemachineRotationComposer composer;
        public PlayerController player;
        public float baseRadius = 7.6f, openRadius = 10.5f, pitchDefault = 18f;
        public float autoFollowDelay = 1.1f;

        float yaw, pitch, radius, idleT = 9, resetT, openness, shake, zoneBlend;
        float yawVel;
        CameraZone zone;
        readonly RaycastHit[] hits = new RaycastHit[4];
        Vector3 shakeOffset;

        void Awake() { I = this; radius = baseRadius; pitch = pitchDefault; }

        void Start() { SnapBehind(); }

        public static void Shake(float amount) { if (I) I.shake = Mathf.Max(I.shake, amount); }

        public void SnapBehind()
        {
            if (!player) return;
            yaw = Mathf.Atan2(player.Facing.x, player.Facing.z) * Mathf.Rad2Deg;
            pitch = pitchDefault;
            Apply();
            if (vcam) vcam.PreviousStateIsValid = false;
        }

        public void SetZone(CameraZone z) { zone = z; }
        public void ClearZone(CameraZone z) { if (zone == z) zone = null; }

        void LateUpdate()
        {
            if (!player || !orbit) return;
            float dt = Time.unscaledDeltaTime;
            if (Time.timeScale == 0 && !Game.Busy) return;
            var gi = GameInput.I;
            Vector2 look = (gi && !Game.Busy) ? gi.Look : Vector2.zero;

            if (look.sqrMagnitude > .0001f) { idleT = 0; resetT = 0; }
            else idleT += dt;
            yaw += look.x; pitch -= look.y;

            if (gi && gi.CamResetDown && !Game.Busy) { resetT = .28f; idleT = 0; }
            float behind = Mathf.Atan2(player.Facing.x, player.Facing.z) * Mathf.Rad2Deg;
            if (resetT > 0)
            {
                resetT -= dt;
                yaw = Mathf.LerpAngle(yaw, behind, 1 - Mathf.Exp(-18 * dt));
                pitch = Mathf.Lerp(pitch, pitchDefault, 1 - Mathf.Exp(-18 * dt));
            }
            else if (idleT > autoFollowDelay && player.HSpeed > 2f && AutoFollowState())
            {
                // turn behind the hero slowly, faster when running away from the camera's view direction
                float diff = Mathf.DeltaAngle(yaw, behind);
                if (Mathf.Abs(diff) < 150)
                {
                    float rate = Mathf.Lerp(.4f, 1.6f, Mathf.InverseLerp(2, 10, player.HSpeed)) * Mathf.Lerp(.5f, 1.2f, Mathf.Abs(diff) / 150f);
                    yaw = Mathf.SmoothDampAngle(yaw, yaw + diff, ref yawVel, 1.8f / rate, 120, dt);
                }
                pitch = Mathf.Lerp(pitch, pitchDefault + (player.VVel < -12 ? 18 : 0), dt * .6f);
            }
            else yawVel = 0;
            pitch = Mathf.Clamp(pitch, -25f, 65f);

            // open areas: average free distance around the hero
            Vector3 c = player.transform.position + Vector3.up * 1.2f;
            float free = 0; int n = 0;
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45 + Time.frameCount % 2 * 22.5f;
                Vector3 d = Quaternion.Euler(0, a, 0) * Vector3.forward;
                free += Physics.Raycast(c, d, out var h, 14f, Layers.WorldMask, QueryTriggerInteraction.Ignore) ? h.distance : 14f; n++;
            }
            float up = Physics.Raycast(c, Vector3.up, 12f, Layers.WorldMask, QueryTriggerInteraction.Ignore) ? 0 : 1;
            float targetOpen = Mathf.Clamp01((free / n - 5f) / 8f) * (.5f + .5f * up);
            openness = Mathf.Lerp(openness, targetOpen, dt * .8f);
            float r = Mathf.Lerp(baseRadius, openRadius, openness);
            zoneBlend = Mathf.MoveTowards(zoneBlend, zone ? 1 : 0, dt * 1.5f);
            if (zone) { r = Mathf.Lerp(r, zone.radius, zoneBlend); if (zone.lockPitch) pitch = Mathf.Lerp(pitch, zone.pitch, dt * 2); }
            if (player.State == PState.Swim) r *= .9f;
            radius = Mathf.Lerp(radius, r, dt * 2.5f);

            shake = Mathf.MoveTowards(shake, 0, dt * 1.6f);
            shakeOffset = shake > 0 ? Random.insideUnitSphere * shake * .35f : Vector3.zero;
            Apply();
        }

        bool AutoFollowState()
        {
            var s = player.State;
            return s == PState.Ground || s == PState.Air && player.Air != AirKind.Backflip || s == PState.Swim || s == PState.Dive || s == PState.BellySlide || s == PState.Roll || s == PState.SlopeSlide;
        }

        void Apply()
        {
            yaw = Mathf.DeltaAngle(0, yaw);
            orbit.HorizontalAxis.Value = yaw;
            orbit.VerticalAxis.Value = pitch;
            orbit.Radius = radius;
            orbit.RadialAxis.Value = 1;
            if (composer) composer.TargetOffset = new Vector3(0, 1.15f, 0) + shakeOffset;
        }

        public float Yaw => yaw;
    }
}
