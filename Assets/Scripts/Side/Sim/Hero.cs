using UnityEngine;

namespace Kfitsa3D.Side
{
    /// The hero's controller: the original game's run/jump physics (variable height, coyote time, buffer, apex float,
    /// corner correction, ledge assist) plus a wall slide and wall jump, a ground pound and crouching.
    public class Hero : Body
    {
        public bool big, crouching, skidding, jumping, dead, pounding, wallSliding, shield;
        public int facing = 1, wallDir;
        public float invuln, landSpeed, poundT;
        public float coyote, buffer, riseGravity = Tune.RiseGravity, fallStartVy, wallLock, wallStickT;
        public bool wasGrounded = true, plainJump;
        public float airTime;

        public Hero Copy(World nw) { var c = (Hero)MemberwiseClone(); c.w = nw; return c; }

        public void SetBig(bool b) { big = b; Resize(); }

        void Resize()
        {
            wdt = big ? Tune.BigW : Tune.SmallW;
            h = big ? (crouching ? Tune.BigCrouchH : Tune.BigH) : (crouching ? Tune.CrouchH : Tune.SmallH);
        }

        bool RoomToStand()
        {
            float full = big ? Tune.BigH : Tune.SmallH;
            return !SolidAround(Left, Right, y + h, y + full);
        }

        public void Step(float dt, Pad p)
        {
            if (dead) { vy -= 40f * dt; y += vy * dt; return; }
            invuln = Mathf.Max(0, invuln - dt);
            coyote -= dt; buffer -= dt; wallLock -= dt; wallStickT -= dt;
            if (p.jumpPressed) buffer = Tune.JumpBuffer;
            airTime = grounded ? 0 : airTime + dt;

            bool wantCrouch = p.down && grounded && !pounding;
            if (wantCrouch && !crouching) { crouching = true; Resize(); }
            else if (!wantCrouch && crouching && RoomToStand()) { crouching = false; Resize(); }

            if (!grounded && p.downPressed && !pounding && !wallSliding && airTime > .06f)
            {
                pounding = true; poundT = Tune.PoundHover; vx = 0; vy = 0; jumping = false;
                w.Emit(Ev.PoundStart, x, y);
            }
            if (pounding) { Pound(dt); return; }

            Horizontal(dt, p);
            if (!TryJump()) TryWallJump();
            Vertical(dt, p);
        }

        void Pound(float dt)
        {
            if (poundT > 0) { poundT -= dt; vy = 0; return; }
            vy = -Tune.PoundSpeed;
            MoveY(vy * dt);
            if (grounded)
            {
                pounding = false; jumping = false;
                w.PoundLanded(this);
                landSpeed = Tune.PoundSpeed; wasGrounded = true; fallStartVy = 0;
            }
        }

        void Horizontal(float dt, Pad p)
        {
            float dir = p.x, max = p.run ? Tune.RunSpeed : Tune.WalkSpeed, rate;
            bool wasSkid = skidding;
            skidding = false;
            if (grounded)
            {
                if (crouching) { dir = 0; rate = Tune.CrouchFriction; }
                else if (dir != 0 && vx * dir < -0.2f) { rate = Tune.SkidDecel; skidding = true; }
                else if (dir == 0 || Mathf.Abs(vx) > max) rate = Tune.Friction;
                else rate = p.run ? Tune.RunAccel : Tune.WalkAccel;
                if (dir != 0) facing = (int)dir;
            }
            else
            {
                if (wallLock > 0) rate = 0;                      // just kicked off a wall: no steering for a moment
                else if (dir == 0) rate = 0;
                else if (vx * dir < 0) rate = Tune.AirReverse;
                else if (Mathf.Abs(vx) > max) rate = 0;
                else rate = Tune.AirAccel;
                if (dir != 0 && wallLock <= 0) facing = (int)dir;
            }
            if (skidding && !wasSkid && Mathf.Abs(vx) > 4f) w.Emit(Ev.Skid, x, y);
            vx = Mathf.MoveTowards(vx, dir * max, rate * dt);
            float speed = vx;
            if (MoveX(vx * dt) && !grounded && dir != 0 && speed * dir > 0) LedgeStep((int)dir, speed);
        }

        void LedgeStep(int dir, float speed)
        {
            if (vy > Tune.LedgeMaxRise) return;
            int col = Mathf.FloorToInt(dir > 0 ? Right + .01f : Left - .01f), row = RowLo, top = row + 1;
            if (!w.Solid(col, row) || top - y > Tune.LedgeAssist) return;
            float nx = x + dir * .08f, left = nx - wdt / 2, right = nx + wdt / 2;
            for (int r = top; r <= Mathf.FloorToInt(top + h - .001f); r++)
                for (int c = Mathf.FloorToInt(left + .001f); c <= Mathf.FloorToInt(right - .001f); c++)
                    if (w.Solid(c, r)) return;
            x = nx; y = top; vy = 0; vx = speed * .7f;
        }

