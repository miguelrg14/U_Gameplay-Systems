// Miguel Rodríguez Gallego
using UnityEngine;

namespace Gameplay.Parkour
{
    /// <summary> A body ready to be drawn: where every bone is and how it is turned from rest </summary>
    public sealed class Skeleton
    {
        public readonly Vector3[] At = new Vector3[Bones.Count]; public readonly Quaternion[] Turn = new Quaternion[Bones.Count];
        public Vector3 Look; public bool Looks;
        /// <summary> Where the hands (0, 1) and feet (2, 3) were asked to be </summary>
        public readonly Vector3[] Goal = new Vector3[4];
        /// <summary> Meant to rest on something but too far to do it this step </summary>
        public readonly bool[] Short = new bool[4];
        /// <summary> Hands and feet that are meant to rest on something now (0 right, 1 left), and on what </summary>
        public readonly bool[] Held = new bool[2], Planted = new bool[2], OnRope = new bool[2];
        public readonly Stone[] Under = new Stone[2];
        public void Copy(Skeleton o) { System.Array.Copy(o.At, At, At.Length); System.Array.Copy(o.Turn, Turn, Turn.Length); Look = o.Look; Looks = o.Looks; }
    }

    public static class TwoBone3
    {
        /// <summary> Two bones from a root towards a goal, the middle joint on the side of the pole; never quite straight nor folded shut </summary>
        public static void Solve(Vector3 root, Vector3 goal, Vector3 pole, float a, float b, out Vector3 joint, out Vector3 end, out Vector3 side)
        {
            var d = goal - root; float length = d.magnitude; var way = length > 1e-5f ? d / length : Vector3.down;
            float most = Mathf.Sqrt(a * a + b * b - 2f * a * b * Mathf.Cos(167f * Mathf.Deg2Rad)), least = Mathf.Sqrt(a * a + b * b - 2f * a * b * Mathf.Cos(28f * Mathf.Deg2Rad));
            float c = Mathf.Clamp(length, least, most), cos = Mathf.Clamp((a * a + c * c - b * b) / (2f * a * c), -1f, 1f);
            side = pole - way * Vector3.Dot(pole, way);
            if (side.sqrMagnitude < 0.01f) { var other = new Vector3(pole.z, pole.x, pole.y); side = other - way * Vector3.Dot(other, way); }
            side.Normalize(); joint = root + way * (a * cos) + side * (a * Mathf.Sqrt(1f - cos * cos)); end = root + way * c;
        }
    }

    /// <summary> Hides a jump of what it follows: keeps the difference and lets it die away </summary>
    struct Chan
    {
        Vector3 target, off, speed; bool live; Quaternion turn, over;
        public void Reset() { live = false; off = speed = Vector3.zero; }
        /// <summary> What is still left of the last jump: metres, or radians for a turn </summary>
        public float Left => off.magnitude;

        public Vector3 Step(Vector3 to, float dt, float half, float jump)
        {
            if (!live) { live = true; off = speed = Vector3.zero; } else if ((to - target).sqrMagnitude > jump * jump) off += target - to;
            Decay(dt, half); target = to; return to + off;
        }

        /// <summary> An angle in degrees </summary>
        public float Angle(float to, float dt, float half, float jump)
        {
            if (!live) { live = true; off = speed = Vector3.zero; } else { float d = Mathf.DeltaAngle(to, target.x); if (Mathf.Abs(d) > jump) off.x += d; }
            Decay(dt, half); target.x = to; return to + off.x;
        }

        public Quaternion Step(Quaternion to, float dt, float half, float jump)
        {
            if (!live) { live = true; off = speed = Vector3.zero; }
            else if (Q.Vector(turn * Q.Inv(to)).magnitude > jump) off = Q.Vector(Q.From(off) * turn * Q.Inv(to));
            Decay(dt, half); turn = to; return Q.From(off) * to;
        }

        void Decay(float dt, float half)
        {
            float y = 1.386f / half; var j = speed + off * y; float e = Mathf.Exp(-y * dt);
            off = (off + j * dt) * e; speed = (speed - j * (y * dt)) * e;
        }
    }

    struct Limb { public Vector3 At, Pole; public Quaternion Turn; public Vector2 Curl; public bool Held, Rope, Planted; public Stone Stone; }

    struct Shape
    {
        public Vector3 Hips, HipsTurn, Spine, Chest, Head; public Limb HandR, HandL, FootR, FootL;
        /// <summary> A turn of the whole body about a point: the roll of a landing, the lean on a rope </summary>
        public Quaternion Lean; public Vector3 About;
    }

    /// <summary> Poses are places, not angles: where the hips are and where hands and feet rest. The joints follow </summary>
    public sealed class Poser
    {
        public readonly Rig Rig; public readonly Skeleton Out = new Skeleton(); public readonly Threads Threads = new Threads();
        Chan hips, hipsTurn, spine, chest, head, handR, handL, footR, footL, poleHR, poleHL, poleFR, poleFL, curlR, curlL, turnHR, turnHL, turnFR, turnFL, lean, correction;
        float yaw, yawSpeed, time, phase, since, turning, lastYaw; State was; bool live; Vector3 lastFeet; Quaternion root; Vector3 feet;
        // Hands on a ledge walk by steps
        Ledge ledge; readonly float[] handU = new float[2], fromU = new float[2], toU = new float[2], steps = { 1f, 1f }; float lastU, moving, reach;
        readonly bool[] down = new bool[2]; readonly Vector3[] plant = new Vector3[2];
        readonly Vector3[] bend = new Vector3[4], at_ = new Vector3[4], ran = new Vector3[4]; readonly float[] pace = new float[4];
        const float Wide = 0.2f;

        bool tight;

        public Poser(Rig rig) { Rig = rig; }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        static float Span(float a, float b, float t) => Ease((t - a) / (b - a));
        Vector3 Local(Vector3 world) => Q.Inv(root) * (world - feet);
        Vector3 World(Vector3 local) => feet + root * local;
        Quaternion LocalTurn(Quaternion world) => Q.Inv(root) * world;

        // ───────────────────────────── Pieces of a pose ─────────────────────────────

        /// <summary> A free hand: x outwards, fingers and the back of the hand given for the right one </summary>
        static Limb Arm(int side, float x, float y, float z, Vector3 fingers, Vector3 back, float a = 20f, float b = 28f)
        {
            float s = side == 0 ? 1f : -1f; fingers.x *= s; back.x *= s;
            return new Limb { At = V(s * x, y, z), Turn = Q.Look(fingers, back), Curl = new Vector2(a, b), Pole = V(s * 0.35f, -0.4f, -1f) };
        }

        static Limb Hanging(int side, float x, float y, float z) => Arm(side, x, y, z, V(0f, -1f, 0.1f), V(1f, 0f, 0f));

        static Limb Leg(int side, float x, float y, float z, float pitch = 0f, float knee = 0.2f)
        {
            float s = side == 0 ? 1f : -1f;
            return new Limb { At = V(s * x, y, z), Turn = Q.Y(s * 6f) * Q.X(pitch), Pole = V(s * knee, 0f, 1f) };
        }

        static void Trunk(ref Shape p, float y, float z, float a, float b, float c, float d) { p.Hips = V(0f, y, z); p.HipsTurn.x = a; p.Spine.x = b; p.Chest.x = c; p.Head.x = d; }

        static Limb Mix(Limb a, Limb b, float t)
        {
            var m = t < 0.5f ? a : b;
            // Half way between two places it rests on neither
            if (t > 0.02f && t < 0.98f) { m.Held = a.Held && b.Held && t < 0.02f; m.Rope = a.Rope && b.Rope; m.Planted = a.Planted && b.Planted; }
            m.At = Vector3.Lerp(a.At, b.At, t); m.Pole = Vector3.Lerp(a.Pole, b.Pole, t); m.Turn = Q.Mix(a.Turn, b.Turn, t); m.Curl = Vector2.Lerp(a.Curl, b.Curl, t); return m;
        }

        static Shape Mix(Shape a, Shape b, float t)
        {
            var m = a; m.Hips = Vector3.Lerp(a.Hips, b.Hips, t); m.HipsTurn = Vector3.Lerp(a.HipsTurn, b.HipsTurn, t); m.Spine = Vector3.Lerp(a.Spine, b.Spine, t); m.Chest = Vector3.Lerp(a.Chest, b.Chest, t); m.Head = Vector3.Lerp(a.Head, b.Head, t);
            m.HandR = Mix(a.HandR, b.HandR, t); m.HandL = Mix(a.HandL, b.HandL, t); m.FootR = Mix(a.FootR, b.FootR, t); m.FootL = Mix(a.FootL, b.FootL, t); return m;
        }

