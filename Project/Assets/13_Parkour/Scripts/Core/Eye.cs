// Miguel Rodríguez Gallego
using UnityEngine;

namespace Gameplay.Parkour
{
    /// <summary>
    ///     The camera: it follows on springs, looks on towards the next leap, steps back for long ones and stays calm on a ledge.
    ///     No stone ever stands between it and the courier, and its turning can only speed up so fast
    /// </summary>
    public sealed class Eye
    {
        public Vector3 At, Focus; public Quaternion Turn = Quaternion.identity; /// <summary> A pitch asked for from outside, or NaN to let the camera choose </summary>
        public float Tilt = float.NaN;
        /// <summary> The level, for its moments: special views and the circle round the bell </summary>
        public Place Place;
        float rung, circle;
        public float Field = 55f, Yaw = 80f, Pitch = 4f, Distance = 4.2f;
        /// <summary> Most that turning on its own gains or loses in a second, and the fastest it goes, in degrees </summary>
        public const float Spin = 420f, Fastest = 160f;
        const float Calm = 220f, Easy = 85f;
        /// <summary> The part of the courier that must always be seen </summary>
        public Vector3 Anchor { get; private set; }

        float yawSpeed, pitchSpeed, want = 4.2f, quiet = 9f, chosen, raised, low; bool live; Vector3 moving;

        static readonly float[] Aside = { 0f, -25f, 25f, -50f, 50f, -85f, 85f, -130f, 130f, 180f }, Higher = { 0f, 18f, 38f, -18f, 56f };

        public void Snap() => live = false;

        /// <summary> The mouse: it rules for a moment, then the camera takes over again </summary>
        public void Move(float yaw, float pitch)
        {
            Yaw += yaw; Pitch = Mathf.Clamp(Pitch + pitch, -55f, 70f); if (Mathf.Abs(yaw) + Mathf.Abs(pitch) > 0.1f) { quiet = 0f; yawSpeed = pitchSpeed = 0f; }
        }

        static Vector3 Ahead(float yaw, float pitch) => Climber.Look(yaw, pitch);
        static float Halve(float half, float dt) => 1f - Mathf.Pow(0.5f, dt / half);

        static bool Hidden(World w, Vector3 from, Vector3 to)
        {
            var d = to - from; float far = d.magnitude; return far > 0.02f && w.Ray(from, d / far, far, out _);
        }

        /// <summary> How far back from the focus the camera can stand: clear of stone, with its corners, and in sight of the courier </summary>
        float Free(World w, Vector3 focus, float yaw, float pitch, float most)
        {
            var back = -Ahead(yaw, pitch); var right = Vector3.Cross(Vector3.up, -back).normalized; var up = Vector3.Cross(-back, right);
            float far = most;
            if (w.Ray(focus, back, far + 0.3f, out var hit)) far = Mathf.Min(far, hit.Distance - 0.3f);
            for (int i = 0; i < 4; i++)
            {
                var corner = focus + right * (i % 2 == 0 ? 0.2f : -0.2f) + up * (i < 2 ? 0.13f : -0.13f);
                // a corner that starts in the wall beside the courier says nothing about the way back
                if (!w.Touches(corner, 0.03f) && w.Ray(corner, back, far + 0.2f, out var side)) far = Mathf.Min(far, side.Distance - 0.2f);
            }
            far = Mathf.Max(0f, far);
            while (far > 0f && (w.Touches(focus + back * far, 0.2f) || Hidden(w, Anchor, focus + back * far))) far = Mathf.Max(0f, far - 0.2f);
            return far;
        }

        /// <summary> Speed towards an angle that can stop in time and only changes so fast </summary>
        static float Steer(float angle, float speed, float to, float most, float spin, float dt)
        {
            float off = Mathf.DeltaAngle(angle, to), aim = Mathf.Sign(off) * Mathf.Min(most, Mathf.Min(Mathf.Sqrt(1.2f * spin * Mathf.Abs(off)), Mathf.Abs(off) * 2.5f));
            return Mathf.MoveTowards(speed, aim, spin * dt);
        }

