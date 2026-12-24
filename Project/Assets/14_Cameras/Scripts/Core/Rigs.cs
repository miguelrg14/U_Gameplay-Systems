// Miguel Rodríguez Gallego
using UnityEngine;

namespace Gameplay.Cameras
{
    public enum Cam { Orbit, Follow, Group, Lock, Rail, Fixed, First, Top, Side, Cine, Simple }

    /// <summary> Somebody a camera can look at </summary>
    public struct Actor
    {
        public Vector3 Feet, Velocity; public float Yaw;
        public Vector3 Chest => Feet + new Vector3(0f, 1.05f, 0f);
        public Vector3 Head => Feet + new Vector3(0f, 1.5f, 0f);
    }

    /// <summary> Each idea of the system, to turn off one at a time </summary>
    public sealed class Ideas { public bool Damping = true, LookAhead = true, Whiskers = true, SlowReturn = true, FairBlends = true; }

    /// <summary> What every camera is told each step </summary>
    public sealed class Scene
    {
        public Stage Stage; public Ideas Ideas = new Ideas(); public Actor Hero, Rival; public float Aspect = 1.25f;
        public readonly Actor[] Group = new Actor[3];
        /// <summary> The mouse this step, in degrees </summary>
        public float LookX, LookY;
        public float Half(float half) => Ideas.Damping ? half : 0f;
    }

    /// <summary> A virtual camera: it always knows what it would show, live or not </summary>
    public abstract class Virtual
    {
        public readonly Cam Id; public readonly string Name; public readonly int Number;
        public Shot Shot; public bool Live, Used, Cut; protected bool started;
        protected Virtual(Cam id, string name) { Id = id; Name = name; Number = (int)id + 1; }
        public virtual void Reset() => started = false;
        public void Step(Scene s, float dt) { Cut = false; Think(s, dt); started = true; }
        protected abstract void Think(Scene s, float dt);
    }

    /// <summary> Over the shoulder: keeps clear of walls with a fan of feelers, comes in fast and goes out slowly </summary>
    public sealed class Orbit : Virtual
    {
        public float Yaw = 90f, Pitch = 13f, Length = 3.6f, Shoulder = 0.42f;
        public float Arm { get; private set; }
        public const float Ball = 0.2f;
        static readonly float[] Fan = { -36f, -18f, 18f, 36f };
        /// <summary> For the debug view: where each feeler went and whether it met something </summary>
        public readonly Vector3[] Feeler = new Vector3[4]; public readonly bool[] Met = new bool[4]; public Vector3 Pivot;
        Vector3 focus, was; float idle = 9f, turn;

        public Orbit() : base(Cam.Orbit, "Third person") { }