        Shape Stand()
        {
            var p = new Shape { Lean = Quaternion.identity };
            float breath = Mathf.Sin(time * 2f), shift = Mathf.Sin(time * 0.55f);
            Trunk(ref p, 0.858f, 0f, 0f, 2f, 1f + breath * 0.8f, 0f); p.Hips.x = 0.014f * shift; p.HipsTurn.z = 1.6f * shift; p.Spine.z = -2.2f * shift; p.Head.y = 8f * Mathf.Sin(time * 0.37f);
            p.HandR = Hanging(0, 0.262f, 0.885f + 0.004f * breath, 0.03f); p.HandL = Hanging(1, 0.262f, 0.885f + 0.004f * breath, 0.03f);
            p.FootR = Leg(0, 0.125f, Rig.AnkleHigh, 0.02f); p.FootL = Leg(1, 0.125f, Rig.AnkleHigh, -0.03f);
            return p;
        }

        // ───────────────────────────── Hands on stone ─────────────────────────────

        /// <summary> The wrist and turn of a hand whose fingers lie over an edge; n points out of the wall </summary>
        static void OnEdge(Vector3 edge, Vector3 n, out Vector3 wrist, out Quaternion turn)
        {
            // The hand goes on up from the forearm and only the fingers fold over the top, as a hook
            var up = Vector3.up; var fingers = up * 0.97f - n * 0.24f; var back = n * 0.97f + up * 0.24f;
            turn = Q.Look(fingers, back); var knuckle = edge + n * 0.013f + up * 0.015f; wrist = knuckle - turn * V(0f, 0f, 0.079f);
        }

        Limb Grip(int side, Vector3 edge, Vector3 n, Stone stone, bool held)
        {
            OnEdge(edge, n, out var wrist, out var turn); float s = side == 0 ? 1f : -1f;
            return new Limb { At = Local(wrist), Turn = LocalTurn(turn), Curl = new Vector2(80f, 14f), Pole = V(s * 0.4f, -1f, -0.15f), Held = held, Stone = stone };
        }

        /// <summary> A palm laid flat on a top, fingers inwards: to push oneself up or over </summary>
        Limb Press(int side, Vector3 edge, Vector3 n, Stone stone, bool held)
        {
            var turn = Q.Look(-n, Vector3.up); var wrist = edge - n * 0.005f + Vector3.up * 0.024f; float s = side == 0 ? 1f : -1f;
            return new Limb { At = Local(wrist), Turn = LocalTurn(turn), Curl = new Vector2(0f, 4f), Pole = V(s * 0.7f, 0.2f, -1f), Held = held, Stone = stone };
        }

        static float Side(Ledge l) => Vector3.Dot(l.Along, Vector3.Cross(Vector3.up, -l.Normal)) >= 0f ? 1f : -1f;
        static float Fit(Ledge l, float u) => Mathf.Clamp(u, Mathf.Min(0.055f, l.Length * 0.5f), l.Length - Mathf.Min(0.055f, l.Length * 0.5f));

        /// <summary> Keeps each hand where it is until it lags, then moves it in one step; one hand at a time </summary>
        void WalkHands(Grip g, float dt)
        {
            var l = g.Ledge; float s = Side(l);
            if (l != ledge) { ledge = l; for (int i = 0; i < 2; i++) { handU[i] = toU[i] = Fit(l, g.U + (i == 0 ? s : -s) * Wide); steps[i] = 1f; } lastU = g.U; moving = 0f; return; }
            float v = (g.U - lastU) / dt; lastU = g.U; if (Mathf.Abs(v) > 0.1f) moving = Mathf.Sign(v); else moving = 0f;
            for (int i = 0; i < 2; i++)
            {
                if (steps[i] >= 1f) continue;
                steps[i] = Mathf.Min(1f, steps[i] + dt / 0.19f); handU[i] = Mathf.Lerp(fromU[i], toU[i], Ease(steps[i]));
            }
            if (steps[0] < 1f || steps[1] < 1f) return;
            // The one that lags most, and first the one on the side the body goes to
            int worst = -1; float most = moving != 0f ? 0.075f : 0.05f;
            for (int i = 0; i < 2; i++)
            {
                float want = Fit(l, g.U + (i == 0 ? s : -s) * Wide + moving * 0.14f), lag = Mathf.Abs(want - handU[i]) + ((i == 0 ? s : -s) == moving ? 0.03f : 0f);
                if (lag > most) { most = lag; worst = i; }
            }
            if (worst < 0) return;
            fromU[worst] = handU[worst]; toU[worst] = Fit(l, g.U + (worst == 0 ? s : -s) * Wide + moving * 0.14f); steps[worst] = 0f;
        }

        Limb HandOnLedge(int side, Grip g)
        {
            float step = steps[side]; bool planted = step >= 1f; var point = g.Ledge.At(handU[side]);
            var limb = Grip(side, point, g.Normal, g.Ledge.Near(handU[side]).Stone, planted);
            if (!planted) { float lift = Mathf.Sin(Mathf.PI * step); limb.At = Local(World(limb.At) + Vector3.up * (0.055f * lift) + g.Normal * (0.035f * lift)); limb.Curl = Vector2.Lerp(limb.Curl, new Vector2(20f, 20f), lift); }
            return limb;
        }

        // ───────────────────────────── Feet on stone ─────────────────────────────

        static readonly Vector3[] Sole = { new Vector3(0f, -0.05f, -0.03f), new Vector3(0.008f, -0.045f, 0.075f), new Vector3(0.016f, -0.055f, 0.125f) };
        static readonly float[] SoleThick = { 0.033f, 0.036f, 0.034f };

        /// <summary> How far a boot so turned reaches along a direction, from the ankle </summary>
        public static float Boot(Quaternion turn, Vector3 way, float side)
        {
            float far = 0f; for (int i = 0; i < Sole.Length; i++) { var p = Sole[i]; p.x *= side; far = Mathf.Max(far, Vector3.Dot(turn * p, way) + SoleThick[i]); }
            return far;
        }

        /// <summary> A foot against the wall in front, if there is wall at that height; else it dangles </summary>
        Limb OnWall(World w, int side, float x, float y, float dangle, Vector3 hips)
        {
            float s = side == 0 ? 1f : -1f; var turn = Q.X(-32f) * Q.Y(s * 14f); var from = World(V(s * x, y, -0.05f)); var ahead = root * Vector3.forward;
            if (w.Ray(from, ahead, 0.62f, out var hit) && Vector3.Dot(hit.Normal, -ahead) > 0.7f)
            {
                var ankle = hit.Point - ahead * (Boot(root * turn, ahead, s) - 0.002f);
                // No higher up the wall than it takes for the leg to get there
                var from_ = World(V(s * Rig.Hip.x, hips.y - 0.02f, hips.z)); var d = ankle - from_; var flat = d - Vector3.up * d.y; float most = (Rig.Thigh + Rig.Shin) * 0.95f;
                if (d.magnitude > most && flat.magnitude < most) ankle.y = from_.y - Mathf.Sqrt(most * most - flat.sqrMagnitude);
                return new Limb { At = Local(ankle), Turn = turn, Pole = V(s * 1f, 0.1f, 0.45f), Planted = true, Stone = hit.Stone };
            }
            var free = Leg(side, 0.1f, 0.1f + 0.06f * side, -0.05f + dangle, 25f); free.At.z += 0.02f * Mathf.Sin(time * 1.7f + side * 2f); return free;
        }

        // ───────────────────────────── The step ─────────────────────────────

        public void Step(Climber c, World w, float dt)
        {
            time += dt;
            if (!live || (c.Feet - lastFeet).sqrMagnitude > 1f) Reset(c);
            if (c.State != was) { since = 0f; if (c.State != State.Shimmy && c.State != State.Hang && c.State != State.Catch && c.State != State.Crouch && c.State != State.Climb) ledge = null; was = c.State; }
            since += dt; lastFeet = c.Feet;
            // The body turns after the climber, never faster than a person does
            yaw = Mathf.SmoothDampAngle(yaw, c.Yaw, ref yawSpeed, 0.05f, 540f, dt);
            turning = Mathf.Lerp(turning, Mathf.DeltaAngle(lastYaw, yaw) / dt, 1f - Mathf.Exp(-dt * 8f)); lastYaw = yaw;
            feet = c.Feet; root = Q.Y(yaw);

            var p = Pick(c, w, dt);
            Tip(ref p);
            Smooth(ref p, c, dt);
            Solve(p, c, w, dt);
            Threads.Step(Out, Rig, dt);
        }

