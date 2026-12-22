// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.MotionMatching
{
    /// <summary> Where each number of a pose is. All are relative to the point on the floor under the body and the way it faces </summary>
    public static class PoseMap
    {
        public const int Hips = 0, Lean = 3, Shoulders = 5, FootL = 6, YawL = 9, PitchL = 10, FootR = 11, YawR = 14, PitchR = 15, HandL = 16, HandR = 19, Size = 22;
        public static int Foot(int side) => side == 0 ? FootL : FootR;
        public static int Hand(int side) => side == 0 ? HandL : HandR;
    }

    /// <summary>
    ///     Minutes of someone walking, running, stopping and turning, one frame after another and with no labels: what a
    ///     recording session gives. This one is made by a program that plants each foot and moves the body over it, so that
    ///     no recording has to be downloaded; everything after it would work the same with a real one
    /// </summary>
    public sealed class MotionData
    {
        public const float Dt = 1 / 60f, VelocityHalflife = 0.22f, TurnHalflife = 0.2f, Walk = 1.45f, Run = 4f;

        public readonly int Frames, Takes, PerTake;
        /// <summary> <see cref="PoseMap.Size"/> numbers a frame, and how fast each changes </summary>
        public readonly float[] Pose, Rate;
        /// <summary> How the body moves over the floor, seen from itself </summary>
        public readonly Vector2[] Velocity;
        public readonly float[] TurnRate;
        public readonly bool[] Contact;
        /// <summary> Where each take went, to look ahead along it </summary>
        public readonly Vector2[] Path;
        public readonly float[] Yaw;

        public MotionData(int takes, int seconds, int seed)
        {
            Takes = takes;
            PerTake = seconds * 60;
            Frames = takes * PerTake;
            Pose = new float[Frames * PoseMap.Size];
            Rate = new float[Frames * PoseMap.Size];
            Velocity = new Vector2[Frames];
            TurnRate = new float[Frames];
            Contact = new bool[Frames * 2];
            Path = new Vector2[Frames];
            Yaw = new float[Frames];
            for (int i = 0; i < takes; i++) Record(i * PerTake, new System.Random(seed + i * 7919));
        }

        public int EndOfTake(int frame) => (frame / PerTake + 1) * PerTake - 1;

        /// <summary> One take: someone told to go this way and that, at random, as in the "dance cards" given to actors </summary>
        void Record(int start, System.Random random)
        {
            int n = PerTake;
            var speed = new float[n];
            var push = new Vector2[n];
            Vector2 at = Vector2.zero, velocity = Vector2.zero, acceleration = Vector2.zero, goal = Vector2.zero;
            float yaw = 0, rate = 0, goalYaw = 0;
            int until = 60;
            for (int i = 0; i < n; i++)
            {
                if (i >= until)
                {
                    double what = random.NextDouble();
                    float pace = what < 0.22 ? 0 : what < 0.62 ? Walk : Run;
                    // Small changes of direction are more common than turning back
                    double turn = random.NextDouble() * 2 - 1;
                    goalYaw = Springs.Wrap(goalYaw + (float)(Math.Sign(turn) * Math.Pow(Math.Abs(turn), 1.6) * Math.PI));
                    goal = Springs.Heading(goalYaw) * pace;
                    until = i + 25 + (int)(random.NextDouble() * random.NextDouble() * 200);
                }
                Springs.Move(ref at, ref velocity, ref acceleration, goal, VelocityHalflife, Dt);
                Springs.Turn(ref yaw, ref rate, goalYaw, TurnHalflife, Dt);
                Path[start + i] = at;
                Yaw[start + i] = yaw;
                Velocity[start + i] = Springs.In(velocity, yaw);
                TurnRate[start + i] = rate;
                speed[i] = velocity.magnitude;
                push[i] = Springs.In(acceleration, yaw);
            }
            Plant(start, n, speed, push);
        }

        /// <summary> How much of its cycle each foot is on the floor, and how many cycles a second </summary>
        static float Duty(float v) => Mathf.Lerp(0.64f, 0.33f, Smooth((v - 1.6f) / 1.8f));
        static float Pace(float v) => 0.9f + 0.19f * v;

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3 - 2 * t);
        }

        void Plant(int start, int n, float[] speed, Vector2[] push)
        {
            // First, when each foot is down. Standing still, both stay down as soon as they are where they belong
            var phase = new float[n];
            var down = new[] { new bool[n], new bool[n] };
            var restSince = new[] { 0, 0 };
            float p = 0.1f;
            for (int i = 0; i < n; i++)
            {
                float duty = Duty(speed[i]);
                bool left = p < duty, right = (p + 0.5f) % 1 < duty;
                bool settled = speed[i] < 0.12f && left && right;
                if (settled)
                    for (int side = 0; side < 2 && settled; side++)
                    {
                        // Planted where the body was then: has it moved or turned away since?
                        int then = start + restSince[side];
                        settled = (Path[start + i] - Path[then]).magnitude < 0.09f && Mathf.Abs(Springs.Wrap(Yaw[start + i] - Yaw[then])) < 0.35f;
                    }
                if (!settled) p = (p + Pace(speed[i]) * Dt) % 1;
                phase[i] = p;
                for (int side = 0; side < 2; side++)
                {
                    down[side][i] = (p + side * 0.5f) % 1 < duty;
                    if (i > 0 && down[side][i] && !down[side][i - 1]) restSince[side] = Math.Min(n - 1, i + 9);
                }
            }

            for (int side = 0; side < 2; side++)
            {
                float sign = side == 0 ? -1 : 1;
                Vector2 Spot(int from, int to, out float yaw)
                {
                    // Under the body halfway through the step, or a little after landing if it is going to stand there
                    int when = start + Math.Min(n - 1, from + Math.Min((to - from) / 2, 14));
                    yaw = Yaw[when];
                    return Path[when] + Springs.Out(new Vector2(sign * 0.1f, 0.06f), yaw);
                }

                int a = 0;
                Vector2 from = Vector2.zero;
                float fromYaw = 0;
                while (a < n)
                {
                    int b = a;
                    while (b < n && down[side][b]) b++;
                    if (b > a) from = Spot(a, b, out fromYaw);
                    for (int i = a; i < b; i++)
                    {
                        // The heel lifts at the end of the step, more the faster it goes
                        float t = (i - a) / (float)Math.Max(1, b - a), v = Mathf.Clamp01(speed[i] / 1.2f);
                        Foot(start + i, side, from, 0, fromYaw, b < n ? 0.95f * v * Smooth((t - 0.55f) / 0.45f) : 0);
                        Contact[(start + i) * 2 + side] = true;
                    }
                    int c = b;
                    while (c < n && !down[side][c]) c++;
                    int d = c;
                    while (d < n && down[side][d]) d++;
                    float toYaw = fromYaw;
                    Vector2 to = c < n ? Spot(c, d, out toYaw) : from;
                    for (int i = b; i < c; i++)
                    {
                        float t = (i - b + 1) / (float)(c - b + 1), v = Mathf.Clamp01(speed[i] / 1.2f), fast = Mathf.Clamp01((speed[i] - 1.5f) / 2.5f);
                        float ease = Mathf.Lerp(Smooth(t), t, 0.35f), high = (0.05f + 0.05f * v + 0.2f * fast) * (float)Math.Sin(Math.PI * Math.Pow(t, 0.7));
                        float pitch = t < 0.55f ? Mathf.Lerp(0.95f * v, -0.3f * v, Smooth(t / 0.55f)) : Mathf.Lerp(-0.3f * v, 0, Smooth((t - 0.55f) / 0.45f));
                        Foot(start + i, side, Vector2.Lerp(from, to, ease), high, fromYaw + Springs.Wrap(toYaw - fromYaw) * Smooth(t), pitch);
                    }
                    a = c;
                }
            }

            var lean = Vector2.zero;
            float going = 0;
            for (int i = 0; i < n; i++)
            {
                int o = (start + i) * PoseMap.Size;
                float v = speed[i], walk = Mathf.Clamp01(v / 1.2f), run = Smooth((v - 1.6f) / 1.8f), turn = phase[i] * 2 * Mathf.PI, half = Duty(v) * Mathf.PI;
                going = Mathf.Lerp(going, walk, 0.1f);
                lean = Vector2.Lerp(lean, new Vector2(0.018f, 0.018f) * push[i] + new Vector2(0.035f * v * TurnRate[start + i] * 0.4f, 0.02f * v), 0.12f);
                float bob = going * Mathf.Lerp(0.018f, -0.035f, run) * (float)Math.Cos(2 * (turn - half)), sway = -going * 0.022f * (float)Math.Cos(turn - half);
                Pose[o + PoseMap.Hips] = sway;
                Pose[o + PoseMap.Hips + 1] = 0.905f - 0.012f * going - 0.035f * run + bob;
                Pose[o + PoseMap.Hips + 2] = 0.01f + 0.03f * run;
                Pose[o + PoseMap.Lean] = Mathf.Clamp(lean.x, -0.2f, 0.2f);
                Pose[o + PoseMap.Lean + 1] = Mathf.Clamp(lean.y, -0.15f, 0.25f);
                float stride = going * (float)Math.Cos(turn + 0.35f);
                Pose[o + PoseMap.Shoulders] = stride * 0.18f;
                for (int side = 0; side < 2; side++)
                {
                    float sign = side == 0 ? -1 : 1, swing = -stride * -sign, breathe = 0.008f * (1 - going) * (float)Math.Sin(i * 0.04f);
                    int h = o + PoseMap.Hand(side);
                    Pose[h] = Pose[o + PoseMap.Lean] + sign * (0.27f - 0.03f * run);
                    Pose[h + 1] = 0.83f + breathe + 0.25f * run + Mathf.Abs(swing) * 0.05f + swing * 0.13f * run;
                    Pose[h + 2] = Pose[o + PoseMap.Lean + 1] + 0.05f + 0.13f * run + swing * (0.24f + 0.03f * run);
                }
            }
            for (int i = 0; i < n; i++)
            {
                int now = (start + i) * PoseMap.Size, next = i + 1 < n ? now + PoseMap.Size : now, before = i + 1 < n ? now : now - PoseMap.Size;
                for (int k = 0; k < PoseMap.Size; k++)
                {
                    float d = Pose[next + k] - Pose[before + k];
                    if (k == PoseMap.YawL || k == PoseMap.YawR) d = Springs.Wrap(d);
                    Rate[now + k] = d / Dt;
                }
            }
        }

        void Foot(int frame, int side, Vector2 at, float height, float yaw, float pitch)
        {
            int o = frame * PoseMap.Size + PoseMap.Foot(side);
            var local = Springs.In(at - Path[frame], Yaw[frame]);
            Pose[o] = local.x;
            Pose[o + 1] = height;
            Pose[o + 2] = local.y;
            Pose[o + 3] = Springs.Wrap(yaw - Yaw[frame]);
            Pose[o + 4] = pitch;
        }
    }
}