        /// <summary> One step: c is the courier, feet where it is drawn, next the place it is bound for </summary>
        public void Step(World w, Climber c, Vector3 feet, Vector3 next, float dt)
        {
            quiet += dt;
            bool hung = c.Hold != null && (c.State == State.Hang || c.State == State.Shimmy || c.State == State.Catch || c.State == State.Corner || c.State == State.Crouch);
            float flat = new Vector2(c.Speed.x, c.Speed.z).magnitude;
            var anchor = feet + Vector3.up * (c.State == State.Slide || c.State == State.Roll ? 0.45f : hung ? 1.15f : 1f);
            if (hung) anchor += c.Hold.Normal * 0.12f;
            for (float low = 0.7f; low > 0.1f && w.Touches(anchor, 0.08f); low -= 0.3f) anchor = feet + Vector3.up * low + (hung ? c.Hold.Normal * 0.25f : Vector3.zero);
            Anchor = anchor;

            // How far back and how wide, by what is being done
            float far = 4.2f, field = 55f;
            if (c.State == State.Rope) { far = 7.2f; field = 62f; }
            else if (hung) far = 4.6f;
            else if (c.State == State.Air && c.Goal != null && c.Goal.Way == Way.LeapBack) { far = 6.4f; field = 60f; }
            else if (c.State == State.Air && new Vector2(c.Goal != null ? c.Goal.Feet.x - c.Arc.From.x : 0f, c.Goal != null ? c.Goal.Feet.z - c.Arc.From.z : 0f).magnitude > 3f) { far = 5.6f; field = 62f; }
            else if (flat > 5f) { far = 4.8f; field = 60f; }

            // Under something low the focus goes down too, or the stone overhead stands in the way
            bool under = c.State == State.Slide;
            // seen coming: something at head height ahead with room below it
            if (!under && c.State == State.Ground && flat > 3f) { var run = new Vector3(c.Speed.x, 0f, c.Speed.z) / flat; under = w.Ray(feet + Vector3.up * 1.6f, run, 2.5f, out _) && !w.Ray(feet + Vector3.up * 0.5f, run, 2.5f, out _); }
            if (!under && Distance < 2f) under = Free(w, feet + Vector3.up * 0.55f, Yaw, Pitch, want) > Distance + 1f;
            low = Mathf.MoveTowards(low, under ? 1f : 0f, dt * (under ? 5f : 1.5f));
            var to = next - feet; var level = new Vector2(to.x, to.z).magnitude;
            float yaw, pitch = Mathf.Clamp(13f - Mathf.Atan2(to.y, Mathf.Max(level, 2f)) * Mathf.Rad2Deg * 0.6f, -8f, 30f);
            if (under) pitch = 4f;
            if (!float.IsNaN(Tilt)) pitch = Tilt;
            View? moment = null;
            if (Place != null)
                foreach (var v in Place.Views)
                {
                    var off = feet - v.At;
                    if (Mathf.Abs(off.x) < v.Half.x && Mathf.Abs(off.y) < v.Half.y && Mathf.Abs(off.z) < v.Half.z) { moment = v; far = v.Far; field = v.Field; pitch = v.Pitch; }
                }
            if (hung)
            {
                // Never flat on the wall: a third off it, towards where the next hold is
                float square = Climber.YawOf(-c.Hold.Normal), off = Mathf.DeltaAngle(square, level > 0.4f ? Climber.YawOf(to) : square + 1f);
                yaw = square + (off >= 0f ? 36f : -36f);
            }
            else
            {
                var way = level > 1.2f ? to : new Vector3(c.Speed.x, 0f, c.Speed.z);
                yaw = way.x * way.x + way.z * way.z > 1f ? Climber.YawOf(way) - 16f : Yaw;
            }

            // Nine seconds round the bell once it rings
            rung = c.Rang ? rung + dt : 0f; bool ringing = c.Rang && rung < 9f;
            if (ringing) { if (rung <= dt) circle = Yaw; yaw = circle + rung * 34f; pitch = 6f; far = 7.5f; field = 60f; }
            var target = feet + Vector3.up * Mathf.Lerp(1.35f, 0.55f, low) + Ahead(Yaw + 90f, 0f) * 0.3f;
            if (c.State == State.Air || c.State == State.Rope) target += c.Speed * 0.1f;
            // Off the wall that is being climbed, where there is air
            if (c.Hold != null) target += c.Hold.Normal * 0.4f;
            if (!live || (target - Focus).sqrMagnitude > 36f) { Focus = target; moving = Vector3.zero; }
            else
            {
                // A spring that settles without swinging, quicker along the ground than up and down
                for (int i = 0; i < 3; i++)
                {
                    float k = 1.678f / (i == 1 ? 0.16f : 0.09f), x = Focus[i] - target[i], v = moving[i], e = Mathf.Exp(-k * dt), b = v + k * x;
                    Focus[i] = target[i] + (x + b * dt) * e; moving[i] = (v - k * b * dt) * e;
                }
            }
            var reach = Focus - anchor; float length = reach.magnitude;
            var focus = Focus;
            // Never so near stone that the camera, pushed all the way in, would be in it
            for (float k = 0.66f; k >= 0f && w.Touches(focus, 0.25f); k -= 0.33f) focus = Vector3.Lerp(anchor, Focus, Mathf.Max(0f, k));
            if (length > 0.01f && w.Ray(anchor, reach / length, length + 0.25f, out var block)) focus = anchor + reach / length * Mathf.Max(0f, block.Distance - 0.25f);

            want = live ? Mathf.Lerp(want, far, Halve(0.35f, dt)) : far; Field = live ? Mathf.Lerp(Field, field, Halve(0.35f, dt)) : field;

            if (quiet > 1.2f)
            {
                // Of the ways to look, the nearest to the one wished that leaves room behind
                float best = float.MinValue, aside = 0f, higher = 0f;
                foreach (float h in Higher)
                    foreach (float a in Aside)
                    {
                        float p = Mathf.Clamp(pitch + h, -35f, 65f), room = Free(w, focus, yaw + a, p, want) / want;
                        // and the way round to it should not lead through the wall
                        float between = Mathf.Abs(Mathf.DeltaAngle(Yaw, yaw + a)) > 40f ? Free(w, focus, Yaw + Mathf.DeltaAngle(Yaw, yaw + a) * 0.5f, p, want) / want : room;
                        float score = room * 3f + between * 1.2f - Mathf.Abs(a) * 0.012f - Mathf.Abs(h) * 0.014f - Mathf.Abs(Mathf.DeltaAngle(Yaw, yaw + a)) * 0.003f + (a == chosen && h == raised ? 0.3f : 0f);
                        if (score > best) { best = score; aside = a; higher = h; }
                    }
                chosen = aside; raised = higher; yaw += aside; pitch = Mathf.Clamp(pitch + higher, -35f, 65f);
                if (!live) { Yaw = yaw; Pitch = pitch; }
                // Cramped, it gets out of there in a hurry; else it takes its time, and more so on a ledge
                bool cramped = Distance < 2.4f; float most = cramped ? Fastest : hung ? 55f : Easy, spin = cramped ? Spin : Calm;
                yawSpeed = Steer(Yaw, yawSpeed, yaw, most, spin, dt); pitchSpeed = Steer(Pitch, pitchSpeed, pitch, most * 0.7f, spin, dt);
                Yaw = Mathf.Repeat(Yaw + yawSpeed * dt, 360f); Pitch += pitchSpeed * dt;
            }

            float room_ = Free(w, focus, Yaw, Pitch, want);
            // In at once, out slowly
            Distance = !live || room_ < Distance ? room_ : Mathf.Lerp(Distance, room_, Halve(0.4f, dt));
            if (w.Touches(focus - Ahead(Yaw, Pitch) * Distance, 0.15f) || Hidden(w, anchor, focus - Ahead(Yaw, Pitch) * Distance)) Distance = room_;
            At = focus - Ahead(Yaw, Pitch) * Distance; Turn = Q.E(new Vector3(Pitch, Yaw, 0f)); live = true;
        }
    }
}