        /// <summary> Carries the free parts round by the lean of the whole body, before anything is smoothed </summary>
        void Tip(ref Shape p)
        {
            var q = p.Lean; var about = p.About;
            p.Hips = about + q * (p.Hips + V(0f, 0.02f, 0f) - about);
            Limb(ref p.HandR); Limb(ref p.HandL); Limb(ref p.FootR); Limb(ref p.FootL);
            void Limb(ref Limb l) { if (l.Held || l.Rope || l.Planted) return; l.At = about + q * (l.At - about); l.Turn = q * l.Turn; l.Pole = q * l.Pole; }
        }

        void Reset(Climber c)
        {
            live = true; yaw = lastYaw = c.Yaw; yawSpeed = turning = 0f; was = c.State; since = 0f; ledge = null; down[0] = down[1] = false; lastFeet = c.Feet;
            hips.Reset(); hipsTurn.Reset(); spine.Reset(); chest.Reset(); head.Reset(); handR.Reset(); handL.Reset(); footR.Reset(); footL.Reset(); poleHR.Reset(); poleHL.Reset(); poleFR.Reset(); poleFL.Reset();
            System.Array.Clear(bend, 0, 4); System.Array.Clear(pace, 0, 4);
            curlR.Reset(); curlL.Reset(); turnHR.Reset(); turnHL.Reset(); turnFR.Reset(); turnFL.Reset(); lean.Reset(); correction.Reset();
        }

        void Smooth(ref Shape p, Climber c, float dt)
        {
            // On the step a state changes, even a small difference is a jump to be hidden
            bool changed = since <= dt * 1.5f; float Jumpy = changed ? 0.006f : 0.035f, Quick = changed ? 0.006f : 0.07f, Stride = changed ? 0.006f : c.State == State.Mantle || c.State == State.Climb ? 0.16f : 0.09f, degrees = changed ? 0.3f : 2f, radians = changed ? 0.01f : 0.14f;
            // Dropping into a slide there is no time to ease: the lintel is already there
            float duck = c.State == State.Slide ? 0.55f : 1f;
            p.Hips = hips.Step(p.Hips, dt, 0.09f * duck, Jumpy); p.HipsTurn = hipsTurn.Step(p.HipsTurn, dt, 0.09f * duck, degrees); p.Spine = spine.Step(p.Spine, dt, 0.11f * duck, degrees); p.Chest = chest.Step(p.Chest, dt, 0.1f * duck, degrees); p.Head = head.Step(p.Head, dt, 0.1f * duck, degrees + 0.2f);
            Hand(ref p.HandR, ref handR, ref turnHR, ref curlR, ref poleHR); Hand(ref p.HandL, ref handL, ref turnHL, ref curlL, ref poleHL);
            Foot(ref p.FootR, ref footR, ref turnFR, ref poleFR); Foot(ref p.FootL, ref footL, ref turnFL, ref poleFL);
            p.Lean = lean.Step(p.Lean, dt, 0.08f, changed ? 0.01f : 0.12f);
            void Hand(ref Limb l, ref Chan at, ref Chan turn, ref Chan curl, ref Chan pole)
            {
                float half = (l.Held || l.Rope) && !changed && at.Left < 0.12f ? 0.032f : 0.085f;
                l.At = at.Step(l.At, dt, half, Quick); l.Turn = turn.Step(l.Turn, dt, half, radians); var k = curl.Step(new Vector3(l.Curl.x, l.Curl.y, 0f), dt, 0.06f, changed ? 0.5f : 8f); l.Curl = new Vector2(k.x, k.y); l.Pole = pole.Step(l.Pole, dt, 0.1f, radians * 0.7f);
            }
            void Foot(ref Limb l, ref Chan at, ref Chan turn, ref Chan pole)
            {
                l.At = at.Step(l.At, dt, l.Planted && !changed && at.Left < 0.12f ? 0.03f : 0.095f, Stride); l.Turn = turn.Step(l.Turn, dt, 0.06f, radians); l.Pole = pole.Step(l.Pole, dt, 0.1f, radians * 0.7f);
            }
        }

        // ───────────────────────────── A pose for each state ─────────────────────────────

        Shape Pick(Climber c, World w, float dt)
        {
            float speed = new Vector2(c.Speed.x, c.Speed.z).magnitude;
            phase += c.State == State.Ground ? speed * dt / Mathf.Lerp(1.25f, 2.45f, Mathf.InverseLerp(2.2f, 6.4f, speed)) : 0f;
            if (c.State != State.Ground) down[0] = down[1] = false;
            switch (c.State)
            {
                case State.Ground: return Run(c, speed, dt);
                case State.Land: return Land(c, speed, dt);
                // No room to roll over: it lands on its feet instead
                case State.Roll:
                    if (since <= dt * 1.5f) tight = w.Ray(c.Feet + Vector3.up * 0.7f, Q.Y(c.Yaw) * Vector3.forward, Mathf.Max(1.6f, speed * c.Length + 0.8f), out _);
                    return tight ? Land(c, speed, dt) : Roll(c);
                case State.Slide: return Slide();
                case State.Vault: return Vault(c);
                case State.Mantle: return Over(c, w, c.MoveFrom, c.Goal != null ? c.Goal.Point : c.MoveTo, Edge(c.MoveFrom, c.MoveTo), c.MoveTo);
                case State.Climb: return Over(c, w, c.MoveFrom, c.Hold.Point, c.Hold.Normal, c.MoveTo);
                case State.Crouch: return c.Hold == null ? Crouch() : Gather(c, w, dt);
                case State.Air: return Air(c);
                case State.Catch: case State.Hang: case State.Shimmy: return OnLedge(c, w, dt);
                case State.Corner: return Corner(c, w);
                case State.Rope: return OnRope(c);
                default: return Flail();
            }
        }

        static Vector3 Edge(Vector3 from, Vector3 to) { var d = from - to; d.y = 0f; return d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.back; }

        Shape Run(Climber c, float speed, float dt)
        {
            var stand = Stand(); if (speed < 0.15f) { down[0] = down[1] = false; stand.FootR.Planted = stand.FootL.Planted = true; return stand; }
            float fast = Mathf.InverseLerp(2.2f, 6.4f, speed), k = Ease(speed / 1.8f), stride = Mathf.Lerp(1.25f, 2.45f, fast), duty = Mathf.Lerp(0.56f, 0.27f, fast), a = phase * 2f * Mathf.PI;
            var p = new Shape { Lean = Quaternion.identity };
            // Highest in flight, between the two pushes
            float bob = Mathf.Cos(2f * (a - duty * Mathf.PI));
            Trunk(ref p, Mathf.Lerp(0.838f, 0.872f, fast) - bob * Mathf.Lerp(0.014f, 0.025f, fast), Mathf.Lerp(0.02f, 0.045f, fast), Mathf.Lerp(4f, 14f, fast), Mathf.Lerp(3f, 8f, fast), Mathf.Lerp(2f, 5f, fast), Mathf.Lerp(-4f, -18f, fast));
            float lean = Mathf.Clamp(-Mathf.Atan(speed * turning * Mathf.Deg2Rad / 16f) * Mathf.Rad2Deg, -14f, 14f);
            p.HipsTurn.y = 8f * Mathf.Cos(a); p.Chest.y = -14f * Mathf.Cos(a); p.HipsTurn.z = lean + 3f * Mathf.Sin(a); p.Head.y = 6f * Mathf.Cos(a); p.Head.z = -lean * 0.6f;
            for (int side = 0; side < 2; side++)
            {
                float s = side == 0 ? 1f : -1f, q = Mathf.Repeat(phase + side * 0.5f, 1f), half = stride * duty * 0.5f;
                float z, y = Rig.AnkleHigh, pitch;
                if (q < duty)
                {
                    float u = q / duty; pitch = Mathf.Lerp(-12f, 0f, u * 4f) + Mathf.Lerp(34f, 50f, fast) * Span(0.55f, 1f, u);
                    // The ball of the planted foot stays where it came down
                    var turn = Q.X(pitch); var ball = V(s * 0.105f, 0f, half - stride * q + Mathf.Lerp(0.09f, 0.04f, fast));
                    if (!down[side]) { down[side] = true; plant[side] = World(ball); }
                    var drift = Local(plant[side]) - ball; drift.y = 0f;
                    if (drift.magnitude > 0.3f) plant[side] = World(ball);
                    ball = Local(plant[side]); ball.y = 0f;
                    var ankle = V(ball.x, Boot(turn, Vector3.down, s), ball.z - (turn * V(0f, -0.075f, 0.09f)).z);
                    var limb = new Limb { At = ankle, Turn = turn, Pole = V(s * 0.15f, 0f, 1f), Planted = true };
                    if (side == 0) p.FootR = limb; else p.FootL = limb;
                }
                else
                {
                    down[side] = false; float u = (q - duty) / (1f - duty);
                    z = Mathf.Lerp(-half, half, Ease(u)) - 0.18f * fast * Mathf.Sin(2f * Mathf.PI * u); y += Mathf.Sin(Mathf.PI * Mathf.Min(1f, u * 1.15f)) * Mathf.Lerp(0.1f, 0.34f, fast) * (1f - 0.35f * u);
                    pitch = u < 0.5f ? Mathf.Lerp(34f, 25f, u * 2f) : Mathf.Lerp(25f, -12f, u * 2f - 1f);
                    var limb = Leg(side, 0.105f, y + 0.05f * (1f - u), z, pitch, 0.15f);
                    if (side == 0) p.FootR = limb; else p.FootL = limb;
                }
                // The arm goes with the leg of the other side
                float f = -Mathf.Cos(a) * s, reach = Mathf.Lerp(0.5f, 1f, fast), up = Mathf.Lerp(0.93f, 1.0f, fast);
                var arm = Arm(side, Mathf.Lerp(0.225f, 0.165f, f * 0.5f + 0.5f), up + (f > 0f ? 0.19f : 0.1f) * f * reach, 0.05f + (f > 0f ? 0.34f : 0.45f) * f * reach, V(-0.1f, -0.5f + 0.9f * f, 0.8f), V(1f, 0f, 0f), 48f, 62f);
                arm.Pole = V(s * 0.06f, -0.2f, -1f);
                if (side == 0) p.HandR = arm; else p.HandL = arm;
            }
            // A planted foot is where it is from the first step: only the rest eases out of standing
            if (k < 1f) { var m = Mix(stand, p, k); if (p.FootR.Planted) m.FootR = p.FootR; if (p.FootL.Planted) m.FootL = p.FootL; return m; }
            return p;
        }