        protected override void Think(Scene s, float dt)
        {
            var hero = s.Hero; var head = hero.Head + new Vector3(0f, 0.12f, 0f);
            if (!started) { focus = was = head; Yaw = hero.Yaw; Arm = Length; turn = 0f; }
            focus = Damp.Step(focus, was, head, s.Half(0.05f), dt); was = head;
            idle += dt;
            if (Live && (Mathf.Abs(s.LookX) + Mathf.Abs(s.LookY) > 0.05f)) { Yaw += s.LookX; Pitch = Mathf.Clamp(Pitch + s.LookY, -30f, 60f); idle = 0f; turn = 0f; }
            else
            {
                float flat = new Vector2(hero.Velocity.x, hero.Velocity.z).magnitude;
                // Left alone it comes round behind the courier, gathering speed rather than jerking
                float want = idle > 1.5f && flat > 0.5f ? Mathf.Clamp(Mathf.DeltaAngle(Yaw, hero.Yaw) * 1.3f, -75f, 75f) : 0f;
                // out of the picture it can simply stay behind him, ready
                if (!Used) { turn = 0f; Yaw = Damp.To(Yaw, Yaw + Mathf.DeltaAngle(Yaw, hero.Yaw), 0.25f, dt); }
                else { turn = Mathf.MoveTowards(turn, want, 160f * dt); Yaw += turn * dt; }
                if (idle > 1.5f) Pitch = Damp.To(Pitch, 13f, 0.6f, dt);
            }
            // the shoulder, itself held clear of the wall beside
            var right = new Vector3(Mathf.Cos(Yaw * Mathf.Deg2Rad), 0f, -Mathf.Sin(Yaw * Mathf.Deg2Rad));
            float side = s.Stage.Cast(focus, right, Shoulder, Ball); Pivot = focus + right * side;
            var back = -Mathq.Ahead(Yaw, Pitch);
            float hit = s.Stage.Cast(Pivot, back, Length, Ball), goal = hit, push = 0f;
            for (int i = 0; i < Fan.Length; i++)
            {
                var way = -Mathq.Ahead(Yaw + Fan[i], Pitch); float free = s.Stage.Cast(Pivot, way, Length, Ball * 0.6f);
                Feeler[i] = Pivot + way * free; Met[i] = free < Length - 1e-3f;
                if (!s.Ideas.Whiskers || !Met[i]) continue;
                float near = 1f - Mathf.Abs(Fan[i]) / 54f, closed = 1f - free / Length;
                // a wall on one side turns the camera away from it, and one about to cross draws it in early
                push -= Mathf.Sign(Fan[i]) * closed * near;
                if (Mathf.Abs(Fan[i]) < 20f) goal = Mathf.Min(goal, Mathf.Lerp(Length, free, 0.6f));
            }
            if (Used && idle > 0.6f && s.Ideas.Whiskers) Yaw += push * 55f * dt;
            float half = goal < Arm ? 0.06f : s.Ideas.SlowReturn ? 0.45f : 0.02f;
            Arm = started ? Damp.To(Arm, goal, half, dt) : goal;
            Arm = Mathf.Min(Arm, hit);
            Shot = new Shot { At = Pivot + back * Arm, Yaw = Yaw, Pitch = Pitch, Field = 58f };
        }
    }

    /// <summary>
    ///     Follows from a fixed direction. Inside the dead zone nothing moves; past it the frame gives way softly,
    ///     and at the edge of the soft zone it is held; it looks where the courier is heading
    /// </summary>
    public sealed class Follow : Virtual
    {
        public float Yaw = 68f, Pitch = 23f, Distance = 5.6f, Field = 44f;
        public const float DeadX = 0.14f, DeadY = 0.14f, SoftX = 0.5f, SoftY = 0.5f, Height = 1f;
        Vector3 focus, lead, leadWas, goalWas; float arm;
        public Follow() : base(Cam.Follow, "Follow") { }

        protected override void Think(Scene s, float dt)
        {
            var point = s.Hero.Feet + new Vector3(0f, Height, 0f);
            var velocity = s.Ideas.LookAhead ? new Vector3(s.Hero.Velocity.x, 0f, s.Hero.Velocity.z) : Vector3.zero;
            if (!started) { focus = goalWas = point; lead = Vector3.zero; leadWas = velocity; arm = Distance; }
            lead = Damp.Step(lead, leadWas, velocity, 0.3f, dt); leadWas = velocity;
            var ahead = point + lead * 0.45f;
            var at = new Shot { Yaw = Yaw, Pitch = Pitch }; Vector3 right = at.Right, up = at.Up;
            float t = Mathf.Tan(Field * 0.5f * Mathf.Deg2Rad) * Distance, w = t * s.Aspect;
            var d = ahead - focus; float x = Vector3.Dot(d, right), y = Vector3.Dot(d, up);
            var goal = focus + right * (x - Mathf.Clamp(x, -DeadX * w, DeadX * w)) + up * (y - Mathf.Clamp(y, -DeadY * t, DeadY * t)) + at.Forward * Vector3.Dot(d, at.Forward);
            focus = started ? Damp.Step(focus, goalWas, goal, s.Half(0.22f), dt) : focus; goalWas = goal;
            // the soft zone is a promise: the courier himself never leaves it
            d = point - focus; x = Vector3.Dot(d, right); y = Vector3.Dot(d, up);
            focus += right * (x - Mathf.Clamp(x, -SoftX * w, SoftX * w)) + up * (y - Mathf.Clamp(y, -SoftY * t, SoftY * t));
            var from = Vector3.Distance(focus, point) < 0.05f || s.Stage.Sees(point, focus) ? focus : point;
            float free = s.Stage.Cast(from, -at.Forward, Distance, Orbit.Ball);
            arm = started ? Mathf.Min(free, Damp.To(arm, free, free < arm ? 0.05f : 0.45f, dt)) : free;
            Shot = new Shot { At = from - at.Forward * arm, Yaw = Yaw, Pitch = Pitch, Field = Field };
        }
    }

