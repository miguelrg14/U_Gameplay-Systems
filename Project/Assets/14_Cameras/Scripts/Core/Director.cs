// Miguel Rodríguez Gallego
using UnityEngine;

namespace Gameplay.Cameras
{
    /// <summary>
    ///     Picks the camera that is on, by zones and priority, and goes from one to the next by blending or cutting.
    ///     Blends keep the courier on the picture; shake, lens kicks and the dolly zoom go on top
    /// </summary>
    public sealed class Director
    {
        public readonly Scene Scene;
        public readonly Orbit Orbit = new Orbit(); public readonly Follow Follow = new Follow(); public readonly Group Group = new Group(); public readonly LockOn Lock = new LockOn();
        public readonly Rail Rail = new Rail(); public readonly FixedShots Fixed = new FixedShots(); public readonly FirstPerson First = new FirstPerson(); public readonly TopView Top = new TopView();
        public readonly SideView Side = new SideView(); public readonly Cinema Cinema = new Cinema(); public readonly Simple Simple = new Simple();
        public readonly Virtual[] All;

        /// <summary> A camera asked for by hand, or none </summary>
        public Cam? Forced;
        public Virtual Live { get; private set; }
        /// <summary> Before shake and lens effects, and as shown </summary>
        public Shot Clean, Shown;
        /// <summary> The picture changed by cutting on this step </summary>
        public bool Cut { get; private set; }
        public Shake Shake = new Shake { Strength = 1f };
        public float Letterbox { get; private set; }
        /// <summary> Why the last change was made, for the screen </summary>
        public string Why { get; private set; } = "";

        struct Layer { public Virtual Camera; public float T, Long, Turn, Orbit, Off; public bool Set; }
        readonly Layer[] layers = new Layer[6]; int count;
        float held, sprint, dolly = -1f, arm = 1f;
        public int Layers => count;
        public float BlendAt(int i) => layers[i].T; public Virtual CameraAt(int i) => layers[i].Camera;
        public const float DollyTime = 2.4f, Near = 0.12f;

        public Director(Scene scene)
        {
            Scene = scene;
            All = new Virtual[] { Orbit, Follow, Group, Lock, Rail, Fixed, First, Top, Side, Cinema, Simple };
        }

        public void Reset() { foreach (var c in All) c.Reset(); count = 0; Live = null; dolly = -1f; arm = 1f; Shake.Trauma = 0f; Letterbox = 0f; }

        /// <summary> Draws back while the lens closes, or the other way round: the courier keeps his size and the world swells </summary>
        public void Dolly() => dolly = 0f;

        Virtual Wanted()
        {
            if (Forced.HasValue) { Why = "asked for by hand"; return All[(int)Forced.Value]; }
            var p = Scene.Hero.Feet; int best = 0; Cam cam = Cam.Orbit;
            foreach (var z in Scene.Stage.Zones)
            {
                // the zone one is in holds on a little past its edge, so a camera does not flicker there
                bool current = Live != null && Live.Id == z.Cam;
                if (z.Holds(p, current ? 0.3f : 0f) && (z.Priority > best || z.Priority == best && current)) { best = z.Priority; cam = z.Cam; }
            }
            Why = best > 0 ? "the courier is in its zone" : "nothing else asks";
            return All[(int)cam];
        }