        Shape Crouch()
        {
            var p = Stand(); Trunk(ref p, 0.66f, -0.05f, 22f, 14f, 8f, -18f);
            p.HandR = Arm(0, 0.3f, 0.66f, -0.22f, V(0f, -0.8f, -0.4f), V(1f, 0f, 0f), 35f, 40f); p.HandL = Arm(1, 0.3f, 0.66f, -0.22f, V(0f, -0.8f, -0.4f), V(1f, 0f, 0f), 35f, 40f);
            return p;
        }

        Shape Land(Climber c, float speed, float dt)
        {
            float t = c.Time / Mathf.Max(0.01f, c.Length), deep = Mathf.Clamp(0.07f + 0.045f * (c.Impact - 4f), 0.06f, 0.32f), sink = deep * (t < 0.35f ? Mathf.Sin(t / 0.35f * Mathf.PI * 0.5f) : 1f - Ease((t - 0.35f) / 0.65f));
            var p = Stand(); float k = sink / 0.32f;
            Trunk(ref p, 0.858f - sink, -0.03f * k, 26f * k, 16f * k, 8f * k, -22f * k);
            p.HandR = Mix(p.HandR, Arm(0, 0.33f, 0.9f - sink * 0.6f, 0.32f, V(0.1f, -0.5f, 0.8f), V(0.3f, 1f, 0f)), Mathf.Clamp01(k * 1.8f));
            p.HandL = Mix(p.HandL, Arm(1, 0.33f, 0.9f - sink * 0.6f, 0.32f, V(0.1f, -0.5f, 0.8f), V(0.3f, 1f, 0f)), Mathf.Clamp01(k * 1.8f));
            p.FootR = Leg(0, 0.16f, Rig.AnkleHigh, 0.1f, 0f, 0.35f); p.FootL = Leg(1, 0.16f, Rig.AnkleHigh, -0.09f, 0f, 0.35f); p.FootR.Planted = p.FootL.Planted = true;
            // Still running out of it: the run takes over as the body rises
            if (speed > 0.8f) p = Mix(p, Run(c, speed, dt), Span(0.25f, 1f, t) * Mathf.Clamp01(speed / 3f));
            return p;
        }

        Shape Roll(Climber c)
        {
            float t = c.Time / Mathf.Max(0.01f, c.Length);
            var p = Stand(); float tuck = Span(0f, 0.34f, t) * (1f - Span(0.7f, 1f, t));
            var ball = p; Trunk(ref ball, 0.54f, 0f, 24f, 28f, 22f, 16f);
            ball.HandR = Arm(0, 0.2f, 0.62f, 0.36f, V(-0.2f, -0.6f, 0.6f), V(0f, 1f, 0.3f), 30f, 30f); ball.HandL = Arm(1, 0.2f, 0.62f, 0.36f, V(-0.2f, -0.6f, 0.6f), V(0f, 1f, 0.3f), 30f, 30f);
            ball.FootR = Leg(0, 0.12f, 0.24f, 0.16f, 10f); ball.FootL = Leg(1, 0.12f, 0.2f, 0.06f, 20f);
            p = Mix(p, ball, tuck);
            p.Lean = Q.X(360f * Mathf.InverseLerp(0.01f, 0.99f, t)); p.About = V(0f, 0.6f, 0.08f);
            return p;
        }

        Shape Slide()
        {
            var p = new Shape { Lean = Quaternion.identity }; Trunk(ref p, 0.25f, -0.05f, -56f, 8f, 12f, 34f); p.HipsTurn.y = 14f;
            p.HandR = Arm(0, 0.36f, 0.09f, -0.34f, V(0.3f, 0f, -1f), V(0f, 1f, 0f), 6f, 10f); p.HandL = Arm(1, 0.3f, 0.52f, 0.2f, V(0f, 0.1f, 1f), V(1f, 0.3f, 0f));
            p.FootR = Leg(0, 0.09f, 0.14f, 0.6f, -45f); p.FootL = Leg(1, 0.14f, 0.12f, 0.26f, -10f); p.FootR.Pole = V(0.1f, 1f, 0f); p.FootL.Pole = V(-0.9f, 0.8f, 0.3f);
            return p;
        }

        Shape Flail()
        {
            var p = Stand(); float s = Mathf.Sin(time * 11f), k = Mathf.Cos(time * 9f); Trunk(ref p, 0.9f, 0f, -8f, -4f, -6f, 16f);
            p.HandR = Arm(0, 0.5f, 1.5f + 0.2f * s, 0.1f, V(0.8f, 0.4f, 0f), V(0f, 0f, -1f), 10f, 10f); p.HandL = Arm(1, 0.5f, 1.5f - 0.2f * s, 0.1f, V(0.8f, 0.4f, 0f), V(0f, 0f, -1f), 10f, 10f);
            p.FootR = Leg(0, 0.18f, 0.35f + 0.15f * k, 0.12f, 25f); p.FootL = Leg(1, 0.18f, 0.25f - 0.15f * k, -0.14f, 25f); return p;
        }

