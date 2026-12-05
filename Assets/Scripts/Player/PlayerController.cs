using System.Collections.Generic;
using UnityEngine;

namespace Kfitsa3D
{
    public enum PState { Ground, Crouch, Skid, Air, WallSlide, LedgeHang, LedgeClimb, PoundStart, PoundFall, PoundLand, Dive, BellySlide, Roll, Punch, SlopeSlide, Swim, Hurt, Bonk, Dead, Locked }
    public enum AirKind { Fall, Jump1, Jump2, Jump3, Backflip, SideFlip, LongJump, WallJump, PoundJump, RollJump, Bounce, Spring, Hurt }

    public interface IStompable { bool Stompable { get; } Bounds StompBounds { get; } void OnStomp(PlayerController p); }
    public interface IPlayerHazard { void OnPlayerTouch(PlayerController p); }
    public interface ITouchable { void OnTouch(PlayerController p); }
    public interface IGroundPoundable { void OnGroundPound(PlayerController p); }
    public interface IPunchable { void OnPunch(PlayerController p, Vector3 dir); }
    public interface IHeadBonkable { void OnHeadBonk(PlayerController p); }

    /// The hero. A kinematic CharacterController driven by a state machine; all constants come from MoveTuning.
    [RequireComponent(typeof(CharacterController))]
    [DefaultExecutionOrder(-50)]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController I { get; private set; }
        public MoveTuning tune;
        public Transform cameraTransform;
        public int maxHealth = 3;

        // ---- public state (read by animation, camera, FX, UI) ----
        public PState State { get; private set; }
        public AirKind Air { get; private set; }
        public float StateTime { get; private set; }
        public Vector3 HVel => hVel;
        public float VVel => vVel;
        public float HSpeed => new Vector3(hVel.x, 0, hVel.z).magnitude;
        public Vector3 Facing => facing;
        public bool Grounded { get; private set; }
        public Vector3 GroundNormal { get; private set; } = Vector3.up;
        public string GroundTag { get; private set; } = "";
        public int Health { get; private set; }
        public bool Invulnerable => invulnT > 0;
        public float InvulnT => invulnT;
        public Vector3 WallNormal => wallN;
        public Vector3 SideFlipFrom { get; private set; }
        public bool InWater => water != null;
        public float WaterSurface => water ? water.Surface : -999f;
        public float InputMagnitude { get; private set; }
        public System.Action<PState, PState> StateChanged;
        public System.Action<float> Landed;          // fall speed

        // ---- internals ----
        CharacterController cc;
        PlayerFX fx;
        Vector3 hVel, facing = Vector3.forward, wish, wallN, wallHitN;
        float vVel, jumpBufT, coyoteT, sinceLand = 9, invulnT, ledgeCoolT, wallLockT, crouchPressT = 9, pullAwayT, gravMul = 1;
        int combo; bool jumpHeldThisJump, wallHitThisFrame, ceilingHit;
        Collider groundCol, ledgeCol;
        MovingPlatform platform;
        WaterVolume water;
        Vector3 climbFrom, climbTo, ledgeTopPoint;
        Vector3 lastSafePos; float safeT;
        readonly Collider[] overlap = new Collider[24];
        readonly HashSet<Collider> touching = new HashSet<Collider>();
        readonly HashSet<Collider> touchingNow = new HashSet<Collider>();
        int worldMask, touchMask;
        float footT;
        bool punchHit;
        public bool InputLocked;

        const float Radius = .36f, Height = 1.32f;

        void Awake()
        {
            I = this;
            cc = GetComponent<CharacterController>();
            cc.radius = Radius; cc.height = Height; cc.center = new Vector3(0, Height / 2 + .02f, 0);
            cc.slopeLimit = 60; cc.stepOffset = tune.stepHeight; cc.skinWidth = .04f; cc.minMoveDistance = 0;
            fx = GetComponent<PlayerFX>();
            worldMask = Layers.WorldMask;
            touchMask = Layers.TouchMask;
            Health = maxHealth;
            facing = transform.forward; facing.y = 0; facing.Normalize();
            lastSafePos = transform.position;
        }

