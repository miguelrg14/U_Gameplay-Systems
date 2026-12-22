// Miguel Rodríguez Gallego
using System;
using UnityEngine;

namespace Gameplay.MotionMatching
{
    /// <summary>
    ///     A body moved by whatever frame of the recordings suits best. Ten times a second it asks for a better one; when it
    ///     jumps, the difference with the pose before is kept and fades away, so nothing is ever seen to jump
    /// </summary>
    public sealed class Walker
    {
        public readonly Matcher Matcher;
        readonly MotionData data;

        public bool Inertial = true, LockFeet = true;
        public float SearchEvery = 0.1f, BlendHalflife = 0.09f, Pull = 0.25f;

        // Where the player asks to be, moved by springs alone, and where the body is
        public Vector2 Wanted, WantedVelocity, Position;
        Vector2 wantedAcceleration;
        public float WantedYaw, Yaw;
        float wantedRate, untilSearch;
        Vector2 lastGoal;

        public int Frame { get; private set; }
        public int From { get; private set; }
        public int Jumps { get; private set; }
        public float SinceJump { get; private set; } = 9;
        public float Cost { get; private set; }
        public bool Searched { get; private set; }
        public readonly float[] Pose = new float[PoseMap.Size];
        readonly float[] offset = new float[PoseMap.Size], offsetRate = new float[PoseMap.Size], query = new float[Matcher.Size];
        public readonly Vector2[] Places = new Vector2[3], Ways = new Vector2[3];

        readonly bool[] locked = new bool[2];
        readonly Vector2[] lockedAt = new Vector2[2];
        readonly Vector3[] footOffset = new Vector3[2], footOffsetRate = new Vector3[2], lastFoot = new Vector3[2];
        /// <summary> How fast each planted foot slips over the floor, in metres a second. It should not </summary>
        public readonly float[] Slip = new float[2];
        public bool Planted(int side) => data.Contact[Frame * 2 + side];

        public Walker(Matcher matcher)
        {
            Matcher = matcher;
            data = matcher.Data;
            Frame = 30;
            Array.Copy(data.Pose, Frame * PoseMap.Size, Pose, 0, PoseMap.Size);
            for (int side = 0; side < 2; side++) lastFoot[side] = FootInWorld(side);
        }

        public void Step(Vector2 goal, float goalYaw)
        {
            const float dt = MotionData.Dt;
            Foresee(goal, goalYaw);
            Searched = false;
            untilSearch -= dt;
            bool changed = (goal - lastGoal).magnitude > 0.8f;
            if (untilSearch <= 0 || changed || data.EndOfTake(Frame) - Frame < 2)
            {
                Search();
                untilSearch = SearchEvery;
            }
            lastGoal = goal;
            Springs.Move(ref Wanted, ref WantedVelocity, ref wantedAcceleration, goal, MotionData.VelocityHalflife, dt);
            Springs.Turn(ref WantedYaw, ref wantedRate, goalYaw, MotionData.TurnHalflife, dt);

            Frame++;
            SinceJump += dt;
            Vector2 move = Springs.Out(data.Velocity[Frame], Yaw) * dt;
            Position += move;
            Yaw = Springs.Wrap(Yaw + data.TurnRate[Frame] * dt);
            // The recordings never go exactly where asked. A pull towards it, never more than a share of what the body
            // moves anyway, keeps them together without anyone seeing it skate
            Vector2 apart = Wanted - Position;
            Position += Vector2.ClampMagnitude(apart * 0.08f, move.magnitude * Pull);
            float turn = Springs.Wrap(WantedYaw - Yaw), most = (Mathf.Abs(data.TurnRate[Frame]) + data.Velocity[Frame].magnitude * 0.6f) * dt * Pull;
            Yaw = Springs.Wrap(Yaw + Mathf.Clamp(turn * 0.08f, -most, most));

            int o = Frame * PoseMap.Size;
            for (int k = 0; k < PoseMap.Size; k++)
            {
                Springs.Fade(ref offset[k], ref offsetRate[k], BlendHalflife, dt);
                Pose[k] = data.Pose[o + k] + offset[k];
            }
            Feet(dt);
        }