        Shape Air(Climber c)
        {
            var goal = c.Goal; float t = goal != null ? c.Flight : Mathf.Clamp01(since / 0.55f);
            var off = Stand(); Trunk(ref off, 0.92f, 0.05f, 12f, 4f, -4f, -6f);
            off.HandR = Arm(0, 0.26f, 1.62f, 0.36f, V(0f, 0.5f, 1f), V(0.6f, 0.6f, -0.4f), 14f, 18f); off.HandL = Arm(1, 0.3f, 1.2f, -0.2f, V(0f, -0.6f, -0.6f), V(1f, 0f, 0f));
            off.FootR = Leg(0, 0.1f, 0.48f, 0.3f, 10f); off.FootL = Leg(1, 0.11f, 0.16f, -0.36f, 40f);
            var tuck = off; Trunk(ref tuck, 0.9f, 0f, 16f, 10f, 4f, -12f);
            tuck.HandR = Arm(0, 0.38f, 1.5f, 0.26f, V(0.2f, 0.2f, 1f), V(0.6f, 1f, 0f)); tuck.HandL = Arm(1, 0.4f, 1.42f, 0.16f, V(0.2f, 0.1f, 1f), V(0.6f, 1f, 0f));
            tuck.FootR = Leg(0, 0.11f, 0.42f, 0.2f, 15f, 0.3f); tuck.FootL = Leg(1, 0.12f, 0.3f, -0.08f, 35f, 0.3f);
            bool toHold = goal != null && goal.Node != null && goal.Node.Ledge != null, toRope = goal != null && goal.Node != null && goal.Node.Rope != null;
            var end = off;
            if (toHold || toRope)
            {
                Trunk(ref end, 0.91f, -0.02f, -6f, 0f, -6f, -16f);
                end.HandR = Arm(0, 0.2f, 1.86f, 0.3f, V(0f, 0.8f, 0.6f), V(0f, 0.5f, -1f), 14f, 14f); end.HandL = Arm(1, 0.2f, 1.82f, 0.3f, V(0f, 0.8f, 0.6f), V(0f, 0.5f, -1f), 14f, 14f);
                end.FootR = Leg(0, 0.12f, 0.36f, 0.2f, -20f, 0.4f); end.FootL = Leg(1, 0.13f, 0.2f, 0.12f, -10f, 0.4f);
            }
            else
            {
                Trunk(ref end, 0.88f, -0.02f, 6f, 8f, 4f, -8f);
                end.HandR = Arm(0, 0.36f, 1.16f, 0.3f, V(0.1f, -0.3f, 1f), V(0.5f, 1f, 0f)); end.HandL = Arm(1, 0.36f, 1.16f, 0.3f, V(0.1f, -0.3f, 1f), V(0.5f, 1f, 0f));
                end.FootR = Leg(0, 0.12f, 0.13f, 0.2f, -14f); end.FootL = Leg(1, 0.13f, 0.17f, 0.04f, -6f);
            }
            var p = t < 0.45f ? Mix(off, tuck, Span(0.08f, 0.45f, t)) : Mix(tuck, end, Span(0.45f, 0.85f, t));
            if (goal == null && c.Speed.y < -5f) p = Mix(p, Flail(), Mathf.InverseLerp(-7f, -14f, c.Speed.y));
            if (toHold)
            {
                // The hands go to the very places where they will grip, one a little before the other
                var l = goal.Node.Ledge; float u = l.Of(goal.Node.Grip), s = Side(l), left_ = (1f - t) * c.Arc.Time;
                for (int i = 0; i < 2; i++)
                {
                    float k = Ease(1f - (left_ - (i == 0 ? 0f : 0.07f)) / 0.22f); if (k <= 0f) continue;
                    var at = Fit(l, u + (i == 0 ? s : -s) * Wide); var grip = Grip(i, l.At(at) + (goal.Feet - LedgeFinder.Hang(goal.Node.Grip, l.Normal)), l.Normal, l.Near(at).Stone, false);
                    grip.Curl = new Vector2(20f, 15f);
                    if (i == 0) p.HandR = Mix(p.HandR, grip, k); else p.HandL = Mix(p.HandL, grip, k);
                }
            }
            if (toRope)
            {
                float k = Span(0.5f, 0.95f, t); var at = goal.Feet + Vector3.up * Parkour.Rope.Reach;
                p.HandR = Mix(p.HandR, RopeHand(0, at, Vector3.down, false), k); p.HandL = Mix(p.HandL, RopeHand(1, at + Vector3.down * 0.2f, Vector3.down, false), k);
            }
            return p;
        }

        /// <summary> The pull, the swing away or the look behind that goes before a leap from a hold </summary>
        Shape Gather(Climber c, World w, float dt)
        {
            var p = OnLedge(c, w, dt); var goal = c.Goal; if (goal == null) return p;
            float t = Ease(c.Time / Mathf.Max(0.01f, c.Length)); var d = Local(goal.Feet); float side = Mathf.Abs(d.x) < 0.05f ? 1f : Mathf.Sign(d.x);
            switch (goal.Way)
            {
                case Way.LeapUp:
                    p.Hips += V(0f, 0.15f * t, 0.07f * t); p.HipsTurn.x += 8f * t; p.Head.x = -26f * t;
                    break;
                case Way.LeapSide:
                    float swingAway = c.Time < c.Length * 0.55f ? -Ease(c.Time / (c.Length * 0.55f)) : Mathf.Lerp(-1f, 0.9f, Ease((c.Time - c.Length * 0.55f) / (c.Length * 0.45f)));
                    p.Hips.x += side * 0.13f * swingAway; p.HipsTurn.z = -side * 14f * swingAway; p.Head.y = side * 55f * t;
                    break;
                case Way.LeapBack:
                    p.Head.y = 55f * Ease(c.Time / 0.1f); p.Chest.y = 38f * Span(0.06f, 0.18f, c.Time); p.Spine.y = 22f * t; p.HipsTurn.y = 22f * t; p.Hips += V(0f, 0.02f, -0.1f * t);
                    float go = Span(0.12f, 0.2f, c.Time);
                    p.HandR = Mix(p.HandR, Arm(0, 0.44f, 1.5f, -0.4f, V(0.3f, 0.3f, -1f), V(0f, 1f, 0f), 12f, 14f), go);
                    break;
                default: p.Hips.y -= 0.05f * t; break;
            }
            return p;
        }

        Shape OnLedge(Climber c, World w, float dt)
        {
            var g = c.Hold; var p = new Shape { Lean = Quaternion.identity };
            WalkHands(g, dt); p.HandR = HandOnLedge(0, g); p.HandL = HandOnLedge(1, g);
            var sample = g.Ledge.Near(g.U); bool braced = sample.Braced;
            float sway = Mathf.Sin(time * 1.25f), breath = Mathf.Sin(time * 2.1f);
            if (braced) Trunk(ref p, 0.89f, -0.05f, -5f, 4f, 7f + breath, -10f); else Trunk(ref p, 0.875f, 0.02f, 4f, -2f, -4f + breath, -6f);
            p.Hips += V(0.016f * sway, 0.004f * breath, 0.012f * Mathf.Sin(time * 0.9f + 1f));
            // Catching: the hips drop and come back, and the feet find the wall a moment later
            float sag = 0f, landed = 1f, landed2 = 1f;
            if (c.State == State.Catch)
            {
                float t = c.Time, v = Mathf.Min(9f, c.Impact + 2f); sag = Mathf.Min(0.2f, 0.045f * v) * Mathf.Exp(-6f * t) * Mathf.Sin(13f * t);
                p.Hips += V(0f, -sag, 0.4f * sag); p.Chest.x += 30f * sag; p.Head.x += 40f * sag; landed = Span(0.04f, 0.18f, t); landed2 = Span(0.1f, 0.27f, t);
            }
            if (braced) { p.FootR = OnWall(w, 0, 0.14f, 0.36f, 0f, p.Hips); p.FootL = OnWall(w, 1, 0.13f, 0.2f, 0f, p.Hips); }
            else { p.FootR = Leg(0, 0.09f, 0.11f, -0.07f + 0.03f * sway, 28f); p.FootL = Leg(1, 0.09f, 0.18f, -0.12f + 0.02f * sway, 32f); }
            if (landed < 1f) p.FootR = Mix(Leg(0, 0.11f, 0.3f, 0.05f - 1.2f * sag, 0f), p.FootR, landed);
            if (landed2 < 1f) p.FootL = Mix(Leg(1, 0.12f, 0.2f, 0.02f - 1.2f * sag, 10f), p.FootL, landed2);
            if (c.State == State.Shimmy)
            {
                float lift = steps[0] < 1f ? Mathf.Sin(Mathf.PI * steps[0]) : steps[1] < 1f ? Mathf.Sin(Mathf.PI * steps[1]) : 0f;
                p.Hips += V(0.03f * moving * Side(g.Ledge), -0.03f * lift, -0.02f * lift); p.HipsTurn.z = -4f * moving * Side(g.Ledge);
                // The foot across from the moving hand steps with it
                for (int i = 0; i < 2; i++)
                {
                    if (steps[i] >= 1f) continue; float l = Mathf.Sin(Mathf.PI * steps[i]);
                    if (i == 0) { p.FootL.At.z -= 0.07f * l; p.FootL.At.y += 0.03f * l; p.FootL.Planted &= l < 0.1f; } else { p.FootR.At.z -= 0.07f * l; p.FootR.At.y += 0.03f * l; p.FootR.Planted &= l < 0.1f; }
                }
            }
            // The free hand reaches for where Space would go: a sign, not an ornament
            var aim = c.Aim; bool points = aim != null && aim.Way != Way.Climb && (c.State == State.Hang && since > 0.12f || c.State == State.Shimmy);
            reach = Mathf.MoveTowards(reach, points ? 1f : 0f, dt / 0.2f);
            if (points)
            {
                var shoulderY = p.Hips.y + 0.52f; var to = Local(aim.Point); int side = to.x >= 0.05f ? 0 : to.x <= -0.05f ? 1 : 0; float s = side == 0 ? 1f : -1f;
                var shoulder = V(s * Rig.Shoulder.x, shoulderY, p.Hips.z); var dir = (to - shoulder).normalized;
                var at = shoulder + dir * 0.47f + V(0.02f * Mathf.Sin(time * 5f), 0.02f * Mathf.Cos(time * 4f), 0f); if (at.z > 0.2f && at.y < 2f) at.z = Mathf.Min(at.z, 0.2f);
                var free = new Limb { At = at, Turn = Q.Look(dir, V(0f, 0.6f, -1f)), Curl = new Vector2(6f, 8f), Pole = V(s * 0.5f, -1f, -0.3f) };
                float k = Ease(reach); if (side == 0) p.HandR = Mix(p.HandR, free, k); else p.HandL = Mix(p.HandL, free, k);
                if (k > 0.4f) { if (side == 0) p.HandR.Held = false; else p.HandL.Held = false; }
                p.Hips.x -= s * 0.07f * k; p.Chest.y += s * 8f * k; p.Chest.z -= s * 5f * k;
                Watch(ref p, aim.Point, k);
            }
            return p;
        }