        public void Step(float dt, bool running = false)
        {
            Cut = false; held += dt;
            foreach (var c in All) { c.Live = c == Live; c.Used = false; for (int i = 0; i < count; i++) if (layers[i].Camera == c) c.Used = true; c.Step(Scene, dt); }
            var want = Wanted();
            if (Live == null) { Live = want; count = 1; layers[0] = new Layer { Camera = want, T = 1f }; Cut = true; held = 0f; }
            else if (want != Live && (held > 0.6f || Forced.HasValue || want.Id == Cam.Cine || Live.Id == Cam.Cine)) Change(want);
            else if (Live.Cut) { count = 1; layers[0] = new Layer { Camera = Live, T = 1f }; Cut = true; arm = 1f; }

            for (int i = 1; i < count; i++) layers[i].T = Mathf.Min(1f, layers[i].T + dt / layers[i].Long);
            for (int i = count - 1; i > 0; i--)
                if (layers[i].T >= 1f) { for (int k = i; k < count; k++) layers[k - i] = layers[k]; count -= i; break; }

            var shot = layers[0].Camera.Shot;
            for (int i = 1; i < count; i++) shot = Mix(shot, layers[i].Camera.Shot, Mathq.Ease(layers[i].T), ref layers[i]);
            shot = Clear(shot, dt);
            Clean = shot;

            // Lens: wider when running, and the dolly zoom
            sprint = Damp.To(sprint, running && (Live.Id == Cam.Orbit || Live.Id == Cam.Follow) ? 1f : 0f, 0.2f, dt);
            shot.Field += 8f * sprint;
            if (dolly >= 0f)
            {
                dolly += dt; float e = Mathf.Sin(Mathf.PI * Mathf.Clamp01(dolly / DollyTime)); e *= e;
                var point = Scene.Hero.Chest; float z = Vector3.Dot(point - shot.At, shot.Forward);
                if (z > 0.6f)
                {
                    float wide = shot.Field + 24f * e, near = z * Mathf.Tan(shot.Field * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(wide * 0.5f * Mathf.Deg2Rad);
                    // the courier stays put on the picture: the camera closes on him along the line to him
                    shot.At = point + (shot.At - point) * (near / z); shot.Field = wide;
                }
                if (dolly >= DollyTime) dolly = -1f;
            }
            Shake.Step(ref shot, dt);
            Letterbox = Mathf.MoveTowards(Letterbox, Live.Id == Cam.Cine ? 1f : 0f, dt * 1.6f);
            Shown = shot;
        }

        void Change(Virtual to)
        {
            var from = Clean; var next = new Layer { Camera = to, Long = 1f };
            to.Step(Scene, 0f);
            bool blend = to.Id != Cam.Cine && Live.Id != Cam.Cine && to.Id != Cam.Fixed && Live.Id != Cam.Fixed && count < layers.Length;
            if (blend)
            {
                // long enough for the turn it has to make
                var point = Scene.Hero.Chest;
                float turn = Mathf.Max(Mathf.Abs(Mathf.DeltaAngle(from.Yaw, to.Shot.Yaw)), Mathf.Abs(Mathf.DeltaAngle(Mathq.Yaw(from.At - point), Mathq.Yaw(to.Shot.At - point)))) + Mathf.Abs(to.Shot.Pitch - from.Pitch);
                next.Long = Mathf.Clamp(0.8f + turn / 80f + Vector3.Distance(from.At, to.Shot.At) * 0.07f, 0.9f, 3.2f);
                // a way through walls, or one that loses the courier, is no way: cut instead
                blend = Open(from, to.Shot, next);
                if (!blend)
                {
                    // the other way round the courier may be open
                    float around = Mathf.DeltaAngle(Mathq.Yaw(from.At - point), Mathq.Yaw(to.Shot.At - point));
                    var other = next; other.Set = true; other.Turn = Mathf.DeltaAngle(from.Yaw, to.Shot.Yaw); other.Orbit = around - Mathf.Sign(around) * 360f;
                    if (Mathf.Abs(other.Orbit) < 240f)
                    {
                        other.Long = Mathf.Min(3.2f, next.Long + 0.8f);
                        if (Open(from, to.Shot, other)) { next = other; blend = true; }
                    }
                }
            }
            if (blend) layers[count++] = next;
            else { count = 1; next.T = 1f; layers[0] = next; Cut = true; arm = 1f; }
            Live = to; held = 0f;
        }

        /// <summary> A way through walls, one that loses the courier or one that brushes past him, is no way </summary>
        bool Open(Shot from, Shot to, Layer probe)
        {
            var head = Scene.Hero.Head; float least = Mathf.Min(1.5f, 0.8f * Mathf.Min(Vector3.Distance(from.At, head), Vector3.Distance(to.At, head)));
            for (int i = 1; i < 8; i++)
            {
                var mid = Mix(from, to, i / 8f, ref probe);
                if (Scene.Stage.Inside(mid.At, Near) || !Scene.Stage.Sees(mid.At, head) || Vector3.Distance(mid.At, head) < least) return false;
            }
            return true;
        }

        /// <summary>
        ///     Between two shots. A fair blend goes round the courier, not through him, and moves him across the picture in a
        ///     straight line, so he is on it all the way. A plain one mixes places and angles
        /// </summary>
        public Shot Mix(Shot a, Shot b, float t, float aspect, Vector3 point, bool fair)
        {
            var layer = new Layer(); return Mix(a, b, t, aspect, point, fair, ref layer);
        }

        Shot Mix(Shot a, Shot b, float t, ref Layer layer) => Mix(a, b, t, Scene.Aspect, Scene.Hero.Chest, Scene.Ideas.FairBlends, ref layer);

        static Shot Mix(Shot a, Shot b, float t, float aspect, Vector3 point, bool fair, ref Layer layer)
        {
            if (t <= 0f) return a; if (t >= 1f) return b;
            var s = new Shot { Field = Mathf.Lerp(a.Field, b.Field, t) };
            // the way round chosen at the start is kept, or a turn of half a circle would flip on the way
            float yaw = Mathf.DeltaAngle(a.Yaw, b.Yaw); Vector3 da = a.At - point, db = b.At - point;
            float ya = Mathq.Yaw(da), around = Mathf.DeltaAngle(ya, Mathq.Yaw(db));
            if (layer.Set) { yaw = layer.Turn + Mathf.DeltaAngle(layer.Turn, yaw); around = layer.Orbit + Mathf.DeltaAngle(layer.Orbit, around); }
            layer.Turn = yaw; layer.Orbit = around; layer.Set = true;
            var pa = a.See(point, aspect); var pb = b.See(point, aspect);
            // fair only when the courier is properly in front of both: from inside his head there is nothing to keep
            float weight = fair ? Mathf.Clamp01((Mathf.Min(pa.z, pb.z) - 0.4f) / 0.8f) : 0f;
            var plain = Vector3.Lerp(a.At, b.At, t);
            float plainYaw = a.Yaw + yaw * t, plainPitch = Mathf.Lerp(a.Pitch, b.Pitch, t);
            if (weight <= 0f) { s.At = plain; s.Yaw = plainYaw; s.Pitch = plainPitch; return s; }
            float ra = new Vector2(da.x, da.z).magnitude, rb = new Vector2(db.x, db.z).magnitude;
            float turned = (ya + around * t) * Mathf.Deg2Rad, r = Mathf.Lerp(ra, rb, t);
            s.At = Vector3.Lerp(plain, point + new Vector3(Mathf.Sin(turned) * r, Mathf.Lerp(da.y, db.y, t), Mathf.Cos(turned) * r), weight);
            s.Place(point, Mathf.Lerp(pa.x, pb.x, t), Mathf.Lerp(pa.y, pb.y, t), aspect);
            // how far the fair look is from the plain one, followed round without ever wrapping
            layer.Off += Mathf.DeltaAngle(layer.Off, Mathf.DeltaAngle(plainYaw, s.Yaw)); s.Yaw = plainYaw + layer.Off * weight; s.Pitch = Mathf.Lerp(plainPitch, s.Pitch, weight);
            return s;
        }

        /// <summary> Walls between the courier and a shot half way from one camera to another pull it in, fast, and let go slowly </summary>
        Shot Clear(Shot shot, float dt)
        {
            var head = Scene.Hero.Head; var d = shot.At - head; float length = d.magnitude;
            float goal = 1f;
            if (count > 1 && length > 0.3f) goal = Scene.Stage.Cast(head, d / length, length, Near + 0.03f) / length;
            arm = Mathf.Min(1f, Damp.To(arm, goal, goal < arm ? 0.05f : 0.3f, dt));
            if (length > 0.3f && arm < 0.9999f) shot.At = head + d * arm;
            // and whatever happens, never inside one
            if (Scene.Stage.Inside(shot.At, Near))
            {
                var way = head - shot.At; 
                for (int i = 1; i <= 20; i++) { var p = shot.At + way * (i / 20f); if (!Scene.Stage.Inside(p, Near)) { shot.At = p; break; } }
            }
            return shot;
        }
    }
}
