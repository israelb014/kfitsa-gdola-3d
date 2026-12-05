using UnityEngine;

namespace Kfitsa3D
{
    /// Every movement constant of the hero in one asset (Assets/Resources/MoveTuning.asset). Units: metres, seconds.
    [CreateAssetMenu(menuName = "Kfitsa3D/Move Tuning", fileName = "MoveTuning")]
    public class MoveTuning : ScriptableObject
    {
        [Header("Ground running")]
        public float walkSpeed = 3.5f;           // speed at a light stick tilt
        public float runSpeed = 9.5f;            // full tilt
        public float groundAccel = 34f;
        public float groundDecel = 42f;          // no input
        public float turnRateFast = 640f;        // degrees/s while running fast (wide arcs)
        public float turnRateSlow = 1800f;       // degrees/s near standstill
        public float crouchSpeed = 2.8f;

        [Header("Skid (sharp turn)")]
        public float skidMinSpeed = 6f;
        public float skidAngle = 125f;           // input vs. velocity angle that triggers a skid
        public float skidDecel = 48f;
        public float skidMaxTime = .32f;

        [Header("Air")]
        public float gravityUp = 40f;
        public float gravityDown = 58f;
        public float jumpCutMultiplier = 2.7f;   // extra gravity when jump is released while rising
        public float maxFallSpeed = 34f;
        public float airAccel = 24f;
        public float airDrag = 3f;               // without input
        public float airTurnRate = 540f;

        [Header("Jumps")]
        public float jump1 = 13f;
        public float jump2 = 15.6f;
        public float jump3 = 19.6f;
        public float jumpSpeedBonus = .08f;      // extra vertical per m/s of running speed
        public float comboWindow = .24f;         // time after landing to chain the next jump
        public float tripleMinSpeed = 5f;
        public float coyoteTime = .12f;
        public float jumpBuffer = .15f;

        [Header("Special jumps")]
        public float longJumpForward = 17.5f;
        public float longJumpUp = 9.6f;
        public float longJumpGravity = .72f;     // gravity multiplier while long jumping
        public float longJumpMinSpeed = 4.5f;
        public float backflipUp = 20.5f;
        public float backflipBack = 3.8f;
        public float sideFlipUp = 18.8f;
        public float sideFlipSide = 5.5f;

        [Header("Wall")]
        public float wallSlideSpeed = 4.2f;
        public float wallStickTime = .14f;       // brief hold before sliding down
        public float wallJumpUp = 15f;
        public float wallJumpOut = 8.8f;
        public float wallJumpLock = .2f;         // steering towards the wall is ignored for this long

        [Header("Ground pound")]
        public float poundHang = .3f;
        public float poundSpeed = 36f;
        public float poundLandStun = .28f;
        public float poundJumpUp = 19.2f;        // jump right after landing

        [Header("Dive and roll")]
        public float diveForward = 15f;
        public float diveUp = 6.5f;
        public float diveGravity = .9f;
        public float bellySlideFriction = 13f;
        public float rollSpeed = 13.5f;
        public float rollTime = .45f;
        public float rollJumpUp = 11.5f;
        public float rollJumpKeep = 1.05f;       // horizontal speed kept by a roll/dive jump

        [Header("Ledge")]
        public float ledgeMinHeight = .95f;      // ledge top above the feet
        public float ledgeMaxHeight = 1.85f;
        public float ledgeHangDrop = 1.5f;       // feet below the ledge top while hanging
        public float ledgeClimbTime = .55f;
        public float ledgeRegrabDelay = .35f;

        [Header("Slopes and steps")]
        public float slideSlopeAngle = 44f;
        public float slideAccel = 26f;
        public float slideMaxSpeed = 17f;
        public float stepHeight = .42f;
        public float groundSnap = .45f;

        [Header("Water")]
        public float swimSpeed = 5f;
        public float swimJumpUp = 13f;
        public float buoyancy = 18f;

        [Header("Damage and bounce")]
        public float hurtKnockback = 7f;
        public float hurtUp = 8f;
        public float hurtTime = .5f;
        public float invulnTime = 1.6f;
        public float stompBounce = 13f;
        public float stompBounceHeld = 17.5f;
        public float springUp = 26f;
    }
}