        /// <summary> Where the springs will take the player's wish in a third, two thirds and one second, seen from the body </summary>
        void Foresee(Vector2 goal, float goalYaw)
        {
            for (int i = 0; i < 3; i++)
            {
                float t = (i + 1) / 3f;
                Vector2 at = Wanted, v = WantedVelocity, a = wantedAcceleration;
                float yaw = WantedYaw, rate = wantedRate;
                Springs.Move(ref at, ref v, ref a, goal, MotionData.VelocityHalflife, t);
                Springs.Turn(ref yaw, ref rate, goalYaw, MotionData.TurnHalflife, t);
                Places[i] = Springs.In(at - Position, Yaw);
                Ways[i] = Springs.Heading(yaw - Yaw);
            }
        }

        void Search()
        {
            Searched = true;
            Matcher.Query(Frame, Places, Ways, query);
            bool ending = data.EndOfTake(Frame) - Frame < 25;
            // Going on as now must be beaten, not matched: no jumping between frames that are as good
            float best = ending ? float.MaxValue : Matcher.Cost(Frame, query) * 0.98f;
            int found = Matcher.Search(query, ref best);
            if (found < 0 || Math.Abs(found - Frame) < 8 && !ending)
            {
                Cost = Matcher.Cost(Frame, query);
                return;
            }
            Cost = best;
            Jumps++;
            SinceJump = 0;
            From = Frame;
            for (int k = 0; k < PoseMap.Size && Inertial; k++)
            {
                offset[k] += data.Pose[Frame * PoseMap.Size + k] - data.Pose[found * PoseMap.Size + k];
                if (k == PoseMap.YawL || k == PoseMap.YawR) offset[k] = Springs.Wrap(offset[k]);
                offsetRate[k] += data.Rate[Frame * PoseMap.Size + k] - data.Rate[found * PoseMap.Size + k];
            }
            if (!Inertial)
            {
                Array.Clear(offset, 0, offset.Length);
                Array.Clear(offsetRate, 0, offsetRate.Length);
            }
            Frame = found;
        }

        public Vector3 FootInWorld(int side)
        {
            int o = PoseMap.Foot(side);
            var flat = Position + Springs.Out(new Vector2(Pose[o], Pose[o + 2]), Yaw);
            return new Vector3(flat.x, Math.Max(0, Pose[o + 1]), flat.y);
        }

        /// <summary> A foot the recording says is on the floor stays exactly where it landed until it lifts, or the body has gone too far </summary>
        void Feet(float dt)
        {
            for (int side = 0; side < 2; side++)
            {
                Vector3 free = FootInWorld(side);
                bool down = Planted(side);
                if (LockFeet)
                {
                    bool was = locked[side];
                    var flat = new Vector2(free.x, free.z);
                    if (down && !was)
                    {
                        locked[side] = true;
                        lockedAt[side] = new Vector2(lastFoot[side].x, lastFoot[side].z);
                        // Too far from where it should be: it lands there instead
                        if ((lockedAt[side] - flat).magnitude > 0.2f) lockedAt[side] = flat;
                    }
                    else if (was && (!down || (lockedAt[side] - flat).magnitude > 0.28f))
                    {
                        locked[side] = false;
                    }
                    Vector3 target = locked[side] ? new Vector3(lockedAt[side].x, free.y, lockedAt[side].y) : free;
                    if (was != locked[side]) footOffset[side] = lastFoot[side] - target;
                    footOffset[side] *= (float)Math.Exp(-0.6931472f * dt / 0.045f);
                    if (locked[side] && footOffset[side].magnitude < 0.004f) footOffset[side] = Vector3.zero;
                    free = target + footOffset[side];
                    free.y = Math.Max(0, free.y);
                    Vector2 local = Springs.In(new Vector2(free.x, free.z) - Position, Yaw);
                    int o = PoseMap.Foot(side);
                    Pose[o] = local.x;
                    Pose[o + 1] = free.y;
                    Pose[o + 2] = local.y;
                }
                var moved = free - lastFoot[side];
                Slip[side] = down ? new Vector2(moved.x, moved.z).magnitude / dt : 0;
                lastFoot[side] = free;
            }
        }
    }
}