    /// <summary> Everybody in: looks across the group and stands just far enough back </summary>
    public sealed class Group : Virtual
    {
        public float Yaw, Pitch = 14f, Field = 42f;
        public const float Ball = 0.35f, Margin = 0.78f;
        public readonly Vector3[] Points = new Vector3[6];
        float yawWas, field;
        public Group() : base(Cam.Group, "Group") { }

        protected override void Think(Scene s, float dt)
        {
            for (int i = 0; i < 3; i++) { Points[i * 2] = s.Group[i].Feet + new Vector3(0f, 0.1f, 0f); Points[i * 2 + 1] = s.Group[i].Head; }
            // across the long way of the group: the axis its feet spread along, seen from the side already being used
            var mid = (s.Group[0].Feet + s.Group[1].Feet + s.Group[2].Feet) / 3f; float xx = 0f, zz = 0f, xz = 0f;
            for (int i = 0; i < 3; i++) { var d = s.Group[i].Feet - mid; xx += d.x * d.x; zz += d.z * d.z; xz += d.x * d.z; }
            float axis = 90f - 0.5f * Mathf.Atan2(2f * xz, xx - zz) * Mathf.Rad2Deg, across = axis + 90f;
            if (!started) { if (Mathf.Abs(Mathf.DeltaAngle(across, 0f)) > 90f) across += 180f; Yaw = yawWas = across; field = Field; }
            else if (Mathf.Abs(Mathf.DeltaAngle(across, Yaw)) > 90f) across += 180f;
            float eased = Damp.Angle(Yaw, yawWas, across, s.Half(0.5f), dt); yawWas = across; Yaw = started ? Mathf.MoveTowardsAngle(Yaw, eased, 50f * dt) : eased;
            var at = Mathq.Fit(Points, 6, Ball, Yaw, Pitch, Field, s.Aspect, Margin, 2.6f, out float back);
            // against a wall: a wider lens instead of standing in it, just wide enough
            var forward = Mathq.Ahead(Yaw, Pitch); float wide = Field;
            if (s.Stage.Cast(at + forward * back, -forward, back, Orbit.Ball) < back - 1e-3f)
            {
                float low = Field, high = 84f;
                for (int k = 0; k < 10; k++)
                {
                    float half = (low + high) * 0.5f; var p = Mathq.Fit(Points, 6, Ball, Yaw, Pitch, half, s.Aspect, Margin, 2.2f, out float d);
                    if (s.Stage.Cast(p + forward * d, -forward, d, Orbit.Ball) < d - 1e-3f) low = half; else high = half;
                }
                wide = high;
            }
            field = started ? Damp.To(field, wide, s.Half(wide > field ? 0.08f : 0.4f), dt) : wide;
            at = Mathq.Fit(Points, 6, Ball, Yaw, Pitch, field, s.Aspect, Margin, 2.2f, out back);
            Shot = new Shot { At = at, Yaw = Yaw, Pitch = Pitch, Field = field };
        }
    }

    /// <summary> Locked on an opponent: behind the courier and a little aside, both always in the picture </summary>
    public sealed class LockOn : Virtual
    {
        readonly Vector3[] points = new Vector3[4];
        float yaw, yawWas, arm; public const float Aside = 24f;
        public LockOn() : base(Cam.Lock, "Lock on") { }

        protected override void Think(Scene s, float dt)
        {
            var line = s.Rival.Feet - s.Hero.Feet; line.y = 0f;
            float want = line.sqrMagnitude > 0.04f ? Mathq.Yaw(line) - Aside : yaw;
            if (!started) { yaw = yawWas = want; }
            // the faster the line swings, the more it lags: the courier circling close must not whip the picture round
            yaw = Damp.Angle(yaw, yawWas, want, s.Half(Mathf.Lerp(0.9f, 0.3f, line.magnitude / 3f)), dt); yawWas = want;
            points[0] = s.Hero.Feet + new Vector3(0f, 0.6f, 0f); points[1] = s.Hero.Head; points[2] = s.Rival.Feet + new Vector3(0f, 0.6f, 0f); points[3] = s.Rival.Head;
            var at = Mathq.Fit(points, 4, 0.35f, yaw, 17f, 50f, s.Aspect, 0.8f, 3.4f, out float back);
            var forward = Mathq.Ahead(yaw, 17f); var mid = at + forward * back;
            float free = s.Stage.Cast(mid, -forward, back, Orbit.Ball);
            arm = started ? Mathf.Min(free, Damp.To(arm, free, free < arm ? 0.06f : 0.45f, dt)) : free;
            Shot = new Shot { At = mid - forward * arm, Yaw = yaw, Pitch = 17f, Field = Mathf.Min(75f, 50f + Mathf.Max(0f, back - arm) * 9f) };
        }
    }

