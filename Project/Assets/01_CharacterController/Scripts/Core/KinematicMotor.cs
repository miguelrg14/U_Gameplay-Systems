// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.CharacterController
{
    public sealed class MotorSettings
    {
        public float Radius = 0.35f;
        public float Height = 1.8f;
        /// <summary> Gap kept between the capsule and every surface, so the next cast never starts inside one </summary>
        public float Skin = 0.015f;
        /// <summary> Steepest ground, in degrees, that counts as floor; steeper is wall </summary>
        public float SlopeLimit = 50f;
        public float StepHeight = 0.4f;
        /// <summary> How far down the capsule is pulled to stay on the ground when walking over a crest or down stairs </summary>
        public float SnapDistance = 0.45f;
        public bool StepUp = true;
        public bool SnapToGround = true;
        public int MaxSlides = 5;
        public int LayerMask = Physics.DefaultRaycastLayers;
    }

    public struct GroundInfo
    {
        public bool Found;
        public bool Walkable;
        public Vector3 Point, Normal;
        public float Angle;
        public float Distance;
        public Collider Collider;

        public bool Grounded => Found && Walkable;
    }

    /// <summary>
    ///     A capsule moved by sweeps instead of forces: every move is a capsule cast, stopped a skin short of what it
    ///     hits and slid along that surface; floors are told from walls by their slope, low walls are stepped over,
    ///     and the capsule is pulled back onto the ground when it would otherwise float off a crest or a stair.
    ///     <see cref="Position"/> is the bottom of the capsule.
    /// </summary>
    public sealed class KinematicMotor
    {
        public readonly MotorSettings Settings;
        public Vector3 Position;
        public GroundInfo Ground;

        /// <summary> Surfaces touched during the last move (their normals as used for sliding) </summary>
        public readonly List<Vector3> Contacts = new List<Vector3>();
        public bool HitCeiling { get; private set; }
        public int LastSlides { get; private set; }
        public float LastStepUp { get; private set; }
        public float LastSnap { get; private set; }
        public int TotalSteps { get; private set; }

        readonly CapsuleCollider body;
        readonly RaycastHit[] hits = new RaycastHit[32];
        readonly Collider[] overlaps = new Collider[16];
        static readonly Vector3 Up = Vector3.up;

        /// <param name="body"> The character's own collider: used for depenetration and never hit by its own casts </param>
        public KinematicMotor(CapsuleCollider body, MotorSettings settings, Vector3 position)
        {
            this.body = body;
            Settings = settings;
            Position = position;
            SyncBody();
        }

        float CosLimit => Mathf.Cos(Settings.SlopeLimit * Mathf.Deg2Rad);
        bool IsWalkable(Vector3 normal) => Vector3.Dot(normal, Up) >= CosLimit - 1e-4f;

        void SyncBody()
        {
            body.radius = Settings.Radius;
            body.height = Settings.Height;
            body.direction = 1;
            body.center = new Vector3(0f, Settings.Height / 2f, 0f);
            body.transform.SetPositionAndRotation(Position, Quaternion.identity);
            body.transform.localScale = Vector3.one;
        }

        void Ends(Vector3 position, out Vector3 bottom, out Vector3 top)
        {
            bottom = position + Up * Settings.Radius;
            top = position + Up * (Settings.Height - Settings.Radius);
        }

        /// <summary> Nearest hit of a capsule sweep, ignoring our own collider and anything we already overlap </summary>
        bool Sweep(Vector3 position, Vector3 direction, float distance, out RaycastHit nearest)
        {
            Ends(position, out var a, out var b);
            int count = Physics.CapsuleCastNonAlloc(a, b, Settings.Radius, direction, hits, distance, Settings.LayerMask, QueryTriggerInteraction.Ignore);
            nearest = default;
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.collider == body || hit.distance <= 0f) continue; // distance 0: overlapping at the start
                if (hit.distance < best)
                {
                    best = hit.distance;
                    nearest = hit;
                }
            }
            return best < float.MaxValue;
        }

        /// <summary>
        ///     Pushes the capsule out of anything it overlaps (a platform that moved into it, a spawn inside a wall).
        ///     A few passes, since leaving one collider can push into another
        /// </summary>
        public void Depenetrate()
        {
            for (int pass = 0; pass < 4; pass++)
            {
                body.transform.position = Position;
                Ends(Position, out var a, out var b);
                int count = Physics.OverlapCapsuleNonAlloc(a, b, Settings.Radius, overlaps, Settings.LayerMask, QueryTriggerInteraction.Ignore);
                bool moved = false;
                for (int i = 0; i < count; i++)
                {
                    var other = overlaps[i];
                    if (other == body) continue;
                    if (Physics.ComputePenetration(body, Position, Quaternion.identity, other, other.transform.position, other.transform.rotation,
                                                   out var direction, out float depth) && depth > 0f)
                    {
                        Position += direction * (depth + Settings.Skin * 0.5f);
                        body.transform.position = Position;
                        moved = true;
                    }
                }
                if (!moved) break;
            }
        }

        /// <summary>
        ///     Moves along <paramref name="delta"/>, sliding along what it hits. With <paramref name="onGround"/> a steep
        ///     surface is treated as a vertical wall, so walking can never push the capsule up a slope it may not climb.
        ///     Returns true if a wall (not floor or ceiling) stopped part of the move
        /// </summary>
        bool Slide(ref Vector3 position, Vector3 delta, bool onGround, bool record)
        {
            Vector3 remaining = delta;
            Vector3 previousNormal = Vector3.zero;
            bool blockedByWall = false;
            for (int i = 0; i < Settings.MaxSlides && remaining.sqrMagnitude > 1e-12f; i++)
            {
                if (record) LastSlides = i + 1;
                float distance = remaining.magnitude;
                Vector3 direction = remaining / distance;
                if (!Sweep(position, direction, distance + Settings.Skin, out var hit))
                {
                    position += remaining;
                    break;
                }
                float travel = Mathf.Max(0f, hit.distance - Settings.Skin);
                position += direction * travel;
                remaining = direction * (distance - travel);

                Vector3 normal = hit.normal;
                if (record && normal.y < -0.3f) HitCeiling = true;
                if (onGround && !IsWalkable(normal) && normal.y > -0.3f)
                {
                    // A wall to someone walking: only its horizontal part pushes back
                    Vector3 flat = Vector3.ProjectOnPlane(normal, Up);
                    if (flat.sqrMagnitude > 1e-8f) normal = flat.normalized;
                    blockedByWall = true;
                }
                else if (!IsWalkable(normal) && normal.y > -0.3f) blockedByWall = true;
                if (record) Contacts.Add(normal);

                remaining = Vector3.ProjectOnPlane(remaining, normal);
                // In a crease between two surfaces, move only along their common edge
                if (i > 0 && Vector3.Dot(remaining, previousNormal) < 0f)
                {
                    Vector3 crease = Vector3.Cross(previousNormal, normal);
                    remaining = crease.sqrMagnitude > 1e-8f ? Vector3.Project(remaining, crease.normalized) : Vector3.zero;
                }
                previousNormal = normal;
            }
            return blockedByWall;
        }

        /// <summary> True normal of the surface under a sweep hit: a capsule meeting an edge reports a rounded normal </summary>
        bool WalkableAt(RaycastHit hit, out Vector3 surfaceNormal)
        {
            surfaceNormal = hit.normal;
            if (IsWalkable(hit.normal)) return true;
            var ray = new Ray(hit.point + Up * 0.05f - Vector3.ProjectOnPlane(hit.normal, Up).normalized * 0.01f, -Up);
            if (!hit.collider.Raycast(ray, out var surface, 0.1f) || !IsWalkable(surface.normal)) return false;
            surfaceNormal = surface.normal;
            return true;
        }

        /// <summary>
        ///     One move. <paramref name="snap"/>: the caller is on the ground and not jumping, so the capsule may be pulled
        ///     down onto ground found within <see cref="MotorSettings.SnapDistance"/>
        /// </summary>
        public void Move(Vector3 delta, bool snap)
        {
            Contacts.Clear();
            HitCeiling = false;
            LastSlides = 0;
            LastStepUp = 0f;
            LastSnap = 0f;
            Depenetrate();
            bool grounded = Ground.Grounded;
            Vector3 start = Position;

            Vector3 position = start;
            bool blocked = Slide(ref position, delta, grounded, true);

            // Step up: lift, move the horizontal part again, then put the capsule down on what is below. Kept only if
            // it lands on walkable ground no higher than the step height and gets further than the plain move
            Vector3 horizontal = Vector3.ProjectOnPlane(delta, Up);
            if (Settings.StepUp && grounded && blocked && horizontal.sqrMagnitude > 1e-10f)
            {
                Vector3 stepped = start;
                float lift = Settings.StepHeight;
                if (Sweep(stepped, Up, lift + Settings.Skin, out var ceiling)) lift = Mathf.Max(0f, ceiling.distance - Settings.Skin);
                stepped += Up * lift;
                Slide(ref stepped, horizontal, true, false);
                if (Sweep(stepped, -Up, lift + Settings.Skin * 2f, out var floor) && WalkableAt(floor, out _))
                {
                    stepped -= Up * Mathf.Max(0f, floor.distance - Settings.Skin);
                    // The capsule may rest on the rounded edge, part way up: measure the real top with a ray just past it
                    float rise = stepped.y - start.y;
                    Vector3 ahead = horizontal.normalized * 0.02f;
                    if (Physics.Raycast(new Vector3(floor.point.x, start.y + Settings.StepHeight + 0.2f, floor.point.z) + ahead, -Up, out var top,
                                        Settings.StepHeight + 0.4f, Settings.LayerMask, QueryTriggerInteraction.Ignore))
                        rise = Mathf.Max(rise, top.point.y - (start.y - Settings.Skin));
                    float plainGain = Vector3.ProjectOnPlane(position - start, Up).magnitude;
                    float stepGain = Vector3.ProjectOnPlane(stepped - start, Up).magnitude;
                    if (rise > Settings.Skin && rise <= Settings.StepHeight + Settings.Skin && stepGain > plainGain + 1e-3f)
                    {
                        position = stepped;
                        Contacts.Clear(); // the riser stopped only the plain move, so it should not slow the character
                        LastStepUp = rise;
                        TotalSteps++;
                    }
                }
            }
            Position = position;
            ProbeGround(snap && grounded && Settings.SnapToGround);
            body.transform.position = Position;
        }

        /// <summary> Looks for ground just below; with <paramref name="snap"/>, further below, and moves down onto it </summary>
        public void ProbeGround(bool snap)
        {
            float reach = Settings.Skin * 3f + (snap ? Settings.SnapDistance : 0f);
            Ground = default;
            if (!Sweep(Position, -Up, reach, out var hit)) return;
            Ground.Found = true;
            Ground.Point = hit.point;
            Ground.Normal = hit.normal;
            Ground.Collider = hit.collider;
            Ground.Walkable = WalkableAt(hit, out var surfaceNormal);
            if (Ground.Walkable) Ground.Normal = surfaceNormal; // on an edge, the face below rather than the rounded contact
            Ground.Angle = Vector3.Angle(Ground.Normal, Up);
            Ground.Distance = hit.distance - Settings.Skin;

            if (Ground.Distance > Settings.Skin * 2f)
            {
                if (!(snap && Ground.Walkable))
                {
                    Ground.Found = false; // too far below to stand on
                    return;
                }
                LastSnap = Ground.Distance;
                Position -= Up * Ground.Distance;
                Ground.Distance = 0f;
            }
        }

        /// <summary> Puts the capsule somewhere directly and finds the ground there </summary>
        public void Teleport(Vector3 position)
        {
            Position = position + Up * Settings.Skin; // a skin above, so the ground below is found by the sweep
            body.transform.position = position;
            Depenetrate();
            ProbeGround(false);
        }
    }
}