        /// <summary> Head and a little of the chest turn to a point </summary>
        void Watch(ref Shape p, Vector3 target, float k)
        {
            var d = Local(target) - V(0f, p.Hips.y + 0.75f, p.Hips.z);
            float a = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, b = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            p.Head.y += Mathf.Clamp(a, -70f, 70f) * k; p.Head.x += Mathf.Clamp(b, -35f, 30f) * k; p.Chest.y += Mathf.Clamp(a, -60f, 60f) * 0.2f * k;
            Out.Look = target; Out.Looks = true;
        }

        Shape Corner(Climber c, World w)
        {
            var g = c.Hold; var next = c.Next; var p = new Shape { Lean = Quaternion.identity }; float t = c.Time / Mathf.Max(0.01f, c.Length);
            Trunk(ref p, 0.89f, -0.07f, -4f, 3f, 5f, -6f);
            if (next == null) return OnLedge(c, w, Climber.Dt);
            // To which side the new wall is: the hand of that side goes first
            float way = Vector3.Dot(next.Point - g.Point, Vector3.Cross(Vector3.up, -g.Normal)) >= 0f ? 1f : -1f;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f; bool lead = s == way; float k = lead ? Span(0.14f, 0.62f, t) : Span(0.48f, 0.92f, t);
                var from = HandOnLedge(i, g); float u = Fit(next.Ledge, next.U + s * Side(next.Ledge) * Wide);
                var to = Grip(i, next.Ledge.At(u), next.Normal, next.Ledge.Near(u).Stone, true); var limb = k <= 0f ? from : k >= 1f ? to : Mix(from, to, k);
                if (k > 0f && k < 1f) { float lift = Mathf.Sin(Mathf.PI * k); limb.At = Local(World(limb.At) + Vector3.up * (0.07f * lift) + (g.Normal + next.Normal) * (0.05f * lift)); limb.Held = false; }
                if (i == 0) p.HandR = limb; else p.HandL = limb;
            }
            p.FootR = Leg(0, 0.11f, 0.2f, -0.02f, 15f, 0.5f); p.FootL = Leg(1, 0.11f, 0.3f, -0.05f, 15f, 0.5f);
            p.Head.y = way * 40f * Mathf.Sin(Mathf.PI * t);
            if (t > 0.85f) { ledge = next.Ledge; for (int i = 0; i < 2; i++) { handU[i] = toU[i] = Fit(next.Ledge, next.U + (i == 0 ? 1f : -1f) * Side(next.Ledge) * Wide); steps[i] = 1f; } lastU = next.U; }
            return p;
        }