    /// <summary> A crane on a spline: it goes along as the courier does and keeps him a third up the picture </summary>
    public sealed class Rail : Virtual
    {
        public readonly Vector3[] Way = { new Vector3(10.5f, 3.9f, 2f), new Vector3(9f, 4f, 2.6f), new Vector3(7f, 4.9f, 2.9f), new Vector3(4.6f, 5.4f, 2.8f), new Vector3(2.4f, 5.6f, 3.2f), new Vector3(1f, 5.6f, 3.6f) };
        public float From = 8f, To = 3f; float along, was;
        public Rail() : base(Cam.Rail, "Crane") { }

        /// <summary> Catmull-Rom through the points between the first and last </summary>
        public Vector3 At(float t)
        {
            int n = Way.Length - 3; float u = Mathf.Clamp01(t) * n; int i = Mathf.Min((int)u, n - 1); u -= i;
            Vector3 a = Way[i], b = Way[i + 1], c = Way[i + 2], d = Way[i + 3];
            return 0.5f * (2f * b + (c - a) * u + (2f * a - 5f * b + 4f * c - d) * (u * u) + (3f * b - a - 3f * c + d) * (u * u * u));
        }

        protected override void Think(Scene s, float dt)
        {
            float want = Mathf.InverseLerp(From, To, s.Hero.Feet.x);
            if (!started) along = was = want;
            along = Damp.Step(along, was, want, s.Half(0.5f), dt); was = want;
            var shot = new Shot { At = At(along), Field = 46f };
            shot.Place(s.Hero.Chest, 0f, -0.15f, s.Aspect); Shot = shot;
        }
    }

    /// <summary> Fixed cameras: the one that sees the courier best is on, and it changes by cutting </summary>
    public sealed class FixedShots : Virtual
    {
        public readonly Vector3[] At = { new Vector3(-7.85f, 2.55f, -0.45f), new Vector3(-11.7f, 2.6f, -4.7f), new Vector3(-7.9f, 2.4f, -4.7f) };
        public int Now { get; private set; }
        public readonly float[] Score = new float[3];
        float held, yaw, pitch, yawWas, pitchWas;
        public FixedShots() : base(Cam.Fixed, "Fixed shots") { }

        float Rate(Scene s, Vector3 at)
        {
            var hero = s.Hero; var d = at - hero.Chest; float far = d.magnitude;
            float seen = (s.Stage.Sees(at, hero.Head) ? 0.5f : 0f) + (s.Stage.Sees(at, hero.Chest) ? 0.5f : 0f);
            // the right size, and rather his face than his back
            float size = 1f - Mathf.Clamp01(Mathf.Abs(far - 3.2f) / 4f);
            var facing = Mathq.Ahead(hero.Yaw, 0f); float front = Vector3.Dot(new Vector3(d.x, 0f, d.z).normalized, facing) * 0.5f + 0.5f;
            return seen * 3f + size + front * 0.6f;
        }

        protected override void Think(Scene s, float dt)
        {
            for (int i = 0; i < At.Length; i++) Score[i] = Rate(s, At[i]);
            int best = 0; for (int i = 1; i < At.Length; i++) if (Score[i] > Score[best]) best = i;
            held += dt;
            bool jump = !started || !Live && best != Now || best != Now && (Score[Now] < 2f && held > 0.4f || Score[best] > Score[Now] + 0.45f && held > 2f);
            if (jump) { Now = best; held = 0f; Cut = started && Live; }
            var shot = new Shot { At = At[Now], Field = 52f }; shot.LookAt(s.Hero.Chest);
            if (jump) { yaw = yawWas = shot.Yaw; pitch = pitchWas = shot.Pitch; }
            yaw = Damp.Angle(yaw, yawWas, shot.Yaw, s.Half(0.15f), dt); yawWas = shot.Yaw;
            pitch = Damp.Step(pitch, pitchWas, shot.Pitch, s.Half(0.15f), dt); pitchWas = shot.Pitch;
            shot.Yaw = yaw; shot.Pitch = pitch; Shot = shot;
        }
    }

