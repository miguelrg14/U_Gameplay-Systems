// Miguel Rodríguez Gallego
using UnityEngine;

namespace Gameplay.Rover
{
    public sealed class VehicleSettings
    {
        public float Mass = 600f;
        public float RestLength = 0.45f;
        public float WheelRadius = 0.35f;
        /// <summary> Spring stiffness per wheel, N/m </summary>
        public float Stiffness = 20000f;
        /// <summary> 1 = critically damped: the body settles without bouncing; below 1 it oscillates </summary>
        public float DampingRatio = 0.5f;
        /// <summary> Lateral force per m/s of sideways slip, per wheel </summary>
        public float LateralGrip = 5000f;
        /// <summary> Friction coefficient: a tyre can push at most μ times its load </summary>
        public float Friction = 1f;
        /// <summary> Total drive force at full throttle, shared by the wheels on the ground </summary>
        public float MotorForce = 4200f;
        public float MaxSpeed = 9f;
        /// <summary> Braking force per m/s of rolling speed, per wheel </summary>
        public float BrakeGrip = 5000f;
        public float RollingResistance = 0.02f;
        public float MaxSteer = 28f;
    }

    public struct WheelState
    {
        public Vector3 Mount;       // local, on the chassis
        public float SteerSign;     // +1 front, −1 rear (they turn the other way), 0 fixed
        public bool Grounded;
        public float Compression;   // metres the spring is shortened from its rest length
        public float CompressionSpeed;
        public float SpringForce;   // along the chassis up, newtons (≥ 0)
        public Vector3 Contact, Normal, TyreForce;
        public float SteerAngle;
        public float Spin;          // degrees, for drawing
        public float Slip;          // sideways speed at the contact, m/s
    }

    /// <summary>
    ///     A rigid body held up by one ray per wheel. Each ray finds the ground under its mount; the spring there pushes
    ///     with k·x + c·ẋ along the chassis up, and the tyre pushes along the ground against sideways slip and with the
    ///     motor, the sum kept inside the friction circle μ·N. No wheel colliders: the forces are all in this class
    /// </summary>
    public sealed class RaycastVehicle
    {
        public readonly Rigidbody Body;
        public readonly VehicleSettings Settings;
        public readonly WheelState[] Wheels;
        public int LayerMask = Physics.DefaultRaycastLayers;

        public RaycastVehicle(Rigidbody body, VehicleSettings settings, Vector3[] mounts, float[] steerSigns)
        {
            Body = body;
            Settings = settings;
            Wheels = new WheelState[mounts.Length];
            for (int i = 0; i < mounts.Length; i++)
            {
                Wheels[i].Mount = mounts[i];
                Wheels[i].SteerSign = steerSigns[i];
            }
            ApplyMass();
        }

        public void ApplyMass() => Body.mass = Settings.Mass;

        /// <summary> Mass each spring carries at rest, if the load is shared evenly </summary>
        public float CornerMass => Settings.Mass / Wheels.Length;

        /// <summary> c = 2 ζ √(k m) for the mass one spring carries </summary>
        public float Damping => 2f * Settings.DampingRatio * Mathf.Sqrt(Settings.Stiffness * CornerMass);

        /// <summary> Bounce frequency of the body on its springs, Hz </summary>
        public float NaturalFrequency => Mathf.Sqrt(Settings.Stiffness / CornerMass) / (2f * Mathf.PI);

        /// <summary> How far the springs sit compressed at rest on flat ground: m g / (n k) </summary>
        public float StaticCompression => Settings.Mass * -Physics.gravity.y / (Wheels.Length * Settings.Stiffness);

        public int GroundedCount
        {
            get
            {
                int n = 0;
                foreach (var w in Wheels)
                    if (w.Grounded) n++;
                return n;
            }
        }

        public float ForwardSpeed => Vector3.Dot(Body.linearVelocity, Body.transform.forward);

        /// <summary> Applies the wheel forces for one physics step. Call from FixedUpdate, before the simulation runs </summary>
        public void Step(float throttle, float steer, bool brake, float dt)
        {
            var t = Body.transform;
            Vector3 up = t.up;
            float reach = Settings.RestLength + Settings.WheelRadius;
            int grounded = 0;
            for (int i = 0; i < Wheels.Length; i++)
            {
                ref var w = ref Wheels[i];
                w.SteerAngle = steer * Settings.MaxSteer * w.SteerSign;
                Vector3 mount = t.TransformPoint(w.Mount);
                if (Physics.Raycast(mount, -up, out var hit, reach, LayerMask, QueryTriggerInteraction.Ignore))
                {
                    w.Grounded = true;
                    w.Compression = reach - hit.distance;
                    w.Contact = hit.point;
                    w.Normal = hit.normal;
                    grounded++;
                }
                else
                {
                    w.Grounded = false;
                    w.Compression = 0f;
                    w.Contact = mount - up * reach;
                    w.Normal = up;
                }
                // How fast the spring is shortening: the chassis closing on the ground at the mount. Taken from the body's
                // velocity rather than by differencing compressions, which would kick hard on the first frame of contact
                w.CompressionSpeed = w.Grounded ? -Vector3.Dot(Body.GetPointVelocity(mount), up) : 0f;
            }

            float damping = Damping;
            for (int i = 0; i < Wheels.Length; i++)
            {
                ref var w = ref Wheels[i];
                w.TyreForce = Vector3.zero;
                if (!w.Grounded)
                {
                    w.SpringForce = 0f;
                    w.Slip = 0f;
                    continue;
                }

                // Spring and damper; a spring cannot pull the body down onto the ground
                w.SpringForce = Mathf.Max(0f, Settings.Stiffness * w.Compression + damping * w.CompressionSpeed);
                Body.AddForceAtPosition(up * w.SpringForce, w.Contact, ForceMode.Force);

                // Tyre: directions along the ground
                Vector3 heading = Quaternion.AngleAxis(w.SteerAngle, up) * t.forward;
                Vector3 forward = Vector3.ProjectOnPlane(heading, w.Normal).normalized;
                Vector3 right = Vector3.Cross(w.Normal, forward);
                Vector3 velocity = Body.GetPointVelocity(w.Contact);
                float along = Vector3.Dot(velocity, forward);
                w.Slip = Vector3.Dot(velocity, right);

                float lateral = -w.Slip * Settings.LateralGrip;
                float longitudinal;
                if (brake) longitudinal = -along * Settings.BrakeGrip;
                else
                {
                    // Drive fades out toward the top speed; a little rolling resistance always
                    float drive = throttle * Settings.MotorForce / Mathf.Max(1, grounded);
                    if (Mathf.Sign(throttle) == Mathf.Sign(along)) drive *= Mathf.Clamp01(1f - Mathf.Abs(along) / Settings.MaxSpeed);
                    longitudinal = drive - Mathf.Clamp(along * 10f, -1f, 1f) * Settings.RollingResistance * w.SpringForce;
                }

                // Friction circle: the tyre can push at most μ N in any direction along the ground
                Vector2 force = new Vector2(longitudinal, lateral);
                float limit = Settings.Friction * w.SpringForce;
                if (force.magnitude > limit) force = force.normalized * limit;
                w.TyreForce = forward * force.x + right * force.y;
                Body.AddForceAtPosition(w.TyreForce, w.Contact, ForceMode.Force);

                w.Spin += along / Settings.WheelRadius * Mathf.Rad2Deg * dt;
            }
        }
    }
}
