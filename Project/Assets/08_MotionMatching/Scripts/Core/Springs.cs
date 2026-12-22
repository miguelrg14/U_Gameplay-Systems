// Miguel Rodríguez Gallego
using System;
using UnityEngine;

namespace Gameplay.MotionMatching
{
    /// <summary> Critically damped springs, solved exactly: the same path whatever the length of the step </summary>
    public static class Springs
    {
        static float Damping(float halflife) => 4 * 0.6931472f / (halflife + 1e-5f) / 2;

        /// <summary> A velocity that goes to its goal without a jerk, and the place it leads to </summary>
        public static void Move(ref Vector2 at, ref Vector2 velocity, ref Vector2 acceleration, Vector2 goal, float halflife, float dt)
        {
            float y = Damping(halflife);
            Vector2 j0 = velocity - goal, j1 = acceleration + j0 * y;
            float e = (float)Math.Exp(-y * dt);
            at += e * (-j1 / (y * y) + (-j0 - j1 * dt) / y) + j1 / (y * y) + j0 / y + goal * dt;
            velocity = e * (j0 + j1 * dt) + goal;
            acceleration = e * (acceleration - j1 * y * dt);
        }

        public static void Turn(ref float yaw, ref float rate, float goal, float halflife, float dt)
        {
            float y = Damping(halflife), j0 = Wrap(yaw - goal), j1 = rate + j0 * y, e = (float)Math.Exp(-y * dt);
            yaw = Wrap(e * (j0 + j1 * dt) + goal);
            rate = e * (rate - j1 * y * dt);
        }

        public static void Fade(ref float offset, ref float velocity, float halflife, float dt)
        {
            float y = Damping(halflife), j1 = velocity + offset * y, e = (float)Math.Exp(-y * dt);
            offset = e * (offset + j1 * dt);
            velocity = e * (velocity - j1 * y * dt);
        }

        /// <summary> An angle in radians between minus and plus half a turn </summary>
        public static float Wrap(float a)
        {
            a = (a + Mathf.PI) % (2 * Mathf.PI);
            return (a < 0 ? a + 2 * Mathf.PI : a) - Mathf.PI;
        }

        /// <summary> Angles go from north clockwise, as seen from above: zero looks along +Y, which is +Z in the scene </summary>
        public static Vector2 Heading(float yaw) => new Vector2((float)Math.Sin(yaw), (float)Math.Cos(yaw));
        public static float YawOf(Vector2 v) => (float)Math.Atan2(v.x, v.y);

        /// <summary> From the frame of someone who looks along <paramref name="yaw"/> to the world </summary>
        public static Vector2 Out(Vector2 local, float yaw)
        {
            float s = (float)Math.Sin(yaw), c = (float)Math.Cos(yaw);
            return new Vector2(local.x * c + local.y * s, -local.x * s + local.y * c);
        }

        public static Vector2 In(Vector2 world, float yaw) => Out(world, -yaw);
    }
}