        // ================================================================ main loop
        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 20);
            if (dt <= 0) return;
            StateTime += dt;
            invulnT -= dt; ledgeCoolT -= dt; wallLockT -= dt; sinceLand += dt; crouchPressT += dt;

            ReadInput(dt);
            CarryWithPlatform(dt);

            wallHitThisFrame = false; ceilingHit = false;
            switch (State)
            {
                case PState.Ground: GroundUpdate(dt); break;
                case PState.Crouch: CrouchUpdate(dt); break;
                case PState.Skid: SkidUpdate(dt); break;
                case PState.Air: AirUpdate(dt); break;
                case PState.WallSlide: WallSlideUpdate(dt); break;
                case PState.LedgeHang: HangUpdate(dt); break;
                case PState.LedgeClimb: ClimbUpdate(dt); return;
                case PState.PoundStart: PoundStartUpdate(dt); break;
                case PState.PoundFall: PoundFallUpdate(dt); break;
                case PState.PoundLand: PoundLandUpdate(dt); break;
                case PState.Dive: DiveUpdate(dt); break;
                case PState.BellySlide: BellySlideUpdate(dt); break;
                case PState.Roll: RollUpdate(dt); break;
                case PState.Punch: PunchUpdate(dt); break;
                case PState.SlopeSlide: SlopeSlideUpdate(dt); break;
                case PState.Swim: SwimUpdate(dt); break;
                case PState.Hurt: HurtUpdate(dt); break;
                case PState.Bonk: BonkUpdate(dt); break;
                case PState.Dead: hVel = Vector3.MoveTowards(hVel, Vector3.zero, 20 * dt); if (!Grounded) vVel -= tune.gravityDown * dt; break;
                case PState.Locked: hVel = Vector3.MoveTowards(hVel, Vector3.zero, 30 * dt); if (!Grounded) vVel -= tune.gravityDown * dt; else vVel = -2; break;
            }

            if (State != PState.LedgeHang) DoMove(dt);
            Touch();
            CheckWater();
            if (transform.position.y < Level.KillY && State != PState.Dead) Die(true);
            if (facing.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(facing, Vector3.up);
        }

        void ReadInput(float dt)
        {
            var gi = GameInput.I;
            Vector2 m = (gi && !InputLocked && !Game.Busy) ? gi.Move : Vector2.zero;
            Transform cam = cameraTransform ? cameraTransform : (Camera.main ? Camera.main.transform : null);
            Vector3 f = cam ? cam.forward : Vector3.forward; f.y = 0;
            if (f.sqrMagnitude < 1e-4f) f = cam ? cam.up : Vector3.forward;
            f.y = 0; f.Normalize();
            Vector3 r = new Vector3(f.z, 0, -f.x);
            wish = f * m.y + r * m.x;
            InputMagnitude = Mathf.Clamp01(wish.magnitude);
            if (Down(Btn.Jump)) jumpBufT = tune.jumpBuffer; else jumpBufT -= dt;
            if (Down(Btn.Crouch)) crouchPressT = 0;
        }

        enum Btn { Jump, Action, Crouch }
        bool Down(Btn b)
        {
            var gi = GameInput.I; if (!gi || InputLocked || Game.Busy) return false;
            return b == Btn.Jump ? gi.JumpDown : b == Btn.Action ? gi.ActionDown : gi.CrouchDown;
        }
        bool Held(Btn b)
        {
            var gi = GameInput.I; if (!gi || InputLocked || Game.Busy) return false;
            return b == Btn.Jump ? gi.JumpHeld : b == Btn.Crouch && gi.CrouchHeld;
        }
        bool ConsumeJump()
        {
            if (jumpBufT > 0) { jumpBufT = 0; return true; }
            return false;
        }

        void SetState(PState s)
        {
            if (s == State) return;
            var old = State; State = s; StateTime = 0;
            StateChanged?.Invoke(old, s);
        }

        // ================================================================ ground
        void GroundUpdate(float dt)
        {
            if (!Grounded) { coyoteT = tune.coyoteTime; SetAir(AirKind.Fall); return; }
            if (TrySteepSlide()) return;

            if (Held(Btn.Crouch))
            {
                if (HSpeed > tune.longJumpMinSpeed && ConsumeJump()) { LongJump(); return; }
                SetState(PState.Crouch); return;
            }
            if (ConsumeJump()) { GroundJump(); return; }
            if (Down(Btn.Action)) { StartPunch(); return; }

            // skid: input sharply against a fast run
            float spd = HSpeed;
            if (spd > tune.skidMinSpeed && InputMagnitude > .5f && Vector3.Angle(hVel, wish) > tune.skidAngle)
            {
                SideFlipFrom = facing; SetState(PState.Skid); fx?.Skid(true); return;
            }
            RunMovement(dt, tune.runSpeed, tune.walkSpeed);
            Footsteps(dt);
        }

        void RunMovement(float dt, float maxSpeed, float minAnalog)
        {
            float spd = HSpeed;
            if (InputMagnitude > .01f)
            {
                Vector3 dir = wish.normalized;
                float rate = Mathf.Lerp(tune.turnRateSlow, tune.turnRateFast, Mathf.InverseLerp(2, tune.runSpeed, spd));
                facing = Vector3.RotateTowards(facing, dir, rate * Mathf.Deg2Rad * dt, 0);
                float target = Mathf.Lerp(minAnalog * .4f, maxSpeed, InputMagnitude);
                float accel = spd < target ? tune.groundAccel : tune.groundDecel * .6f;
                spd = Mathf.MoveTowards(spd, target, accel * dt);
                // velocity follows facing, keeping a little of the old direction for weight
                Vector3 vdir = spd > .1f ? Vector3.Slerp(hVel.sqrMagnitude > .01f ? hVel.normalized : facing, facing, 1 - Mathf.Exp(-18 * dt)) : facing;
                hVel = vdir.normalized * spd;
            }
            else
            {
                spd = Mathf.MoveTowards(spd, 0, tune.groundDecel * dt);
                hVel = hVel.sqrMagnitude > 1e-4f ? hVel.normalized * spd : Vector3.zero;
            }
            vVel = -2f;   // keep pressed onto the ground
        }

        void GroundJump()
        {
            bool chain = sinceLand < tune.comboWindow && HSpeed > 2f;
            int next = chain ? combo + 1 : 1;
            if (next == 3 && HSpeed < tune.tripleMinSpeed) next = 2;
            if (next > 3) next = 1;
            combo = next;
            float up = next == 1 ? tune.jump1 : next == 2 ? tune.jump2 : tune.jump3;
            up += HSpeed * tune.jumpSpeedBonus;
            if (InputMagnitude > .1f) facing = Vector3.RotateTowards(facing, wish.normalized, Mathf.PI * .35f, 0);
            hVel = facing * HSpeed;
            Jump(up, next == 1 ? AirKind.Jump1 : next == 2 ? AirKind.Jump2 : AirKind.Jump3);
        }

        void Jump(float up, AirKind kind)
        {
            vVel = up; Grounded = false; coyoteT = 0; jumpHeldThisJump = true; gravMul = 1;
            platformCarry = platform ? platform.Velocity : Vector3.zero;
            hVel += new Vector3(platformCarry.x, 0, platformCarry.z) * .5f;
            SetAir(kind);
            fx?.Jump(kind);
        }
        Vector3 platformCarry;

        void SetAir(AirKind k) { Air = k; SetState(PState.Air); }

        void CrouchUpdate(float dt)
        {
            if (!Grounded) { coyoteT = tune.coyoteTime; SetAir(AirKind.Fall); return; }
            if (TrySteepSlide()) return;
            if (ConsumeJump())
            {
                if (HSpeed > tune.longJumpMinSpeed) LongJump();
                else Backflip();
                return;
            }
            if (Down(Btn.Action)) { StartRoll(); return; }
            if (!Held(Btn.Crouch) && CanStand()) { SetState(PState.Ground); return; }
            // crouch slide when entering fast, otherwise slow crouch walk
            float spd = HSpeed;
            if (spd > tune.crouchSpeed + .5f) { spd = Mathf.MoveTowards(spd, 0, 16 * dt); hVel = hVel.normalized * spd; vVel = -2; }
            else RunMovement(dt, tune.crouchSpeed, tune.crouchSpeed * .5f);
        }

        bool CanStand()
        {
            Vector3 p = transform.position;
            return !Physics.CheckCapsule(p + Vector3.up * (Radius + .3f), p + Vector3.up * (Height - Radius), Radius * .9f, worldMask, QueryTriggerInteraction.Ignore);
        }

        void LongJump()
        {
            if (InputMagnitude > .2f) facing = wish.normalized;
            hVel = facing * Mathf.Max(HSpeed + 4f, tune.longJumpForward);
            Jump(tune.longJumpUp, AirKind.LongJump);
            gravMul = tune.longJumpGravity;
            SetState(PState.Air);
        }

        void Backflip()
        {
            hVel = -facing * tune.backflipBack;
            Jump(tune.backflipUp, AirKind.Backflip);
        }

        void SkidUpdate(float dt)
        {
            if (!Grounded) { fx?.Skid(false); SetAir(AirKind.Fall); return; }
            if (ConsumeJump())
            {
                fx?.Skid(false);
                facing = InputMagnitude > .2f ? wish.normalized : -facing;
                hVel = facing * tune.sideFlipSide;
                Jump(tune.sideFlipUp, AirKind.SideFlip);
                return;
            }
            float spd = Mathf.MoveTowards(HSpeed, 0, tune.skidDecel * dt);
            hVel = hVel.sqrMagnitude > 1e-4f ? hVel.normalized * spd : Vector3.zero;
            vVel = -2;
            if (spd < 1f || StateTime > tune.skidMaxTime)
            {
                fx?.Skid(false);
                if (InputMagnitude > .2f) facing = wish.normalized;
                hVel = facing * Mathf.Min(spd, 2f);
                SetState(PState.Ground);
            }
        }

        // ================================================================ air
        void AirUpdate(float dt)
        {
            coyoteT -= dt;
            if (coyoteT > 0 && ConsumeJump()) { GroundJump(); return; }
            if (Down(Btn.Crouch) && Air != AirKind.Hurt && StateTime > .08f) { StartPound(); return; }
            if (Down(Btn.Action) && Air != AirKind.Hurt) { StartDive(); return; }

            bool rising = vVel > 0;
            if (!Held(Btn.Jump)) jumpHeldThisJump = false;
            float g = rising ? tune.gravityUp : tune.gravityDown;
            bool variable = Air == AirKind.Jump1 || Air == AirKind.Jump2 || Air == AirKind.Bounce || Air == AirKind.WallJump || Air == AirKind.RollJump || Air == AirKind.Jump3;
            if (rising && variable && !jumpHeldThisJump) g *= tune.jumpCutMultiplier;
            vVel = Mathf.Max(vVel - g * gravMul * dt, -tune.maxFallSpeed);

            // steering
            float max = Mathf.Max(tune.runSpeed, Air == AirKind.LongJump ? tune.longJumpForward + 4 : 0);
            Vector3 w = wish;
            if (wallLockT > 0 && Vector3.Dot(w, wallN) < 0) w -= wallN * Vector3.Dot(w, wallN);
            float control = Air == AirKind.LongJump ? .35f : Air == AirKind.Backflip ? .6f : 1f;
            if (w.sqrMagnitude > .01f)
            {
                Vector3 target = w * max;
                float cur = HSpeed;
                hVel = Vector3.MoveTowards(hVel, target.magnitude < cur && Vector3.Dot(target, hVel) > 0 ? target.normalized * cur : target, tune.airAccel * control * dt);
                float turn = tune.airTurnRate * control * dt * Mathf.Deg2Rad;
                if (Air != AirKind.Backflip) facing = Vector3.RotateTowards(facing, w.normalized, turn, 0);
            }
            else hVel = Vector3.MoveTowards(hVel, Vector3.zero, tune.airDrag * dt);
            if (HSpeed > max) hVel = hVel.normalized * Mathf.MoveTowards(HSpeed, max, 10 * dt);

            TryLedgeGrab();
        }

        void Land()
        {
            float fall = -vVel;
            sinceLand = 0;
            if (Air != AirKind.Jump1 && Air != AirKind.Jump2) combo = 0;
            if (Air == AirKind.Jump3 || Air == AirKind.Backflip || Air == AirKind.SideFlip || Air == AirKind.LongJump) combo = 0;
            gravMul = 1;
            vVel = -2;
            fx?.WallSlide(false);
            Landed?.Invoke(fall);
            fx?.Land(fall, GroundTag);
            if (Air == AirKind.LongJump) hVel *= .55f;
            if (Held(Btn.Crouch)) SetState(PState.Crouch); else SetState(PState.Ground);
            if (jumpBufT > 0 && State == PState.Ground) GroundJump();
        }

        // ================================================================ wall
        void TryWallSlide()
        {
            if (State != PState.Air || Air == AirKind.Hurt || vVel > 2f || ledgeCoolT > 0) return;
            if (!wallHitThisFrame || Mathf.Abs(wallHitN.y) > .3f) return;
            Vector3 n = Flat(wallHitN);
            bool into = Vector3.Dot(wish, -n) > .3f || Vector3.Dot(hVel, -n) > 2.5f;
            if (!into) return;
            if (Physics.Raycast(transform.position + Vector3.up * .1f, Vector3.down, 1.0f, worldMask, QueryTriggerInteraction.Ignore)) return;
            if (HitIsTag(n, "NoWall")) return;
            wallN = n; facing = -n; hVel = Vector3.zero; vVel = Mathf.Min(vVel, 0) * .2f; pullAwayT = 0;
            SetState(PState.WallSlide);
            fx?.WallSlide(true);
        }

        bool HitIsTag(Vector3 n, string tag)
        {
            if (Physics.Raycast(transform.position + Vector3.up * .8f, -n, out var h, Radius + .4f, worldMask, QueryTriggerInteraction.Ignore))
                return h.collider.CompareTag(tag);
            return false;
        }

        void WallSlideUpdate(float dt)
        {
            if (Grounded) { fx?.WallSlide(false); Land(); return; }
            if (ConsumeJump())
            {
                fx?.WallSlide(false);
                facing = wallN; hVel = wallN * tune.wallJumpOut; wallLockT = tune.wallJumpLock;
                Jump(tune.wallJumpUp, AirKind.WallJump);
                return;
            }
            if (Down(Btn.Crouch)) { fx?.WallSlide(false); hVel = wallN * 1.5f; SetAir(AirKind.Fall); ledgeCoolT = .3f; return; }
            bool still = Physics.Raycast(transform.position + Vector3.up * .7f, -wallN, Radius + .35f, worldMask, QueryTriggerInteraction.Ignore);
            if (!still) { fx?.WallSlide(false); SetAir(AirKind.Fall); return; }
            if (Vector3.Dot(wish, wallN) > .5f) pullAwayT += dt; else pullAwayT = 0;
            if (pullAwayT > .15f) { fx?.WallSlide(false); hVel = wallN * 3f; SetAir(AirKind.Fall); ledgeCoolT = .2f; return; }
            float target = StateTime < tune.wallStickTime ? -.5f : -tune.wallSlideSpeed;
            vVel = Mathf.MoveTowards(vVel, target, 40 * dt);
            hVel = -wallN * 1.5f;
            TryLedgeGrab();
        }

        // ================================================================ ledge
        void TryLedgeGrab()
        {
            if (ledgeCoolT > 0 || vVel > 3f || Held(Btn.Crouch)) return;
            Vector3 p = transform.position;
            Vector3 dir = State == PState.WallSlide ? -wallN : facing;
            if (!Physics.Raycast(p + Vector3.up * .8f, dir, out var wall, Radius + .5f, worldMask, QueryTriggerInteraction.Ignore)) return;
            if (Mathf.Abs(wall.normal.y) > .35f || wall.collider.CompareTag("NoWall")) return;
            Vector3 n = Flat(wall.normal);
            Vector3 probe = wall.point - n * .3f; probe.y = p.y + tune.ledgeMaxHeight + .35f;
            if (!Physics.Raycast(probe, Vector3.down, out var top, tune.ledgeMaxHeight - tune.ledgeMinHeight + .35f, worldMask, QueryTriggerInteraction.Ignore)) return;
            float h = top.point.y - p.y;
            if (h < tune.ledgeMinHeight || h > tune.ledgeMaxHeight || top.normal.y < .75f) return;
            // room to stand on top
            Vector3 stand = top.point + Vector3.up * .05f;
            if (Physics.CheckCapsule(stand + Vector3.up * (Radius + .05f), stand + Vector3.up * (Height - Radius), Radius * .85f, worldMask, QueryTriggerInteraction.Ignore)) return;
            // the wall must end at the top (not a tilted wall)
            if (Physics.Raycast(new Vector3(p.x, top.point.y + .12f, p.z), -n, Radius + .55f, worldMask, QueryTriggerInteraction.Ignore)) return;

            ledgeCol = top.collider; ledgeTopPoint = top.point;
            platform = ledgeCol.GetComponentInParent<MovingPlatform>();
            wallN = n; facing = -n;
            Vector3 hang = wall.point + n * (Radius + .06f); hang.y = top.point.y - tune.ledgeHangDrop;
            Teleport(hang);
            hVel = Vector3.zero; vVel = 0;
            fx?.WallSlide(false);
            SetState(PState.LedgeHang);
            fx?.LedgeGrab();
        }

        void HangUpdate(float dt)
        {
            if (platform) { Teleport(transform.position + platform.Delta); ledgeTopPoint += platform.Delta; }
            bool forward = Vector3.Dot(wish, -wallN) > .5f;
            bool back = Vector3.Dot(wish, wallN) > .55f;
            if (ConsumeJump())
            {
                if (back) { facing = wallN; hVel = wallN * tune.wallJumpOut; wallLockT = tune.wallJumpLock; ledgeCoolT = tune.ledgeRegrabDelay; Jump(tune.wallJumpUp, AirKind.WallJump); }
                else StartClimb();
                return;
            }
            if (Down(Btn.Crouch) || (back && StateTime > .25f)) { ledgeCoolT = tune.ledgeRegrabDelay; hVel = wallN * .8f; SetAir(AirKind.Fall); return; }
            if (forward && StateTime > .18f) { StartClimb(); return; }
        }

        void StartClimb()
        {
            climbFrom = transform.position;
            climbTo = ledgeTopPoint - wallN * (Radius + .2f) + Vector3.up * .03f;
            cc.enabled = false;
            SetState(PState.LedgeClimb);
            fx?.Climb();
        }

        void ClimbUpdate(float dt)
        {
            float t = Mathf.Clamp01(StateTime / tune.ledgeClimbTime);
            float up = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / .62f));
            float fwd = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - .45f) / .55f));
            Vector3 pos = climbFrom + Vector3.up * ((climbTo.y - climbFrom.y) * up);
            Vector3 flatFrom = new Vector3(climbFrom.x, 0, climbFrom.z), flatTo = new Vector3(climbTo.x, 0, climbTo.z);
            Vector3 flat = Vector3.Lerp(flatFrom, flatTo, fwd);
            pos.x = flat.x; pos.z = flat.z;
            if (platform) { climbFrom += platform.Delta; climbTo += platform.Delta; }
            transform.position = pos;
            if (facing.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(facing);
            if (t >= 1)
            {
                cc.enabled = true; hVel = Vector3.zero; vVel = -2; Grounded = true;
                SetState(PState.Ground);
            }
        }

        // ================================================================ ground pound
        void StartPound()
        {
            hVel = Vector3.zero; vVel = 0;
            SetState(PState.PoundStart);
            fx?.PoundSpin();
        }

        void PoundStartUpdate(float dt)
        {
            hVel = Vector3.zero; vVel = 0;
            if (Down(Btn.Action) && StateTime > .08f) { StartDive(true); return; }
            if (StateTime >= tune.poundHang) { vVel = -tune.poundSpeed; SetState(PState.PoundFall); }
        }

        void PoundFallUpdate(float dt)
        {
            hVel = Vector3.zero; vVel = -tune.poundSpeed;
            if (Down(Btn.Action)) { StartDive(true); return; }
            if (Grounded)
            {
                SetState(PState.PoundLand);
                fx?.PoundLand(GroundTag);
                Landed?.Invoke(tune.poundSpeed);
                if (groundCol) foreach (var gp in groundCol.GetComponentsInParent<IGroundPoundable>()) gp.OnGroundPound(this);
                PoundShock();
            }
        }

        void PoundShock()
        {
            int n = Physics.OverlapSphereNonAlloc(transform.position, 2.2f, overlap, Layers.EnemyMask | worldMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                if (overlap[i] == groundCol) continue;
                var gp = overlap[i].GetComponentInParent<IGroundPoundable>();
                if (gp != null && overlap[i].GetComponentInParent<Enemy>() != null) gp.OnGroundPound(this);
            }
        }

        void PoundLandUpdate(float dt)
        {
            hVel = Vector3.zero; vVel = -2;
            if (ConsumeJump() && StateTime < tune.poundLandStun + .12f) { combo = 0; Jump(tune.poundJumpUp, AirKind.PoundJump); return; }
            if (StateTime > tune.poundLandStun) SetState(Held(Btn.Crouch) ? PState.Crouch : PState.Ground);
        }

        // ================================================================ dive, belly slide, roll
        void StartDive(bool fromPound = false)
        {
            if (InputMagnitude > .2f) facing = wish.normalized;
            hVel = facing * Mathf.Max(tune.diveForward, HSpeed + 2f);
            vVel = fromPound ? tune.diveUp + 2 : Mathf.Max(vVel * .3f, tune.diveUp);
            gravMul = tune.diveGravity;
            SetState(PState.Dive);
            fx?.Dive();
        }

        void DiveUpdate(float dt)
        {
            vVel = Mathf.Max(vVel - tune.gravityDown * gravMul * dt, -tune.maxFallSpeed);
            if (InputMagnitude > .2f) facing = Vector3.RotateTowards(facing, wish.normalized, 120 * Mathf.Deg2Rad * dt, 0);
            hVel = facing * Mathf.MoveTowards(HSpeed, tune.runSpeed, 3 * dt);
            if (Grounded) { gravMul = 1; Landed?.Invoke(-vVel); fx?.BellyLand(GroundTag); vVel = -2; SetState(PState.BellySlide); }
            else if (wallHitThisFrame && Vector3.Dot(Flat(wallHitN), facing) < -.6f && HSpeed > 6) Bonk();
        }

        void BellySlideUpdate(float dt)
        {
            if (!Grounded) { SetAir(AirKind.Fall); return; }
            if (ConsumeJump()) { RollJump(); return; }
            if (InputMagnitude > .2f) facing = Vector3.RotateTowards(facing, wish.normalized, 90 * Mathf.Deg2Rad * dt, 0);
            float spd = Mathf.MoveTowards(HSpeed, 0, tune.bellySlideFriction * dt);
            hVel = facing * spd; vVel = -2;
            if (spd < .8f && StateTime > .35f) SetState(PState.Ground);
        }

        void RollJump()
        {
            if (InputMagnitude > .2f) facing = wish.normalized;
            hVel = facing * Mathf.Max(HSpeed * tune.rollJumpKeep, tune.runSpeed);
            Jump(tune.rollJumpUp, AirKind.RollJump);
        }

        void StartRoll()
        {
            if (InputMagnitude > .2f) facing = wish.normalized;
            hVel = facing * tune.rollSpeed;
            SetState(PState.Roll);
            fx?.Roll();
        }

        void RollUpdate(float dt)
        {
            if (!Grounded && StateTime > .1f) { SetAir(AirKind.Fall); return; }
            if (ConsumeJump()) { RollJump(); return; }
            if (InputMagnitude > .2f) facing = Vector3.RotateTowards(facing, wish.normalized, 200 * Mathf.Deg2Rad * dt, 0);
            hVel = facing * Mathf.Lerp(tune.rollSpeed, tune.runSpeed * .8f, StateTime / tune.rollTime); vVel = -2;
            if (StateTime >= tune.rollTime)
            {
                if (Down(Btn.Action) || (Held(Btn.Crouch) && GameInput.I && GameInput.I.ActionDown)) StartRoll();
                else SetState(Held(Btn.Crouch) ? PState.Crouch : PState.Ground);
            }
        }

        // ================================================================ punch (ground action)
        void StartPunch()
        {
            punchHit = false;
            if (InputMagnitude > .2f) facing = wish.normalized;
            SetState(PState.Punch);
            fx?.Punch();
        }

        void PunchUpdate(float dt)
        {
            if (!Grounded) { SetAir(AirKind.Fall); return; }
            if (ConsumeJump()) { GroundJump(); return; }
            RunMovement(dt, tune.runSpeed * .55f, 0);
            if (!punchHit && StateTime > .08f && StateTime < .3f)
            {
                Vector3 c = transform.position + Vector3.up * .8f + facing * .75f;
                int n = Physics.OverlapSphereNonAlloc(c, .7f, overlap, Layers.EnemyMask | worldMask | Layers.TouchMask, QueryTriggerInteraction.Collide);
                for (int i = 0; i < n; i++)
                    foreach (var p in overlap[i].GetComponentsInParent<IPunchable>()) { p.OnPunch(this, facing); punchHit = true; }
                if (punchHit) { fx?.PunchHit(c); Haptics.Medium(); }
            }
            if (StateTime > .38f) SetState(PState.Ground);
        }

        // ================================================================ slopes
        bool TrySteepSlide()
        {
            float ang = Vector3.Angle(GroundNormal, Vector3.up);
            if (ang > tune.slideSlopeAngle && ang < 80 && !(groundCol && groundCol.CompareTag("NoSlide")))
            {
                SetState(PState.SlopeSlide); fx?.Skid(true); return true;
            }
            return false;
        }

        void SlopeSlideUpdate(float dt)
        {
            float ang = Vector3.Angle(GroundNormal, Vector3.up);
            if (!Grounded) { fx?.Skid(false); SetAir(AirKind.Fall); return; }
            if (ang < tune.slideSlopeAngle - 6)
            {
                fx?.Skid(false); SetState(PState.Ground); return;
            }
            Vector3 down = Vector3.ProjectOnPlane(Vector3.down, GroundNormal).normalized;
            Vector3 flatDown = Flat(down);
            hVel += flatDown * tune.slideAccel * dt;
            hVel += Vector3.ProjectOnPlane(wish, flatDown) * 6 * dt;     // a bit of steering across the slope
            if (HSpeed > tune.slideMaxSpeed) hVel = hVel.normalized * tune.slideMaxSpeed;
            facing = Vector3.RotateTowards(facing, flatDown, 6 * dt, 0);
            vVel = -8f;
            if (ConsumeJump()) { fx?.Skid(false); facing = flatDown; Jump(tune.jump1 * .8f, AirKind.Jump1); }
        }

        // ================================================================ water
        void CheckWater()
        {
            water = null;
            int n = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up * .7f, .2f, overlap, Layers.WaterMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++) { var w = overlap[i].GetComponent<WaterVolume>(); if (w) { water = w; break; } }
            if (water && State != PState.Swim && State != PState.Dead && State != PState.LedgeClimb && transform.position.y + .75f < water.Surface)
            {
                fx?.Splash(transform.position, -vVel);
                vVel *= .25f; hVel *= .5f; gravMul = 1;
                SetState(PState.Swim);
            }
        }

        void SwimUpdate(float dt)
        {
            if (!water) { SetAir(AirKind.Fall); return; }
            float depth = water.Surface - (transform.position.y + .95f);   // >0 when below the floating line
            bool atSurface = depth < .25f;
            if (ConsumeJump() && atSurface) { fx?.Splash(transform.position, 4); Jump(tune.swimJumpUp, AirKind.Jump1); return; }
            vVel = Mathf.MoveTowards(vVel, Mathf.Clamp(depth * 4f, -3f, 4f), tune.buoyancy * dt);
            if (Held(Btn.Crouch)) vVel = Mathf.MoveTowards(vVel, -4f, 20 * dt);
            if (InputMagnitude > .05f)
            {
                facing = Vector3.RotateTowards(facing, wish.normalized, 360 * Mathf.Deg2Rad * dt, 0);
                hVel = Vector3.MoveTowards(hVel, facing * tune.swimSpeed * InputMagnitude, 12 * dt);
            }
            else hVel = Vector3.MoveTowards(hVel, Vector3.zero, 6 * dt);
            if (Grounded && depth < -.2f) SetState(PState.Ground);
        }

        // ================================================================ damage
        public void Hurt(Vector3 from, int amount = 1)
        {
            if (invulnT > 0 || State == PState.Dead || Game.Busy) return;
            Health = Mathf.Max(0, Health - amount);
            fx?.Hurt();
            Haptics.Heavy();
            if (Health <= 0) { Die(false); return; }
            invulnT = tune.invulnTime;
            Vector3 away = Flat(transform.position - from); if (away.sqrMagnitude < .01f) away = -facing;
            facing = -away.normalized;
            hVel = away.normalized * tune.hurtKnockback; vVel = tune.hurtUp;
            Grounded = false; Air = AirKind.Hurt;
            SetState(PState.Hurt);
        }

        void HurtUpdate(float dt)
        {
            vVel = Mathf.Max(vVel - tune.gravityDown * dt, -tune.maxFallSpeed);
            hVel = Vector3.MoveTowards(hVel, Vector3.zero, 4 * dt);
            if (Grounded && StateTime > .15f) { vVel = -2; hVel *= .3f; SetState(PState.Ground); }
            else if (StateTime > tune.hurtTime && !Grounded) SetAir(AirKind.Fall);
        }

        void Bonk()
        {
            hVel = Flat(wallHitN) * 4f; vVel = 5f; facing = -Flat(wallHitN);
            SetState(PState.Bonk); fx?.Bonk(); Haptics.Medium();
        }

        void BonkUpdate(float dt)
        {
            vVel = Mathf.Max(vVel - tune.gravityDown * dt, -tune.maxFallSpeed);
            hVel = Vector3.MoveTowards(hVel, Vector3.zero, 3 * dt);
            if (Grounded && StateTime > .2f) { hVel = Vector3.zero; vVel = -2; }
            if (Grounded && StateTime > .6f) SetState(PState.Ground);
        }

        public void Heal(int n) { Health = Mathf.Min(maxHealth, Health + n); }

        public void Die(bool fell)
        {
            if (State == PState.Dead) return;
            Health = 0;
            fx?.Die(fell);
            SetState(PState.Dead);
            if (fell) { hVel = Vector3.zero; vVel = 0; }
            Level.I?.PlayerDied(fell);
        }

        public void Respawn(Vector3 pos, Vector3 face)
        {
            Teleport(pos);
            facing = Flat(face).sqrMagnitude > .01f ? Flat(face).normalized : Vector3.forward;
            transform.rotation = Quaternion.LookRotation(facing);
            hVel = Vector3.zero; vVel = -2; Health = maxHealth; invulnT = 1.2f; combo = 0;
            Air = AirKind.Fall; SetState(PState.Air);
        }

        public void Lock(bool on)
        {
            if (on) { if (State != PState.Dead) SetState(PState.Locked); }
            else if (State == PState.Locked) SetState(Grounded ? PState.Ground : PState.Air);
        }

        public void FaceTowards(Vector3 worldPoint)
        {
            var d = Flat(worldPoint - transform.position); if (d.sqrMagnitude > .01f) facing = d.normalized;
        }

        // ================================================================ external pushes
        public void Bounce(bool stomp, float up = -1)
        {
            float v = up > 0 ? up : (Held(Btn.Jump) ? tune.stompBounceHeld : tune.stompBounce);
            combo = 0;
            Jump(v, stomp ? AirKind.Bounce : AirKind.Spring);
            jumpHeldThisJump = Held(Btn.Jump);
        }

        public void Spring(float up, Vector3 push)
        {
            hVel = Flat(hVel) * .6f + push;
            Jump(up > 0 ? up : tune.springUp, AirKind.Spring);
            jumpHeldThisJump = false;
        }

        // ================================================================ movement & collision
        void DoMove(float dt)
        {
            Vector3 motion = (hVel + Vector3.up * vVel) * dt;
            bool wasGrounded = Grounded;
            var flags = cc.Move(motion);
            if ((flags & CollisionFlags.Above) != 0 && vVel > 0)
            {
                vVel = 0; ceilingHit = true;
                if (Physics.SphereCast(transform.position + Vector3.up * (Height - Radius - .1f), Radius * .8f, Vector3.up, out var ch, .5f, worldMask, QueryTriggerInteraction.Ignore))
                    foreach (var hb in ch.collider.GetComponentsInParent<IHeadBonkable>()) hb.OnHeadBonk(this);
            }

            ProbeGround(wasGrounded, dt);

            if (State == PState.Air && wallHitThisFrame) TryWallSlide();
            if (Grounded && (State == PState.Air || State == PState.Hurt && StateTime > .15f || State == PState.WallSlide)) { if (State != PState.Hurt) Land(); }
            if (Grounded) { coyoteT = tune.coyoteTime; if (State == PState.Ground && GroundTag != "Unsafe" && !platform) { safeT += dt; if (safeT > .5f) { lastSafePos = transform.position; safeT = 0; } } }
            // moving into something sideways at speed while running: stop
            if (Grounded && (flags & CollisionFlags.Sides) != 0 && State == PState.Ground && wallHitThisFrame && Vector3.Dot(hVel, Flat(wallHitN)) < 0)
                hVel = Vector3.ProjectOnPlane(hVel, Flat(wallHitN));
        }

        void ProbeGround(bool wasGrounded, float dt)
        {
            Vector3 p = transform.position;
            float snap = (wasGrounded && vVel <= 0 && State != PState.Air) ? tune.groundSnap : .08f;
            Grounded = false; groundCol = null;
            if (vVel > .1f && State != PState.Ground) return;
            if (Physics.SphereCast(p + Vector3.up * (Radius + .1f), Radius * .92f, Vector3.down, out var hit, .14f + snap, worldMask, QueryTriggerInteraction.Ignore))
            {
                // accurate normal: the sphere's contact normal is rounded on edges
                Vector3 n = hit.normal;
                if (Physics.Raycast(hit.point + Vector3.up * .3f, Vector3.down, out var ray, .5f, worldMask, QueryTriggerInteraction.Ignore) && ray.collider == hit.collider) n = ray.normal;
                float dist = hit.distance - (.1f + Radius * .08f);   // gap between feet and ground
                if (n.y > .2f)
                {
                    Grounded = true; GroundNormal = n; groundCol = hit.collider;
                    GroundTag = hit.collider.tag;
                    if (dist > .03f && dist < snap + .1f && vVel <= 0) cc.Move(Vector3.down * dist);
                    var mp = hit.collider.GetComponentInParent<MovingPlatform>();
                    if (mp != platform) { platform = mp; }
                    if (mp) mp.PlayerOn = true;
                }
            }
            if (!Grounded) { platform = null; GroundNormal = Vector3.up; }
        }

        void CarryWithPlatform(float dt)
        {
            if (!platform || !cc.enabled || State == PState.LedgeHang) return;
            if (!Grounded && State != PState.LedgeHang) return;
            Vector3 d = platform.Delta;
            if (platform.YawDelta != 0)
            {
                Vector3 rel = transform.position - platform.transform.position;
                d += Quaternion.Euler(0, platform.YawDelta, 0) * rel - rel;
                facing = Quaternion.Euler(0, platform.YawDelta, 0) * facing;
            }
            if (d.sqrMagnitude > 0) cc.Move(d);
        }

        void OnControllerColliderHit(ControllerColliderHit h)
        {
            if (Mathf.Abs(h.normal.y) < .35f && Vector3.Dot(h.moveDirection, h.normal) < -.1f)
            {
                wallHitThisFrame = true; wallHitN = h.normal;
            }
            var rb = h.rigidbody;
            if (rb && !rb.isKinematic) rb.AddForceAtPosition(h.moveDirection * 3f, h.point, ForceMode.Impulse);
        }

        void Teleport(Vector3 pos)
        {
            bool e = cc.enabled; cc.enabled = false; transform.position = pos; cc.enabled = e;
        }

        public void Warp(Vector3 pos) { Teleport(pos); hVel = Vector3.zero; vVel = -2; }

        /// Enemies, pickups, hazards, zones: one overlap per frame instead of relying on trigger callbacks.
        void Touch()
        {
            if (State == PState.Dead) return;
            Vector3 p = transform.position;
            int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * (Radius - .05f), p + Vector3.up * (Height - Radius + .05f), Radius + .1f, overlap, touchMask | Layers.EnemyMask, QueryTriggerInteraction.Collide);
            touchingNow.Clear();
            for (int i = 0; i < n; i++)
            {
                var c = overlap[i]; touchingNow.Add(c);
                bool fresh = !touching.Contains(c);
                var st = c.GetComponentInParent<IStompable>();
                if (st != null && st.Stompable)
                {
                    var b = st.StompBounds;
                    bool above = p.y > b.max.y - Mathf.Min(.45f, b.size.y * .45f);
                    bool falling = vVel < 1f || State == PState.PoundFall;
                    if (above && falling && State != PState.Hurt)
                    {
                        if (State == PState.PoundFall) { foreach (var gp in c.GetComponentsInParent<IGroundPoundable>()) gp.OnGroundPound(this); vVel = 8; }
                        else { st.OnStomp(this); Bounce(true); }
                        fx?.Stomp(p);
                        Haptics.Medium();
                        continue;
                    }
                    if (State == PState.Dive || State == PState.Roll || State == PState.BellySlide)
                    {
                        var pu = c.GetComponentInParent<IPunchable>();
                        if (pu != null && fresh) { pu.OnPunch(this, facing); fx?.PunchHit(c.bounds.center); continue; }
                    }
                }
                if (fresh) foreach (var t in c.GetComponentsInParent<ITouchable>()) t.OnTouch(this);
                foreach (var hz in c.GetComponentsInParent<IPlayerHazard>()) hz.OnPlayerTouch(this);
            }
            touching.Clear(); foreach (var c in touchingNow) touching.Add(c);
        }

        void Footsteps(float dt)
        {
            float spd = HSpeed; if (spd < 1.5f) { footT = 0; return; }
            footT += dt * spd / 2.3f;
            if (footT >= 1) { footT -= 1; fx?.Footstep(GroundTag, spd); }
        }

        public Vector3 LastSafePosition => lastSafePos;

        static Vector3 Flat(Vector3 v) { v.y = 0; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.zero; }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position + Vector3.up * .8f + facing * .75f, .7f);
        }
    }
}
