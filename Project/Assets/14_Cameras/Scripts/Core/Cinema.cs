// Miguel Rodríguez Gallego
using UnityEngine;

namespace Gameplay.Cameras
{
    public enum Size { Two, Medium, Close, Shoulder }

    /// <summary> One way to shoot a beat, with what it scored and why </summary>
    public struct Candidate
    {
        public Shot Shot; public Size Size; public int Side, Of; public float Angle;
        public float Seen, Thirds, Head, Look, Fresh, Fits, Total; public bool Crosses, Blocked;
    }

    /// <summary>
    ///     Shoots a talk between two by itself. It tries a few dozen shots for every line and scores them: the same side of the
    ///     line between them, eyes on a third, room over the head and in front of the gaze, and not the same picture again.
    ///     It only ever crosses the line by moving through it
    /// </summary>
    public sealed class Cinema : Virtual
    {
        public Actor A, B;
        public const float Ratio = 2f;
        /// <summary> Who talks, how long, what is wanted, and whether the camera goes round to the other side </summary>
        struct Beat { public int Speaker; public float Long; public Size Size; public bool Round; public string Line; }
        static readonly Beat[] Script =
        {
            new Beat { Speaker = 0, Long = 2.6f, Size = Size.Two, Line = "Two bowls left, and one is promised." },
            new Beat { Speaker = 1, Long = 2.4f, Size = Size.Shoulder, Line = "Promised to whom?" },
            new Beat { Speaker = 0, Long = 2.4f, Size = Size.Shoulder, Line = "To whoever carries this across town." },
            new Beat { Speaker = 1, Long = 2.2f, Size = Size.Close, Line = "Is it heavy?" },
            new Beat { Speaker = 0, Long = 3.2f, Size = Size.Medium, Round = true, Line = "It is a letter." },
            new Beat { Speaker = 1, Long = 2.4f, Size = Size.Medium, Line = "Then I am your robot." },
            new Beat { Speaker = 0, Long = 2.4f, Size = Size.Two, Line = "Eat first." },
        };

        public const int Kept = 5;
        /// <summary> The best candidates of the last choice, best first </summary>
        public readonly Candidate[] Best = new Candidate[Kept];
        public int Tried { get; private set; }
        public int BeatNow { get; private set; }
        public int Speaker => Script[BeatNow].Speaker;
        public string Line => Script[BeatNow].Line;
        public bool Moving { get; private set; }
        public int SideNow { get; private set; } = 1;
        public bool Done { get; private set; }
        public float Long { get { float t = 0f; foreach (var b in Script) t += b.Long; return t; } }
        float time; Candidate chosen, from;

        public Cinema() : base(Cam.Cine, "Cinematic") { }

        public void Begin() { started = false; }
        public override void Reset() { started = false; }

        /// <summary> Which side of the line from A to B a point is on </summary>
        public int SideOf(Vector3 p) { var u = B.Feet - A.Feet; var d = p - A.Feet; return u.z * d.x - u.x * d.z >= 0f ? 1 : -1; }