        bool TryJump()
        {
            if (buffer <= 0 || !(grounded || coyote > 0)) return false;
            if (crouching && !RoomToStand()) return false;
            if (crouching) { crouching = false; Resize(); }
            float t = plainJump ? 0 : Mathf.InverseLerp(Tune.WalkSpeed, Tune.RunSpeed, Mathf.Abs(vx));
            vy = Mathf.Lerp(Tune.JumpSpeed, Tune.RunJumpSpeed, t) * (big ? Tune.BigJumpScale : 1);
            riseGravity = Mathf.Lerp(Tune.RiseGravity, Tune.RunRiseGravity, t);
            jumping = true; grounded = false; wasGrounded = false; buffer = 0; coyote = 0;
            w.Emit(Ev.Jump, x, y, big ? 1 : 0);
            return true;
        }

        void TryWallJump()
        {
            if (buffer <= 0 || grounded || !(wallSliding || wallStickT > 0) || wallDir == 0) return;
            vx = -wallDir * Tune.WallJumpVx; vy = Tune.WallJumpVy * (big ? 1.04f : 1);
            facing = -wallDir; wallLock = Tune.WallJumpLock;
            jumping = true; riseGravity = Tune.RiseGravity; buffer = 0; wallSliding = false; wallStickT = 0;
            w.Emit(Ev.WallJump, x + wallDir * wdt / 2, y + h * .5f, wallDir);
        }

        bool TouchingWall(int dir)
        {
            int col = Mathf.FloorToInt(dir > 0 ? Right + .03f : Left - .03f);
            int lo = Mathf.FloorToInt(y + .15f), hi = Mathf.FloorToInt(Top - .15f);
            for (int r = lo; r <= hi; r++) if (w.Solid(col, r)) return true;
            return false;
        }

        void Vertical(float dt, Pad p)
        {
            float g, maxFall = Tune.MaxFall;
            if (vy > 0) g = jumping && p.jumpHeld ? riseGravity : (jumping ? Tune.CutGravity : Tune.FallGravity);
            else g = Tune.FallGravity;
            if (jumping && p.jumpHeld && Mathf.Abs(vy) < Tune.ApexSpeed) g = riseGravity * Tune.ApexGravityScale;
            vy = Mathf.Max(vy - g * dt, -maxFall);

            // wall slide: falling while pushing into a wall
            bool slide = !grounded && vy < 0 && p.x != 0 && TouchingWall(p.x);
            if (slide)
            {
                if (!wallSliding) w.Emit(Ev.WallSlide, x, y, p.x);
                wallSliding = true; wallDir = p.x; wallStickT = Tune.WallStick;
                vy = Mathf.Max(vy, -Tune.WallSlideMax);
            }
            else wallSliding = false;

            if (vy < 0) fallStartVy = vy;
            MoveY(vy * dt);

            if (grounded)
            {
                jumping = false; wallSliding = false;
                if (!wasGrounded && fallStartVy < -6f) { landSpeed = -fallStartVy; w.Emit(Ev.Land, x, y, (int)landSpeed); }
                fallStartVy = 0;
            }
            else if (wasGrounded && !jumping) coyote = Tune.Coyote;
            wasGrounded = grounded;
        }

        protected override void HitHead(int row, int hits, int col)
        {
            if (hits == 1)
            {
                bool leftEdge = Right - col <= col + 1 - Left;
                float clip = leftEdge ? Right - col : col + 1 - Left;
                if (clip < Tune.CornerNudge)
                {
                    float nx = leftEdge ? col - wdt / 2 - .002f : col + 1 + wdt / 2 + .002f;
                    int side = Mathf.FloorToInt(leftEdge ? nx - wdt / 2 : nx + wdt / 2);
                    bool free = true;
                    for (int r = RowLo; r <= row; r++) free &= !w.Solid(side, r);
                    if (free) { x = nx; return; }
                }
            }
            base.HitHead(row, hits, col);
            int c = Mathf.FloorToInt(x);
            w.Bump(w.SolidFromBelow(c, row) ? c : col, row);
        }

        public void Launch(float speed)
        {
            vy = speed; pounding = false;
            jumping = true; grounded = false; wasGrounded = false; coyote = 0; buffer = 0;
            riseGravity = Tune.RiseGravity;
        }

        public void Stomped(bool held)
        {
            vy = held || buffer > 0 ? Tune.StompBounceHeld : Tune.StompBounce;
            jumping = true; grounded = false; wasGrounded = false; coyote = 0; buffer = 0; pounding = false;
            riseGravity = Tune.RiseGravity;
        }
    }
}