    public sealed class FirstPerson : Virtual
    {
        float yaw, was, look, pitch = 4f;
        public FirstPerson() : base(Cam.First, "First person") { }
        protected override void Think(Scene s, float dt)
        {
            if (!started) { yaw = was = s.Hero.Yaw; look = 0f; }
            yaw = Damp.Angle(yaw, was, s.Hero.Yaw, s.Half(0.08f), dt); was = s.Hero.Yaw;
            if (Live) { look = Mathf.Clamp(look + s.LookX, -110f, 110f); pitch = Mathf.Clamp(pitch + s.LookY, -40f, 50f); if (s.Hero.Velocity.sqrMagnitude > 1f && Mathf.Abs(s.LookX) < 0.05f) look = Damp.To(look, 0f, 0.6f, dt); }
            else if (!Used) { look = 0f; pitch = 4f; }
            Shot = new Shot { At = s.Hero.Head + Mathq.Ahead(yaw, 0f) * 0.14f, Yaw = yaw + look, Pitch = pitch, Field = 72f };
        }
    }

    public sealed class TopView : Virtual
    {
        Vector3 focus, was;
        public TopView() : base(Cam.Top, "Top view") { }
        protected override void Think(Scene s, float dt)
        {
            var point = s.Hero.Chest;
            if (!started) focus = was = point;
            focus = Damp.Step(focus, was, point, s.Half(0.25f), dt); was = point;
            var shot = new Shot { Yaw = 0f, Pitch = 68f, Field = 40f }; shot.At = focus - shot.Forward * 9f; Shot = shot;
        }
    }

    /// <summary> From the side, like a flat game: a dead zone each way, and the picture never passes the ends of the room </summary>
    public sealed class SideView : Virtual
    {
        public float Back = 8.5f, Field = 36f, Left = -13.2f, Right = 0.5f;
        public const float DeadX = 1f, DeadY = 0.4f;
        public Vector2 Focus; Vector2 goal; float z, zWas;
        public SideView() : base(Cam.Side, "Side view") { }
        protected override void Think(Scene s, float dt)
        {
            var p = s.Hero.Chest;
            if (!started) { Focus = goal = new Vector2(p.x, p.y + 0.3f); z = zWas = p.z; }
            var was = goal;
            goal.x = Mathf.Clamp(goal.x, p.x - DeadX, p.x + DeadX); goal.y = Mathf.Clamp(goal.y, p.y + 0.3f - DeadY, p.y + 0.3f + DeadY);
            float half = Mathf.Tan(Field * 0.5f * Mathf.Deg2Rad) * Back * s.Aspect;
            var edge = new Vector2(Mathf.Clamp(goal.x, Left + half, Mathf.Max(Left + half, Right - half)), goal.y);
            var wasEdge = new Vector2(Mathf.Clamp(was.x, Left + half, Mathf.Max(Left + half, Right - half)), was.y);
            Focus.x = Damp.Step(Focus.x, wasEdge.x, edge.x, s.Half(0.2f), dt); Focus.y = Damp.Step(Focus.y, wasEdge.y, edge.y, s.Half(0.2f), dt);
            z = Damp.Step(z, zWas, p.z, s.Half(0.3f), dt); zWas = p.z;
            Shot = new Shot { At = new Vector3(Focus.x, Focus.y + 0.9f, z - Back), Yaw = 0f, Pitch = 6f, Field = Field };
        }
    }

    /// <summary> What a game does with no system at all: a fixed offset, looking at the courier </summary>
    public sealed class Simple : Virtual
    {
        public Simple() : base(Cam.Simple, "Simple camera") { }
        protected override void Think(Scene s, float dt)
        {
            var shot = new Shot { At = s.Hero.Feet + new Vector3(0f, 3.4f, -5.5f), Field = 55f }; shot.LookAt(s.Hero.Chest); Shot = shot;
        }
    }
}
