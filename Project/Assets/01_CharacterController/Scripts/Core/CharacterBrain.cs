// Miguel Rodríguez Gallego
using UnityEngine;

namespace Gameplay.CharacterController
{
    public struct MoveInput
    {
        /// <summary> Stick or WASD, x right and y forward, length up to 1 </summary>
        public Vector2 Move;
        /// <summary> Facing, degrees about +y </summary>
        public float Yaw;
        public bool JumpPressed, JumpHeld, Sprint;
    }

    public sealed class MovementSettings
    {
        public float WalkSpeed = 5f, SprintSpeed = 8.5f;
        public float GroundAcceleration = 60f, AirAcceleration = 14f;
        public float JumpHeight = 1.25f;
        public float Gravity = 25f;
        /// <summary> Gravity is multiplied by this while rising with the button released: tapping gives a short hop </summary>
        public float JumpCutGravity = 2.5f;
        /// <summary> A jump is still allowed this long after walking off an edge </summary>
        public float CoyoteTime = 0.1f;
        /// <summary> A press this long before landing still jumps on landing </summary>
        public float JumpBuffer = 0.12f;
    }

    /// <summary>
    ///     Turns input into velocity and velocity into motor moves: acceleration, gravity, a jump of a set height,
    ///     coyote time, jump buffering and riding on moving platforms
    /// </summary>
    public sealed class CharacterBrain
    {
        public readonly KinematicMotor Motor;
        public readonly MovementSettings Settings;
        public Vector3 Velocity;
        public float Yaw;
        public bool Jumping { get; private set; }
        public int Jumps { get; private set; }
        public MovingPlatform Platform { get; private set; }
        public Vector3 PlatformVelocity { get; private set; }
        public float AirTime { get; private set; }
        /// <summary> Degrees turned by spinning platforms so far </summary>
        public float PlatformTurn { get; private set; }

        float sinceGrounded = float.MaxValue, sinceJumpPressed = float.MaxValue;

        public CharacterBrain(KinematicMotor motor, MovementSettings settings)
        {
            Motor = motor;
            Settings = settings;
        }

        public float JumpSpeed => Mathf.Sqrt(2f * Settings.Gravity * Settings.JumpHeight);

        public void Step(MoveInput input, float dt)
        {
            // 1. Ride the platform we stand on: its motion since last step, applied as a move of its own
            Platform = Motor.Ground.Grounded && Motor.Ground.Collider != null ? Motor.Ground.Collider.GetComponentInParent<MovingPlatform>() : null;
            PlatformVelocity = Vector3.zero;
            if (Platform != null)
            {
                Vector3 carried = Platform.Carry(Motor.Position) - Motor.Position;
                PlatformVelocity = carried / dt;
                Motor.Move(carried, false);
                PlatformTurn += Platform.YawDelta;
                input.Yaw += Platform.YawDelta;
            }
            Yaw = input.Yaw;

            bool grounded = Motor.Ground.Grounded;
            sinceGrounded = grounded ? 0f : sinceGrounded + dt;
            sinceJumpPressed = input.JumpPressed ? 0f : sinceJumpPressed + dt;

            // 2. Horizontal: accelerate toward the wanted velocity
            Vector2 stick = Vector2.ClampMagnitude(input.Move, 1f);
            Quaternion facing = Quaternion.Euler(0f, input.Yaw, 0f);
            float speed = input.Sprint ? Settings.SprintSpeed : Settings.WalkSpeed;
            Vector3 wanted = facing * new Vector3(stick.x, 0f, stick.y) * speed;
            Vector3 horizontal = new Vector3(Velocity.x, 0f, Velocity.z);
            float acceleration = grounded ? Settings.GroundAcceleration : Settings.AirAcceleration;
            horizontal = Vector3.MoveTowards(horizontal, wanted, acceleration * dt);
            Velocity = new Vector3(horizontal.x, Velocity.y, horizontal.z);

            // 3. Jump: buffered press, coyote time after leaving the ground
            if (sinceJumpPressed <= Settings.JumpBuffer && sinceGrounded <= Settings.CoyoteTime && !Jumping)
            {
                // Leaving a platform keeps its velocity, as you would expect when jumping off a moving lift
                Velocity = horizontal + PlatformVelocity;
                Velocity.y = JumpSpeed + Mathf.Max(0f, PlatformVelocity.y);
                Jumping = true;
                Jumps++;
                sinceJumpPressed = sinceGrounded = float.MaxValue;
                grounded = false;
            }

            // 4. Gravity, integrated exactly over the step, so a jump peaks at JumpHeight whatever the frame rate
            Vector3 delta;
            if (grounded && !Jumping)
            {
                Velocity.y = 0f;
                // Walk along the ground plane, keeping the horizontal speed
                Vector3 h = horizontal * dt;
                Vector3 n = Motor.Ground.Normal;
                delta = h - Vector3.up * (Vector3.Dot(h, n) / Mathf.Max(0.2f, n.y));
            }
            else
            {
                float g = Settings.Gravity;
                if (Jumping && Velocity.y > 0f && !input.JumpHeld) g *= Settings.JumpCutGravity;
                delta = Velocity * dt + Vector3.down * (0.5f * g * dt * dt);
                Velocity.y -= g * dt;
            }

            Motor.Move(delta, grounded && !Jumping);

            // 5. React to what the move touched: lose the velocity that went into surfaces
            foreach (var normal in Motor.Contacts)
                if (Vector3.Dot(Velocity, normal) < 0f) Velocity -= normal * Vector3.Dot(Velocity, normal);
            if (Motor.HitCeiling && Velocity.y > 0f) Velocity.y = 0f;

            if (Motor.Ground.Grounded && Velocity.y <= 0f)
            {
                Jumping = false;
                Velocity.y = 0f;
                AirTime = 0f;
            }
            else AirTime += dt;
        }
    }
}