        protected override void Think(Scene s, float dt)
        {
            if (!Live) { started = false; Done = false; BeatNow = 0; time = 0f; SideNow = -1; Choose(s, ref Script[0], default, false); chosen = Best[0]; Shot = chosen.Shot; Moving = false; return; }
            time += dt;
            if (time >= Script[BeatNow].Long)
            {
                time = 0f; int next = BeatNow + 1; if (next >= Script.Length) { next = 0; Done = true; }
                BeatNow = next; var before = chosen;
                if (Script[next].Round) SideNow = -SideNow;
                Choose(s, ref Script[next], before, true); chosen = Best[0];
                Moving = Script[next].Round; from = before;
                if (!Moving) Cut = true;
            }
            if (Moving)
            {
                // round the middle of the two, past the end of the line, from one side to the other
                var mid = (A.Head + B.Head) * 0.5f; float t = Mathq.Ease(time / 2.4f);
                Vector3 da = from.Shot.At - mid, db = chosen.Shot.At - mid;
                float ya = Mathq.Yaw(da), around = Mathf.DeltaAngle(ya, Mathq.Yaw(db)), angle = (ya + around * t) * Mathf.Deg2Rad;
                float r = Mathf.Lerp(new Vector2(da.x, da.z).magnitude, new Vector2(db.x, db.z).magnitude, t);
                var shot = new Shot { At = mid + new Vector3(Mathf.Sin(angle) * r, Mathf.Lerp(da.y, db.y, t), Mathf.Cos(angle) * r), Field = Mathf.Lerp(from.Shot.Field, chosen.Shot.Field, t) };
                // it keeps looking at the two, sliding from the framing it had to the framing it is going to
                var a = from.Shot; var b = a; b.LookAt(mid); float yaw0 = Mathf.DeltaAngle(b.Yaw, a.Yaw), pitch0 = a.Pitch - b.Pitch;
                b = chosen.Shot; b.LookAt(mid); float yaw1 = Mathf.DeltaAngle(b.Yaw, chosen.Shot.Yaw), pitch1 = chosen.Shot.Pitch - b.Pitch;
                var look = shot; look.LookAt(mid);
                shot.Yaw = look.Yaw + Mathf.Lerp(yaw0, yaw1, t); shot.Pitch = look.Pitch + Mathf.Lerp(pitch0, pitch1, t);
                Shot = shot; if (time >= 2.4f) { Moving = false; Shot = chosen.Shot; }
                return;
            }
            // a slow push while the line is said
            var held = chosen.Shot; held.At += held.Forward * (0.05f * Mathf.Clamp(Script[BeatNow].Round ? time - 2.4f : time, 0f, 3f)); Shot = held;
        }

        void Choose(Scene s, ref Beat beat, Candidate before, bool hasBefore)
        {
            for (int i = 0; i < Kept; i++) Best[i] = new Candidate { Total = float.MinValue };
            Tried = 0;
            for (int size = 0; size < 4; size++)
                for (int side = -1; side <= 1; side += 2)
                    for (int of = 0; of < 2; of++)
                    {
                        if (size == (int)Size.Two && of != beat.Speaker) continue;
                        for (int k = 0; k < 4; k++) Offer(s, Make(s, (Size)size, side, of, k, hasBefore, before, beat));
                    }
        }

        void Offer(Scene s, Candidate c)
        {
            Tried++;
            for (int i = 0; i < Kept; i++)
            {
                if (c.Total <= Best[i].Total) continue;
                for (int k = Kept - 1; k > i; k--) Best[k] = Best[k - 1];
                Best[i] = c; return;
            }
        }

        Candidate Make(Scene s, Size size, int side, int of, int k, bool hasBefore, Candidate before, in Beat beat)
        {
            var who = of == 0 ? A : B; var other = of == 0 ? B : A;
            var gaze = other.Feet - who.Feet; gaze.y = 0f; float apart = gaze.magnitude; gaze /= Mathf.Max(0.1f, apart);
            var line = B.Feet - A.Feet; var normal = new Vector3(line.z, 0f, -line.x).normalized * side;
            var c = new Candidate { Size = size, Side = side, Of = of };
            var shot = new Shot();
            if (size == Size.Two)
            {
                var mid = (A.Head + B.Head) * 0.5f; c.Angle = 90f - 24f + k * 16f;
                var dir = (normal * Mathf.Sin(c.Angle * Mathf.Deg2Rad) + gaze * Mathf.Cos(c.Angle * Mathf.Deg2Rad)).normalized;
                shot.Field = 36f; shot.At = mid + dir * (apart * 1.9f + 2.4f) + new Vector3(0f, 0.05f, 0f); shot.LookAt(mid - new Vector3(0f, 0.85f, 0f));
            }
            else if (size == Size.Shoulder)
            {
                // from behind the other one, a little outside
                c.Angle = 14f + k * 7f; shot.Field = 34f;
                var back = gaze * Mathf.Cos(c.Angle * Mathf.Deg2Rad) + normal * Mathf.Sin(c.Angle * Mathf.Deg2Rad);
                shot.At = who.Head + back * (apart + 0.9f) + new Vector3(0f, 0.18f, 0f); shot.LookAt(who.Head);
                shot.Place(who.Head, Seat(shot, who, gaze), 0.28f, s.Aspect);
            }
            else
            {
                c.Angle = 22f + k * 16f; shot.Field = size == Size.Close ? 28f : 36f;
                var dir = gaze * Mathf.Cos(c.Angle * Mathf.Deg2Rad) + normal * Mathf.Sin(c.Angle * Mathf.Deg2Rad);
                shot.At = who.Head + dir * (size == Size.Close ? 2.2f : 3f) + new Vector3(0f, 0.04f, 0f); shot.LookAt(who.Head);
                shot.Place(who.Head, Seat(shot, who, gaze), size == Size.Close ? 0.26f : 0.33f, s.Aspect);
            }
            c.Shot = shot;
            Score(s, ref c, who, other, hasBefore, before, beat);
            return c;
        }

