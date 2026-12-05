namespace Kfitsa3D.Side
{
    /// Every movement constant, in tiles and seconds (1 tile = 1 Unity unit). Ground, jump and enemy numbers are the
    /// original 2D game's (Kfitsa/Tune.cs), so the world 1 layouts play the same; the rest is the Wonder-style moveset.
    public static class Tune
    {
        public const float SimHz = 120f, Dt = 1f / SimHz;

        // Ground: gradual acceleration, a skid when reversing, run while the run button is held
        public const float WalkSpeed = 5.9f, RunSpeed = 9.6f;
        public const float WalkAccel = 9f, RunAccel = 13f;
        public const float Friction = 12f, SkidDecel = 26f, CrouchFriction = 7f;
        public const float AirAccel = 10f, AirReverse = 16f;

        // Jump: launch speed and rise gravity blend from walk to run with ground speed; release cuts the rise
        public const float JumpSpeed = 16.2f, RunJumpSpeed = 19.9f;
        public const float BigJumpScale = 1.1f;          // the big form jumps about a tile higher (as in the original)
        public const float RiseGravity = 28f, RunRiseGravity = 34f;
        public const float CutGravity = 98f;
        public const float FallGravity = 72f;            // stronger on the way down
        public const float ApexSpeed = 1.6f, ApexGravityScale = 0.5f;   // a short float at the top while held
        public const float MaxFall = 17f;
        public const float Coyote = 0.10f, JumpBuffer = 0.12f;
        public const float CornerNudge = 0.42f, LedgeAssist = 0.42f, LedgeMaxRise = 5f, PlatformCatch = 0.22f;

        // Wall slide and wall jump
        public const float WallSlideMax = 4.2f, WallJumpVx = 7.8f, WallJumpVy = 16.8f, WallJumpLock = 0.16f, WallStick = 0.08f;

        // Ground pound: a spin in place, then straight down
        public const float PoundHover = 0.22f, PoundSpeed = 27f, PoundBounce = 7f;

        // Enemies and hits
        public const float StompBounce = 13f, StompBounceHeld = 18f;
        public const float EnemySpeed = 1.9f, EnemyGravity = 60f;
        public const float Invulnerable = 1.6f;

        // Level things
        public const float SpringSpeed = 22f, CrumbleDelay = .5f, CrumbleBack = 3.5f;
        public const float MagicSeconds = 26f;
        public const float PickupSpeed = 2.6f;

        // Hitboxes (feet at y, centre at x)
        public const float SmallW = .75f, SmallH = 1.15f, BigW = .95f, BigH = 1.85f, CrouchH = .72f, BigCrouchH = 1.1f;
    }

    /// One frame of buttons, as the simulation sees them.
    public struct Pad
    {
        public sbyte x; public bool run, up, down, jumpPressed, jumpHeld, downPressed;
        public static Pad None => default;
    }
}