        /// <summary> Up and onto a top, from a hang or from the floor: the hips follow their own way, whatever the climber does with the feet </summary>
        Shape Over(Climber c, World w, Vector3 from, Vector3 edge, Vector3 n, Vector3 to)
        {
            float t = c.Time / Mathf.Max(0.01f, c.Length); bool hung = c.State == State.Climb;
            var p = new Shape { Lean = Quaternion.identity };
            float height = edge.y - from.y; var across = Vector3.Cross(Vector3.up, -n);
            Vector3 At(float out_, float up) => edge + n * out_ + Vector3.up * up;
            // Hips: below the hands, chest to the edge, pushed up on the arms, over the top, standing
            var h0 = from + Vector3.up * 0.87f + n * (hung ? -0.04f : 0.14f); var h1 = At(0.3f, Mathf.Max(-0.3f, h0.y - edge.y)); var h2 = At(0.24f, Mathf.Max(-0.02f, h0.y - edge.y)); var h3 = At(-0.06f, 0.55f); var h4 = to + Vector3.up * 0.86f;
            var hipsAt = t < 0.4f ? Vector3.Lerp(h0, h1, Span(0.04f, 0.4f, t)) : t < 0.6f ? Vector3.Lerp(h1, h2, Span(0.4f, 0.6f, t)) : t < 0.8f ? Vector3.Lerp(h2, h3, Span(0.6f, 0.8f, t)) : Vector3.Lerp(h3, h4, Span(0.8f, 1f, t));
            float bend = Span(0.3f, 0.6f, t) * (1f - Span(0.74f, 1f, t));
            Trunk(ref p, 0f, 0f, 22f * bend, 16f * bend, 10f * bend, -22f * bend - 8f * (1f - t)); p.Hips = Local(hipsAt);
            // Hands: hooked on the edge, then palms on top, then free
            var stand = Stand(); var top = c.State == State.Climb ? c.Hold.Stone : null;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f; var point = edge + across * (s * 0.22f);
                if (hung) { var l = c.Hold.Ledge; point = l.At(Fit(l, c.Hold.U + s * Side(l) * 0.22f)); }
                var stone = top ?? Ground(w, point - n * 0.03f);
                var hook = Grip(i, point, n, stone, hung ? t < 0.4f : t > 0.14f && t < 0.4f); var press = Press(i, point, n, stone, t > 0.52f && t < (i == 0 ? 0.62f : 0.66f));
                var limb = t < 0.4f ? hook : Mix(hook, press, Span(0.4f, 0.52f, t));
                var free = i == 0 ? stand.HandR : stand.HandL; free.At += Local(to);
                if (t > 0.62f) limb = Mix(limb, free, Span(i == 0 ? 0.62f : 0.66f, 0.92f, t));
                if (i == 0) p.HandR = limb; else p.HandL = limb;
            }
            // Feet: walk up the wall or push off, one onto the edge, then the other
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f; var side = across * (s * 0.12f);
                var start = from + side + Vector3.up * Rig.AnkleHigh;
                var push = At(0.27f, Mathf.Max(-1.3f + 0.22f * (1 - i), from.y - edge.y + Rig.AnkleHigh)) + side;
                var on = At(-0.07f - 0.12f * i, Rig.AnkleHigh) + side; var end = to + side + Vector3.up * Rig.AnkleHigh;
                float a = i == 0 ? 0.48f : 0.64f, b = i == 0 ? 0.76f : 0.99f;
                var ankle = Vector3.Lerp(hung ? Vector3.Lerp(start, push, Span(0f, 0.2f, t)) : start, push, Span(0.2f, 0.45f, t));
                // Up first, then in: or the boot cuts through the lip of the top
                if (t > a) { float k = Span(a, b, t), rise = Span(0f, 0.65f, k); var goal = i == 0 ? on : end; ankle = Vector3.Lerp(push, goal, Span(0.2f, 1f, k)); ankle.y = Mathf.Lerp(push.y, goal.y, rise) + 0.2f * Mathf.Sin(Mathf.PI * k); ankle += n * (0.16f * Mathf.Sin(Mathf.PI * k)); }
                if (i == 0 && t > 0.82f) ankle = Vector3.Lerp(on, end, Span(0.82f, 1f, t));
                // The hips pass close over the feet: a leg cannot fold to nothing, so the boot swings wide of them
                var fold = ankle - (hipsAt + side * 0.8f); float room = 0.36f - fold.magnitude;
                if (room > 0f) ankle += (n * 0.6f + across * (s * 0.8f)) * room;
                // Knees out while the trunk is close against the face
                var limb = new Limb { At = Local(ankle), Turn = Q.X(t < a ? 10f : 0f) * Q.Y(s * 8f), Pole = t < 0.3f && !hung ? V(s * 1.2f, 0f, 0.35f) : V(s * 0.45f, 0f, 1f) };
                if (i == 0) p.FootR = limb; else p.FootL = limb;
            }
            return p;
        }

        static Stone Ground(World w, Vector3 p) => w.Floor(p, 0.05f, 0.1f, 0.1f, out _, out var s) ? s : null;

        Shape Vault(Climber c)
        {
            float t = c.Time / Mathf.Max(0.01f, c.Length), top = c.Top; var from = c.MoveFrom; var to = c.MoveTo; var p = new Shape { Lean = Quaternion.identity };
            var n = Edge(from, to); var edge = c.Goal != null ? c.Goal.Point : Vector3.Lerp(from, to, 0.4f);
            float hump = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 1.05f));
            var hipsAt = Vector3.Lerp(from, to, t) + Vector3.up * Mathf.Lerp(0.82f, top - from.y + 0.42f, Mathf.Pow(hump, 0.6f));
            Trunk(ref p, 0f, 0f, 20f * hump, 8f, 2f, -20f * hump); p.Hips = Local(hipsAt); p.HipsTurn.z = -16f * hump; p.Chest.z = -6f * hump;
            var right = Vector3.Cross(Vector3.up, -n);
            var hand = Press(1, edge - right * 0.2f - n * 0.02f, n, null, t > 0.24f && t < 0.56f); hand.Pole = V(-1f, 0f, -0.4f);
            var before = Arm(1, 0.3f, 1.05f, 0.35f, V(0f, -0.3f, 1f), V(0f, 1f, 0f)); var after = Arm(1, 0.3f, 0.95f, -0.1f, V(0f, -1f, 0f), V(1f, 0f, 0f));
            p.HandL = t < 0.24f ? Mix(before, hand, Span(0.06f, 0.24f, t)) : t < 0.56f ? hand : Mix(hand, after, Span(0.56f, 0.8f, t));
            p.HandR = Arm(0, 0.45f, 1.25f, -0.08f - 0.1f * hump, V(0.5f, -0.3f, -0.5f), V(0.3f, 1f, 0f));
            for (int i = 0; i < 2; i++)
            {
                // Both legs tucked, swung out to the side clear of the top
                float k = Mathf.Clamp01(t * 1.1f - 0.05f * i), lift = Mathf.Pow(Mathf.Sin(Mathf.PI * k), 0.5f);
                var ankle = Vector3.Lerp(from, to, Ease(k)) + right * (0.1f + (0.24f + 0.1f * i) * lift) + Vector3.up * Mathf.Lerp(Rig.AnkleHigh, top - from.y + 0.17f + 0.04f * i, lift) + n * (0.05f * i);
                var limb = new Limb { At = Local(ankle), Turn = Q.X(20f * lift), Pole = V(0.3f, 0.5f, 1f) };
                if (i == 0) p.FootR = limb; else p.FootL = limb;
            }
            return p;
        }

        // ───────────────────────────── The rope ─────────────────────────────

        /// <summary> A fist round the rope at a point; down runs along the rope away from where it hangs from </summary>
        Limb RopeHand(int side, Vector3 at, Vector3 down_, bool held)
        {
            float s = side == 0 ? 1f : -1f; var up = -down_.normalized; var across = root * V(-s, 0f, 0.25f); across = (across - up * Vector3.Dot(across, up)).normalized;
            var back = Vector3.Cross(up, across) * s; if (Vector3.Dot(back, root * Vector3.forward) < 0f) back = -back;
            var turn = Q.Look(across, back); var wrist = at - turn * V(0f, -0.036f, 0.074f);
            return new Limb { At = Local(wrist), Turn = LocalTurn(turn), Curl = new Vector2(82f, 92f), Pole = V(s * 0.8f, -0.6f, -0.4f), Rope = held, Held = held };
        }

        Shape OnRope(Climber c)
        {
            var r = c.Rope; var p = new Shape { Lean = Quaternion.identity }; var along = (r.Hands - r.Pivot).normalized;
            float push = Vector3.Dot(c.Speed, root * Vector3.forward) / 6f;
            Trunk(ref p, 1.035f, -0.09f, 6f - 14f * push, -4f, -8f, -8f);
            var about = V(0f, Parkour.Rope.Reach, 0f); p.Lean = Q.Between(Vector3.down, Q.Inv(root) * along); p.About = about;
            p.HandR = RopeHand(0, r.Hands, along, true); p.HandL = RopeHand(1, r.Hands + along * 0.21f, along, true);
            p.FootR = Leg(0, 0.05f, 0.34f + 0.05f * push, 0.04f + 0.3f * Mathf.Max(-0.4f, push), 25f, 0.8f); p.FootL = Leg(1, 0.05f, 0.24f, -0.04f + 0.24f * Mathf.Max(-0.4f, push), 35f, 0.8f);
            if (c.Aim != null) Watch(ref p, c.Aim.Point, 0.7f);
            return p;
        }

        // ───────────────────────────── From places to joints ─────────────────────────────

        /// <summary> How far the trunk has to move for a part of it to leave the stone: down from under a lintel, else back towards the line the climber stands on </summary>
        Vector3 Out_of(World w, Vector3 p, float r)
        {
            if (!w.Touches(p, r)) return Vector3.zero;
            var low = new Vector3(p.x, feet.y + 0.3f, p.z);
            if (p.y > low.y && !w.Touches(low, r) && w.Ray(low, Vector3.up, p.y - low.y + r, out var roof)) return Vector3.down * Mathf.Max(0f, p.y + r - roof.Point.y);
            var axis = new Vector3(feet.x, p.y, feet.z); var d = p - axis; float far = d.magnitude;
            if (far > 0.02f && w.Ray(axis, d, far + r, out var hit)) return -d / far * Mathf.Max(0f, far + r - hit.Distance);
            return Vector3.zero;
        }

        World stone;

        void Solve(Shape p, Climber c, World w, float dt)
        {
            stone = w;
            var at = Out.At; var turn = Out.Turn; var rest = Rig.Rest;
            var tilt = root * p.Lean;
            if (Out.Looks && c.Aim == null) Out.Looks = false;

            // Reach: a held hand out of reach pulls the trunk along
            var shift = Vector3.zero;
            float longest = Mathf.Sqrt(Rig.UpperArm * Rig.UpperArm + Rig.Forearm * Rig.Forearm - 2f * Rig.UpperArm * Rig.Forearm * Mathf.Cos(166f * Mathf.Deg2Rad));
            for (int pass = 0; pass < 4; pass++)
            {
                Trunk(p, tilt, World(p.Hips) + shift);
                for (int i = 0; i < 2; i++)
                {
                    var limb = i == 0 ? p.HandR : p.HandL; if (!limb.Held) continue;
                    var goal = World(limb.At); var d = goal - Shoulder(i, goal); float far = d.magnitude;
                    if (far > longest) shift += d * ((far - longest) / far);
                }
                for (int i = 0; i < 2; i++)
                {
                    var limb = i == 0 ? p.FootR : p.FootL; if (!limb.Planted) continue; int thigh = i == 0 ? Bones.ThighR : Bones.ThighL;
                    var hip = at[0] + turn[0] * (rest[thigh] - rest[0]); var d = World(limb.At) - hip; float far = d.magnitude, leg = (Rig.Thigh + Rig.Shin) * 0.99f;
                    if (far > leg) shift += d * ((far - leg) / far);
                }
            }
            shift = Vector3.ClampMagnitude(shift, 0.45f);
            // Head, chest and hips stay out of the stone
            Trunk(p, tilt, World(p.Hips) + shift);
            var clear = Out_of(w, at[Bones.Head] + turn[Bones.Head] * V(0f, 0.08f, 0.01f), 0.1f);
            clear += Out_of(w, at[Bones.Chest] + turn[Bones.Chest] * V(0f, 0.08f, 0f) + clear, 0.11f);
            clear += Out_of(w, at[Bones.Hips] + clear, 0.1f);
            shift += Vector3.ClampMagnitude(clear, 0.6f);
            Trunk(p, tilt, World(p.Hips) + correction.Step(shift, dt, 0.06f, since <= dt * 1.5f ? 0.002f : 0.012f));

            for (int i = 0; i < 2; i++)
            {
                var l = i == 0 ? p.HandR : p.HandL; int arm = i == 0 ? Bones.ArmR : Bones.ArmL, fore = arm + 1, hand = arm + 2, clav = i == 0 ? Bones.ClavR : Bones.ClavL;
                var goal = World(l.At); var rotation = root * l.Turn;
                var shoulder = Shoulder(i, goal); Out.Goal[i] = goal;
                var pole = root * l.Pole;
                // A free hand goes round beside its own shoulder, not through it, or the elbow would whip
                if (!l.Held && !l.Rope) { float need = 0.38f - (goal - shoulder).magnitude; if (need > 0f) goal += root * V(i == 0 ? 1.7f : -1.7f, 0f, 0f) * need; }
                var asked = goal; goal = Flying(i, goal, (l.Held || l.Rope) && since > dt * 1.5f, 6f, dt);
                Limbs(i, shoulder, goal, pole, Rig.UpperArm, Rig.Forearm, dt, out var elbow, out var wrist, out var side);
                var upper = Q.To(rest[fore] - rest[arm], Vector3.back, elbow - shoulder, side);
                var along = (wrist - elbow).normalized; var restAlong = Rig.Wrist - Rig.Elbow; if (i == 1) restAlong.x = -restAlong.x;
                var lower = Q.Between(upper * restAlong, along) * upper;
                // The forearm twists after the hand
                var palm = lower * V(i == 0 ? -1f : 1f, 0f, 0f); var want = rotation * Vector3.down; want -= along * Vector3.Dot(want, along); palm -= along * Vector3.Dot(palm, along);
                float weight = Mathf.Clamp01(want.magnitude * 1.6f), angle = Mathf.Atan2(Vector3.Dot(Vector3.Cross(palm, want), along), Vector3.Dot(palm, want)) * Mathf.Rad2Deg;
                lower = Q.Axis(along, Mathf.Clamp(angle, -130f, 130f) * weight * 0.85f) * lower;
                at[arm] = shoulder; turn[arm] = upper; at[fore] = elbow; turn[fore] = lower; at[hand] = wrist; turn[hand] = rotation;
                int half = Bones.HalfShoulder + i; at[half] = shoulder; turn[half] = Q.Half(turn[clav], upper); half = Bones.HalfElbow + i; at[half] = elbow; turn[half] = Q.Half(upper, lower);
                // Fingers
                int first = i == 0 ? Bones.FingersR : Bones.FingersL, mirror = i == 0 ? 1 : -1;
                for (int f = 0; f < 5; f++)
                {
                    Parkour.Hand.Bend(f, mirror, l.Curl.x, l.Curl.y, out var q1, out var q2);
                    Parkour.Hand.Joints(f, mirror, l.Curl.x, l.Curl.y, out var k, out var m, out _);
                    at[first + f * 2] = wrist + rotation * k; turn[first + f * 2] = rotation * q1; at[first + f * 2 + 1] = wrist + rotation * m; turn[first + f * 2 + 1] = rotation * q2;
                }
                bool still = (i == 0 ? handR : handL).Left < 0.004f && (i == 0 ? turnHR : turnHL).Left < 0.08f;
                bool there = (wrist - asked).sqrMagnitude < 0.004f * 0.004f;
                Out.Held[i] = l.Held && !l.Rope && still && there; Out.OnRope[i] = l.Rope && still && there; Out.Short[i] = (l.Held || l.Rope) && still && !there; Out.Under[i] = l.Stone;
            }

            for (int i = 0; i < 2; i++)
            {
                var l = i == 0 ? p.FootR : p.FootL; int thigh = i == 0 ? Bones.ThighR : Bones.ThighL, shin = thigh + 1, foot = thigh + 2;
                var hip = at[Bones.Hips] + turn[Bones.Hips] * (rest[thigh] - rest[Bones.Hips]); var goal = World(l.At); var rotation = root * l.Turn; Out.Goal[2 + i] = goal;
                // A swinging foot that would be inside a step goes over its top
                if (w.Touches(goal, l.Planted ? 0.035f : 0.09f) && w.Ray(goal + Vector3.up * 0.45f, Vector3.down, 0.45f, out var top)) goal.y = top.Point.y + 0.09f;
                var asked = goal; goal = Flying(2 + i, goal, l.Planted && since > dt * 1.5f, 8f, dt);
                Limbs(2 + i, hip, goal, root * l.Pole, Rig.Thigh, Rig.Shin, dt, out var knee, out var ankle, out var side);
                var upper = Q.To(rest[shin] - rest[thigh], Vector3.forward, knee - hip, side); var lower = Q.To(rest[foot] - rest[shin], Vector3.forward, ankle - knee, side);
                at[thigh] = hip; turn[thigh] = upper; at[shin] = knee; turn[shin] = lower; at[foot] = ankle; turn[foot] = rotation;
                int half = Bones.HalfHip + i; at[half] = hip; turn[half] = Q.Half(turn[Bones.Hips], upper); half = Bones.HalfKnee + i; at[half] = knee; turn[half] = Q.Half(upper, lower);
                bool set = l.Planted && (i == 0 ? footR : footL).Left < 0.004f && (i == 0 ? turnFR : turnFL).Left < 0.08f, met = (ankle - asked).sqrMagnitude < 0.004f * 0.004f;
                Out.Planted[i] = set && met; Out.Short[2 + i] = set && !met;
            }

            // The satchel hangs from the hips and swings
            at[Bones.Satchel] = at[Bones.Hips] + turn[Bones.Hips] * (rest[Bones.Satchel] - rest[Bones.Hips]);
            turn[Bones.Satchel] = turn[Bones.Hips] * Q.X(Threads.Swing) * Q.Z(-Threads.SwingAcross);
        }

        /// <summary> A free hand or foot moves about the body no faster than a limb can </summary>
        Vector3 Flying(int i, Vector3 goal, bool resting, float most, float dt)
        {
            // Nor does it get going all at once: each step only a little faster than the one before
            if (bend[i] != Vector3.zero && !(resting && (goal - feet - at_[i]).magnitude < 7.5f * dt)) goal = feet + Vector3.MoveTowards(at_[i], goal - feet, Mathf.Min(most * dt, pace[i] + 0.9f * dt));
            pace[i] = (goal - feet - at_[i]).magnitude; at_[i] = goal - feet; return goal;
        }

        /// <summary> The two bones, with the side the joint sticks out to turning no faster than a joint can swivel </summary>
        void Limbs(int i, Vector3 from, Vector3 goal, Vector3 pole, float a, float b, float dt, out Vector3 joint, out Vector3 end, out Vector3 side)
        {
            // Where the limb points along its pole the side is undecided: elbows then go outwards, knees forwards
            var way = (goal - from).normalized; float parallel = Mathf.Abs(Vector3.Dot(pole.normalized, way));
            pole = pole.normalized + root * (i < 2 ? V(i == 0 ? 1f : -1f, -0.3f, 0f) : V(0f, 0.3f, 1f)) * (parallel * parallel * parallel);
            TwoBone3.Solve(from, goal, pole, a, b, out joint, out end, out side);
            // A knee or elbow that would go into stone swivels out of it
            float thick = i < 2 ? 0.04f : 0.05f;
            if (stone.Touches(joint, thick))
                for (int k = 0; k < 4; k++)
                {
                    float s_ = i % 2 == 0 ? 1f : -1f;
                    var other = root * (k == 0 ? V(s_, 0f, 0.2f) : k == 1 ? V(s_, -0.2f, -0.6f) : k == 2 ? V(0.2f * s_, 0f, -1f) : V(0.2f * s_, 1f, -0.3f));
                    TwoBone3.Solve(from, goal, other, a, b, out var j2, out var e2, out var s2);
                    if (!stone.Touches(j2, thick)) { joint = j2; end = e2; side = s2; break; }
                }
            var was_ = bend[i];
            if (was_ != Vector3.zero)
            {
                // Last step's side, carried round with the limb
                var old = Q.Between(ran[i], way) * was_; old -= way * Vector3.Dot(old, way);
                if (old.sqrMagnitude > 0.01f)
                {
                    old.Normalize(); float angle = Vector3.Angle(old, side), most = 700f * dt;
                    if (angle > most) TwoBone3.Solve(from, goal, Q.Axis(way, Vector3.Dot(Vector3.Cross(old, side), way) >= 0f ? most : -most) * old, a, b, out joint, out end, out side);
                }
            }
            bend[i] = side; ran[i] = way;
        }

        void Trunk(Shape p, Quaternion tilt, Vector3 hipsAt)
        {
            var at = Out.At; var turn = Out.Turn; var rest = Rig.Rest;
            at[Bones.Hips] = hipsAt; turn[Bones.Hips] = tilt * Q.E(p.HipsTurn);
            at[Bones.Spine] = at[0] + turn[0] * (rest[1] - rest[0]); turn[Bones.Spine] = turn[0] * Q.E(p.Spine);
            at[Bones.Chest] = at[1] + turn[1] * (rest[2] - rest[1]); turn[Bones.Chest] = turn[1] * Q.E(p.Chest);
            at[Bones.Neck] = at[2] + turn[2] * (rest[3] - rest[2]); turn[Bones.Neck] = turn[2] * Q.E(p.Head * 0.4f);
            at[Bones.Head] = at[3] + turn[3] * (rest[4] - rest[3]); turn[Bones.Head] = turn[3] * Q.E(p.Head * 0.6f);
            for (int i = 0; i < 2; i++) { int c = Bones.ClavR + i; at[c] = at[2] + turn[2] * (rest[c] - rest[2]); turn[c] = turn[2]; }
        }

        /// <summary> Where a shoulder is when its hand goes to a point; the collarbone takes its share of a high arm </summary>
        Vector3 Shoulder(int side, Vector3 goal)
        {
            var at = Out.At; var rest = Rig.Rest; int clav = Bones.ClavR + side, arm = side == 0 ? Bones.ArmR : Bones.ArmL;
            var chestTurn = Out.Turn[Bones.Chest]; var from = at[clav] + chestTurn * (rest[arm] - rest[clav]);
            var d = Q.Inv(chestTurn) * (goal - from); float high = Vector3.Angle(Vector3.down, d);
            float lift = Mathf.Clamp((high - 60f) * 0.3f, 0f, 32f) * (side == 0 ? 1f : -1f);
            Out.Turn[clav] = chestTurn * Q.Z(lift);
            return at[clav] + Out.Turn[clav] * (rest[arm] - rest[clav]);
        }
    }
}
