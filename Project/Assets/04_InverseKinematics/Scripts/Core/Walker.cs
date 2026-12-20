// Miguel Rodríguez Gallego
using System;
using UnityEngine;

namespace Gameplay.InverseKinematics
{
    public sealed class Leg
    {
        public float HipOffset;     // along the body, metres from its centre
        public int Group;           // legs of one group step together; the groups take turns
        public Vector2 Foot;        // where the foot is now
        public Vector2 StepFrom, StepTo;
        public float StepProgress = 1f; // 1: planted
        public int Steps;
        public Vector2 Hip, Knee;

        public bool Planted => StepProgress >= 1f;
    }

    /// <summary>
    ///     A four-legged body walking over a height function. The body glides at a steady speed, following the ground;
    ///     each foot stays planted until it trails too far behind where it would rest, then lifts and swings to a spot
    ///     ahead of that rest point, on an arc. Diagonal pairs take turns, so two feet are always down. The knees come
    ///     from the two-bone solver
    /// </summary>
    public sealed class Walker
    {
        public readonly Func<float, float> Ground;
        public readonly Leg[] Legs;
        public float BodyX, BodyY, BodyAngle;
        public float Speed = 2.2f;
        public float BodyHeight = 2f;
        public float UpperLength = 1.4f, LowerLength = 1.5f;
        /// <summary> A foot steps once it is this far from its rest point </summary>
        public float StepTrigger = 0.7f;
        public float StepDuration = 0.28f;
        public float StepHeight = 0.55f;
        public float BodyLength = 3.2f;
        public float Time { get; private set; }

        public Walker(Func<float, float> ground, float x)
        {
            Ground = ground;
            BodyX = x;
            Legs = new[]
            {
                new Leg { HipOffset = 1.4f, Group = 0 }, new Leg { HipOffset = 1.15f, Group = 1 },
                new Leg { HipOffset = -1.15f, Group = 0 }, new Leg { HipOffset = -1.4f, Group = 1 },
            };
            PlaceBody();
            foreach (var leg in Legs)
            {
                leg.Foot = OnGround(RestPoint(leg).x);
                leg.StepFrom = leg.StepTo = leg.Foot;
            }
            SolveKnees();
        }

        public Vector2 OnGround(float x) => new Vector2(x, Ground(x));

        /// <summary> Body follows the ground: height from the average under it, tilt from the slope between its ends </summary>
        void PlaceBody()
        {
            float front = Ground(BodyX + BodyLength / 2f), back = Ground(BodyX - BodyLength / 2f);
            BodyY = (front + back) / 2f + BodyHeight;
            BodyAngle = Mathf.Atan2(front - back, BodyLength) * Mathf.Rad2Deg;
        }

        public Vector2 HipOf(Leg leg) => new Vector2(BodyX, BodyY) + Chain.Rotate(Vector2.right * leg.HipOffset, BodyAngle);

        /// <summary> Where a foot would stand under its hip, nudged forward a little so the stride is centred </summary>
        public Vector2 RestPoint(Leg leg) => OnGround(HipOf(leg).x + Speed * StepDuration * 0.5f);

        bool GroupBusy(int group)
        {
            foreach (var leg in Legs)
                if (leg.Group == group && !leg.Planted) return true;
            return false;
        }

        public void Step(float dt)
        {
            Time += dt;
            BodyX += Speed * dt;
            PlaceBody();

            foreach (var leg in Legs)
            {
                if (!leg.Planted)
                {
                    leg.StepProgress = Mathf.Min(1f, leg.StepProgress + dt / StepDuration);
                    float s = leg.StepProgress;
                    // Ease along, and lift on a sine arc above the straight line between the two footholds
                    float eased = s * s * (3f - 2f * s);
                    leg.Foot = Vector2.Lerp(leg.StepFrom, leg.StepTo, eased) + Vector2.up * (Mathf.Sin(s * Mathf.PI) * StepHeight);
                    if (leg.Planted)
                    {
                        leg.Foot = leg.StepTo;
                        leg.Steps++;
                    }
                    continue;
                }

                Vector2 rest = RestPoint(leg);
                // Step only when the other group has all its feet down
                if (Vector2.Distance(leg.Foot, rest) > StepTrigger && !GroupBusy(1 - leg.Group))
                {
                    leg.StepFrom = leg.Foot;
                    // Land ahead of the rest point by the distance the body covers during the step
                    leg.StepTo = OnGround(rest.x + Speed * StepDuration);
                    leg.StepProgress = 0f;
                }
            }
            SolveKnees();
        }

        void SolveKnees()
        {
            foreach (var leg in Legs)
            {
                leg.Hip = HipOf(leg);
                // Knees point forward, the way the body walks
                const float bend = 1f;
                TwoBone.Solve(leg.Hip, leg.Foot, UpperLength, LowerLength, bend, out leg.Knee, out _);
            }
        }

        public int PlantedCount
        {
            get
            {
                int n = 0;
                foreach (var leg in Legs)
                    if (leg.Planted) n++;
                return n;
            }
        }
    }
}