        /// <summary> Less than 1 when somebody is near the line from the camera to a point, nearer than the point </summary>
        static float Clear(Vector3 eye, Vector3 point, Actor other)
        {
            var d = point - eye; float worst = 1f;
            for (int i = 0; i < 2; i++)
            {
                var p = (i == 0 ? other.Chest : other.Head) - eye; float along = Mathf.Clamp01(Vector3.Dot(p, d) / d.sqrMagnitude);
                if (along < 0.92f) worst = Mathf.Min(worst, Mathf.Clamp01(((p - d * along).magnitude - 0.25f) / 0.3f));
            }
            return worst;
        }

        /// <summary> A third across, on the side that leaves the room in front of the eyes </summary>
        static float Seat(Shot shot, Actor who, Vector3 gaze) => Vector3.Dot(gaze, shot.Right) >= 0f ? -0.33f : 0.33f;

        void Score(Scene s, ref Candidate c, Actor who, Actor other, bool hasBefore, Candidate before, in Beat beat)
        {
            var shot = c.Shot;
            c.Crosses = SideOf(shot.At) != SideNow;
            c.Blocked = s.Stage.Inside(shot.At, 0.15f) || !s.Stage.Sees(shot.At, who.Head);
            // whoever stands about must not stand in the way
            float clear = Clear(shot.At, who.Head, s.Hero) * Clear(shot.At, who.Chest, s.Hero);
            c.Seen = clear * ((s.Stage.Sees(shot.At, who.Head) ? 0.4f : 0f) + (s.Stage.Sees(shot.At, who.Chest) ? 0.2f : 0f) + (s.Stage.Sees(shot.At, other.Head) ? 0.4f : 0f));
            var head = shot.See(who.Head, s.Aspect); var crown = shot.See(who.Head + new Vector3(0f, 0.3f, 0f), s.Aspect);
            // eyes on a third line, across and up
            c.Thirds = c.Size == Size.Two ? 1f - Mathf.Clamp01(Mathf.Abs(Mathf.Abs(head.x) - 0.33f) * 2f) : 1f - Mathf.Clamp01((Mathf.Abs(Mathf.Abs(head.x) - 0.33f) + Mathf.Abs(head.y - 0.3f)) * 2.5f);
            c.Head = 1f - Mathf.Clamp01(Mathf.Max(0f, Mathf.Abs((1f - crown.y) - 0.3f) - 0.15f) * 3f);
            var eyes = shot.See(who.Head + Mathq.Ahead(who.Yaw, 0f) * 0.5f, s.Aspect);
            float front = eyes.x >= head.x ? 1f - head.x : 1f + head.x; c.Look = Mathf.Clamp01((front - 0.7f) * 2f);
            // thirty degrees or another size, or the cut looks like a slip
            bool same = hasBefore && before.Size == c.Size && before.Of == c.Of && Vector3.Angle(shot.Forward, before.Shot.Forward) < 30f;
            c.Fresh = same ? 0f : 1f;
            c.Fits = (c.Size == beat.Size ? 1f : 0f) + (c.Size == Size.Two || c.Of == beat.Speaker ? 0.6f : 0f);
            float wide = s.Stage.Cast(who.Head, (shot.At - who.Head).normalized, (shot.At - who.Head).magnitude, 0.1f) / (shot.At - who.Head).magnitude;
            c.Total = c.Seen * 3f + c.Thirds * 1.5f + c.Head + c.Look + c.Fresh + c.Fits * 2.5f + wide - (c.Crosses ? 20f : 0f) - (c.Blocked ? 10f : 0f);
        }
    }
}
