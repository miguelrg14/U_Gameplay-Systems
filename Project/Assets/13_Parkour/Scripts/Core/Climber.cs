// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Parkour
{
    /// <summary> What a player, or the pilot, does in one step </summary>
    public struct Pad { public Vector2 Stick; public float Yaw, Pitch; public bool Jump, JumpHeld, Low, Walk; }
    public enum State { Ground, Slide, Vault, Mantle, Crouch, Air, Catch, Hang, Shimmy, Corner, Climb, Rope, Land, Roll, Fall }
    public enum Cue { Step, Jump, Catch, Land, Roll, Slide, Vault, Mantle, Climb, Grab, Release, Drop, Fall, Respawn, Checkpoint, Bell }

    /// <summary> A hold in the hands: a point of a ledge </summary>
    public sealed class Grip
    {
        public Ledge Ledge; public float U;
        public Vector3 Point => Ledge.At(U); public Vector3 Normal => Ledge.Normal; public Stone Stone => Ledge.Near(U).Stone; public bool Stand => Ledge.Near(U).Stand;
        public Vector3 Feet => LedgeFinder.Hang(Point, Normal);
    }

    /// <summary> Where Space would take the body now; what the free arm shows </summary>
    public sealed class Target
    {
        public Way Way; public Node Node; public Vector3 Point, Feet; public Arc Arc; public float Help, Score;
    }

    /// <summary> The body as a machine of states. It moves by a Pad and nothing else </summary>
    public sealed class Climber
    {
        public readonly Place Place; public readonly Graph Graph; public World World => Place.World;
        public Vector3 Feet, Speed; public float Yaw, Time, Length; public State State; public Grip Hold; public Target Aim, Goal; public Arc Arc; public event Action<Cue> Said;
        public int Checkpoint, Falls; public bool Rang; public float Clock; public Rope Rope;
        public bool Buffered = true; public float Forgiven = 0.18f, Coyote = 0.12f;
        public const float RunSpeed = 6.4f, WalkSpeed = 2.2f, ShimmySpeed = 0.95f, Dt = 1f / 120f;

        /// <summary> For the body that is drawn: how far a flight is, how hard the last catch or landing was, and the other grips of a move </summary>
        public float Flight => State == State.Air && Goal != null && Arc.Time > 0f ? Mathf.Clamp01(1f - left / Arc.Time) : 0f;
        public float Impact { get; private set; }
        public Grip Next => next;
        public float Top => turnTo;
        public Vector3 MoveFrom => from; public Vector3 MoveTo => to;

        float wanted, coyote, pushUp, apex, left, stepped, again, turnFrom, turnTo; Vector3 at, vel, from, to; Grip next; Ledge dropped; float droppedFor; int tick;
        readonly List<Node> near = new List<Node>(); readonly List<Target> options = new List<Target>();

        public Climber(Place place, Graph graph) { Place = place; Graph = graph; Respawn(0); Falls = 0; }

        static readonly Vector3 Up = Vector3.up;
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        public static Vector3 Facing(float yaw) => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));
        public static float YawOf(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        public static Vector3 Look(float yaw, float pitch) { var f = Facing(yaw); float p = pitch * Mathf.Deg2Rad; return f * Mathf.Cos(p) + Up * -Mathf.Sin(p); }
        public static Vector3 Wish(Pad pad) { var f = Facing(pad.Yaw); var v = f * pad.Stick.y + Vector3.Cross(Up, f) * pad.Stick.x; return Vector3.ClampMagnitude(v, 1f); }

        /// <summary> The stick read against a wall: x along it (to the right of who faces it), y up, z away from it </summary>
        public static Vector3 OnWall(Pad pad, Vector3 n)
        {
            var right = Vector3.Cross(Up, -n); var wish = Wish(pad); float along = Vector3.Dot(wish, right), away = Vector3.Dot(wish, n);
            if (Vector3.Dot(Facing(pad.Yaw), -n) > 0.2f) return new Vector3(along, pad.Stick.y, 0f);
            return away > 0.35f ? new Vector3(along, 0f, away) : new Vector3(along, -away, 0f);
        }

        void Say(Cue c) => Said?.Invoke(c);
        void Enter(State s, float length = 0f) { State = s; Time = 0f; Length = length; }
        public bool Hanging => Hold != null && (State == State.Hang || State == State.Shimmy || State == State.Catch);
        public bool Stable => State == State.Ground || State == State.Hang || State == State.Shimmy || State == State.Land || State == State.Roll || State == State.Catch;
        public Vector3 Hands => Feet + Up * LedgeFinder.Down + Facing(Yaw) * LedgeFinder.Out;

        public void Respawn(int check)
        {
            var c = Place.Checks[check]; World.Restore(); foreach (var r in Place.Ropes) r.Still();
            Feet = c.Feet; Speed = Vector3.zero; Hold = null; Aim = Goal = null; Rope = null; wanted = coyote = 0f; apex = Feet.y; next = null;
            if (c.Hang) { Hold = FindGrip(c.Feet - c.Normal * LedgeFinder.Out + Up * LedgeFinder.Down, 1f); }
            if (Hold != null) { Feet = Hold.Feet; Yaw = YawOf(-Hold.Normal); Enter(State.Hang); } else { Yaw = 90f; Enter(State.Ground); }
        }

        /// <summary> The ledge point closest to a place, within reach </summary>
        Grip FindGrip(Vector3 p, float reach)
        {
            Grip best = null; float d = reach;
            Graph.Around(p, reach + 0.8f, near);
            foreach (var node in near)
            {
                var l = node.Ledge; if (l == null || node.Gone || l == dropped) continue;
                float u = l.Of(p), far = (l.At(u) - p).magnitude; if (far >= d) continue;
                d = far; best = new Grip { Ledge = l, U = Mathf.Clamp(u, Mathf.Min(0.2f, l.Length * 0.5f), l.Length - Mathf.Min(0.2f, l.Length * 0.5f)) };
            }
            return best;
        }

        public void Step(Pad pad, float dt)
        {
            World.Step(dt); Clock += dt; Time += dt; tick++;
            foreach (var r in Place.Ropes) if (r != Rope) r.Step(dt, false);
            wanted = pad.Jump ? (Buffered ? Forgiven : 1e-4f) : wanted - dt; again -= dt; droppedFor -= dt; if (droppedFor <= 0f) dropped = null;
            pushUp = pad.Stick.y > 0.7f || pad.JumpHeld ? pushUp + dt : 0f;
            switch (State)
            {
                case State.Ground: case State.Land: case State.Roll: Ground(pad, dt); break;
                case State.Slide: Sliding(pad, dt); break;
                case State.Vault: case State.Mantle: Over(dt); break;
                case State.Crouch: Crouching(pad, dt); break;
                case State.Air: Air(pad, dt); break;
                case State.Catch: case State.Hang: case State.Shimmy: OnHold(pad, dt); break;
                case State.Corner: Turning(); break;
                case State.Climb: Climbing(); break;
                case State.Rope: OnRope(pad, dt); break;
                case State.Fall: if (Time >= 0.35f) { Falls++; Respawn(Checkpoint); Say(Cue.Respawn); } break;
            }
            if (Feet.y < Place.Sea && State != State.Fall) Lost();
            Progress();
        }

        void Lost() { Enter(State.Fall); Hold = null; Aim = Goal = null; Rope = null; Say(Cue.Fall); }

        void Progress()
        {
            if (State != State.Ground && State != State.Hang && State != State.Land && State != State.Roll && State != State.Catch) return;
            for (int i = Place.Checks.Count - 1; i > Checkpoint; i--)
            {
                var c = Place.Checks[i]; var d = c.Feet - Feet;
                if (c.Hang ? Hold != null && d.magnitude < 1.5f : Hold == null && Flat(d).magnitude < Mathf.Max(c.Wide, 1.8f) && Mathf.Abs(d.y) < 0.3f) { Checkpoint = i; Say(Cue.Checkpoint); break; }
            }
        }

        // ───────────────────────────── On the floor ─────────────────────────────

        void Ground(Pad pad, float dt)
        {
            bool low = State == State.Land || State == State.Roll; var wish = Wish(pad); float top = pad.Walk ? WalkSpeed : RunSpeed;
            var want = wish * top; var flat = Flat(Speed);
            if (State == State.Roll) flat = Vector3.MoveTowards(flat, Facing(Yaw) * flat.magnitude, 20f * dt);
            else flat = Vector3.MoveTowards(flat, want * (State == State.Land ? 0.6f : 1f), (want.sqrMagnitude > flat.sqrMagnitude * 0.9f ? 28f : 36f) * dt);
            var before = Feet; var moved = Feet + flat * dt;
            // Edges are not walked off while the body still recovers
            if (low && !World.Floor(moved + flat.normalized * 0.35f, 0.15f, 0.36f, 0.3f, out _, out _)) { moved = Feet; flat = Vector3.zero; }
            Feet = World.Push(moved, 0.3f, out var normal);
            if (normal != Vector3.zero) flat -= normal * Mathf.Min(0f, Vector3.Dot(flat, normal));
            Speed = flat;
            if (World.Floor(Feet, 0.15f, 0.36f, 0.3f, out float y, out var ground)) { Feet.y = y; apex = y; World.Touch(ground); coyote = Coyote; }
            else
            {
                Enter(State.Air); Goal = null; apex = Feet.y; return;
            }
            if (flat.magnitude > 0.3f && State != State.Roll) Turn(YawOf(flat), (flat.magnitude > 3f ? 540f : 900f) * dt);
            stepped += Flat(Feet - before).magnitude; if (stepped > 1.25f) { stepped = 0f; Say(Cue.Step); }
            if (low && Time >= Length) Enter(State.Ground);

            Choose(pad);
            if (wanted > 0f && (!low || Time > Length * 0.2f) && !EdgeAhead(flat, dt))
            {
                if (Place.HasBell && !Rang && Flat(Place.Bell - Feet).magnitude < 1.4f && Mathf.Abs(Place.Bell.y - Feet.y) < 0.5f) { wanted = 0f; Rang = true; Say(Cue.Bell); return; }
                wanted = 0f; Go(flat);
            }
            else if (pad.Low && (Speed.magnitude > 2f || LowWay())) { var v = Speed.magnitude > 0.5f ? Flat(Speed) : Facing(Yaw); Speed = v.normalized * Mathf.Max(v.magnitude, 4.5f); Yaw = YawOf(v); Enter(State.Slide, 0.8f); Say(Cue.Slide); }
        }

        /// <summary> A press a little early, with nothing in reach yet: kept until the edge </summary>
        bool EdgeAhead(Vector3 flat, float dt)
        {
            if (!Buffered || Aim != null || flat.magnitude < 3f || wanted <= dt * 2f) return false;
            return !World.Floor(Feet + flat * wanted, 0.1f, 0.36f, 0.36f, out _, out _) && World.Floor(Feet + flat * (dt * 2f), 0.15f, 0.36f, 0.36f, out _, out _);
        }

        /// <summary> A way ahead that only a low body goes through </summary>
        bool LowWay() { var ahead = Feet + Facing(Yaw) * 0.7f; return (World.Push(ahead, 0.25f, out _) - ahead).sqrMagnitude > 1e-6f && (World.Push(ahead, 0.25f, out _, 0.36f, 0.9f) - ahead).sqrMagnitude < 1e-6f; }

        void Turn(float yaw, float most) => Yaw = Mathf.MoveTowardsAngle(Yaw, yaw, most);

        void Go(Vector3 flat)
        {
            if (Aim == null) { Speed = flat + Up * 5.6f; Goal = null; apex = Feet.y; Enter(State.Air); Say(Cue.Jump); return; }
            Goal = Aim;
            if (Aim.Way == Way.Vault || Aim.Way == Way.Mantle)
            {
                from = Feet; to = Aim.Feet; turnTo = Aim.Help; Yaw = YawOf(to - from); Enter(Aim.Way == Way.Vault ? State.Vault : State.Mantle, Aim.Way == Way.Vault ? 0.62f : 0.92f); Say(Aim.Way == Way.Vault ? Cue.Vault : Cue.Mantle); return;
            }
            Enter(State.Crouch, 0.08f);
        }

        /// <summary> Something in front that the body goes over: a low wall it vaults or a step it mantles </summary>
        Target Obstacle(Vector3 dir)
        {
            float speed = Flat(Speed).magnitude, far = speed > 3f ? 1.5f : 0.8f;
            if (!World.Ray(Feet + Up * 0.45f, dir, far, out var hit) || Vector3.Dot(hit.Normal, dir) > -0.7f) return null;
            var inside = hit.Point + dir * 0.06f;
            if (!World.Floor(new Vector3(inside.x, Feet.y, inside.z), 0.01f, 2.25f, -0.36f, out float top, out _)) return null;
            float h = top - Feet.y; if (h > 2.2f) return null;
            if (h <= 1.1f && h > 0.55f && speed > 3f)
                for (float thick = 0.1f; thick <= 0.7f; thick += 0.1f)
                {
                    var past = new Vector3(hit.Point.x, Feet.y, hit.Point.z) + dir * (thick + 0.45f);
                    if (World.Floor(hit.Point + dir * (thick + 0.05f) + Up * (h - 0.45f), 0.01f, 0.2f, 0.2f, out _, out _)) continue;
                    if (World.Floor(past, 0.15f, 0.36f, 0.36f, out float y, out _) && !World.BodyHits(new Vector3(past.x, y + 0.05f, past.z)))
                        return new Target { Way = Way.Vault, Feet = new Vector3(past.x, y, past.z), Point = new Vector3(hit.Point.x, top, hit.Point.z), Help = top };
                    break;
                }
            var on = new Vector3(hit.Point.x, top, hit.Point.z) + dir * 0.45f;
            if (World.BodyHits(on + Up * 0.05f) || !World.Floor(on, 0.15f, 0.1f, 0.1f, out _, out _)) return null;
            return new Target { Way = Way.Mantle, Feet = on, Point = new Vector3(hit.Point.x, top, hit.Point.z), Help = top };
        }

        // ───────────────────────────── What Space would do ─────────────────────────────

        void Choose(Pad pad)
        {
            var last = Aim; Aim = null; var wish = Wish(pad); bool stick = wish.magnitude > 0.2f; var w = stick ? wish.normalized : Facing(Yaw);
            var ob = Obstacle(w); if (ob != null) { Aim = ob; return; }
            var cam = Look(pad.Yaw, pad.Pitch); options.Clear();
            Graph.Around(Feet, 1.5f, near);
            foreach (var node in near)
            {
                if (!node.Floor || node.Gone || Mathf.Abs(node.Feet.y - Feet.y) > 0.5f) continue;
                foreach (var e in Graph.From[node.Id])
                {
                    if (e.Way != Way.Jump && e.Way != Way.JumpUp && e.Way != Way.Grab && e.Way != Way.Rope) continue;
                    var t = Graph.Nodes[e.To]; if (t.Gone) continue;
                    var d = t.Feet - Feet; var dir = Flat(t.Ledge != null ? t.Grip - Feet : d); if (dir.magnitude < 0.6f) dir = -t.Normal; dir.Normalize();
                    float along = Vector3.Dot(dir, w); if (along < (stick ? 0.35f : 0.8f) || !stick && t.Ledge == null) continue;
                    float score = 2.2f * (1f - along) + 0.6f * (1f - Vector3.Dot(d.normalized, cam)) + 0.1f * d.magnitude - (last != null && last.Node == t ? 0.35f : 0f);
                    options.Add(new Target { Way = e.Way, Node = t, Feet = t.Rope != null ? t.Rope.Meet(Feet) : t.Feet, Point = t.Grip, Score = score });
                }
            }
            var limits = Flat(Speed).magnitude > 2f ? Limits.Run : Limits.Stand;
            Aim = First(o => Jump.Solve(World, Feet, o.Feet, limits, null));
        }

        /// <summary> Best option by score whose flight is clear from where the body is right now </summary>
        Target First(Func<Target, Arc> solve)
        {
            options.Sort((a, b) => a.Score.CompareTo(b.Score)); Node last = null; int tried = 0;
            foreach (var o in options)
            {
                if (o.Node == last) continue; last = o.Node; if (tried++ == 6) break;
                if (o.Way == Way.Climb) return o;
                o.Arc = solve(o); if (o.Arc.Good) return o;
            }
            return null;
        }

        void ChooseHanging(Pad pad)
        {
            var last = Aim; Aim = null; var n = Hold.Normal; var right = Vector3.Cross(Up, -n); var stick = OnWall(pad, n); bool moved = stick.magnitude > 0.2f; var w = moved ? stick.normalized : Vector3.up;
            var cam = Look(pad.Yaw, pad.Pitch); options.Clear(); var point = Hold.Point;
            if (Hold.Stand && !World.BodyHits(point - n * 0.45f + Up * 0.05f))
            {
                var on = point - n * 0.45f; var dir = (on + Up - Feet).normalized; float along = Vector3.Dot(Vector3.up, w);
                if (along > 0.35f) options.Add(new Target { Way = Way.Climb, Feet = on, Point = point, Score = 2.2f * (1f - along) + 0.6f * (1f - Vector3.Dot(dir, cam)) + 0.4f });
            }
            Graph.Around(Feet, 0.7f, near);
            foreach (var node in near)
            {
                if (node.Ledge != Hold.Ledge || Mathf.Abs(Hold.Ledge.Of(node.Grip) - Hold.U) > 0.6f) continue;
                foreach (var e in Graph.From[node.Id])
                {
                    if (e.Way != Way.LeapUp && e.Way != Way.LeapSide && e.Way != Way.LeapBack && e.Way != Way.DropTo) continue;
                    var t = Graph.Nodes[e.To]; if (t.Gone) continue; var d = t.Grip - point;
                    var dir = e.Way == Way.LeapBack ? new Vector3(Vector3.Dot(d, right), 0f, Vector3.Dot(d, n)).normalized : new Vector3(Vector3.Dot(d, right), d.y, 0f).normalized;
                    float along = Vector3.Dot(dir, w);
                    if (!moved) { if (dir.y < 0.7f) continue; } else if (along < 0.35f) continue;
                    float score = 2.2f * (1f - along) + 0.6f * (1f - Vector3.Dot(d.normalized, cam)) + 0.1f * d.magnitude - (last != null && last.Node == t ? 0.35f : 0f);
                    options.Add(new Target { Way = e.Way, Node = t, Feet = t.Feet, Point = t.Grip, Score = score });
                }
            }
            Aim = First(o => o.Way == Way.DropTo ? Jump.Drop(World, Feet, o.Feet, n)
                : Jump.Solve(World, Feet, o.Feet, o.Way == Way.LeapUp ? Limits.LeapUp : o.Way == Way.LeapBack ? Limits.LeapBack : Limits.LeapSide, n));
        }

        // ───────────────────────────── Moves ─────────────────────────────

        void Crouching(Pad pad, float dt)
        {
            if (Hold == null)
            {
                Feet = World.Push(Feet + Flat(Speed) * dt, 0.3f, out _);
                if (World.Floor(Feet, 0.15f, 0.36f, 0.3f, out float y, out var g)) { Feet.y = y; World.Touch(g); }
                Turn(YawOf(Goal.Feet - Feet), 900f * dt);
            }
            else if (Hold.Stone.Gone) { Loose(Vector3.zero); return; }
            if (Time < Length) return;
            Vector3 wall = Hold != null ? Hold.Normal : Vector3.zero;
            var limits = Goal.Way == Way.LeapUp ? Limits.LeapUp : Goal.Way == Way.LeapBack ? Limits.LeapBack : Goal.Way == Way.LeapSide ? Limits.LeapSide : Limits.Run;
            var arc = Goal.Way == Way.DropTo ? Jump.Drop(World, Feet, Goal.Feet, wall) : Jump.Solve(World, Feet, Goal.Feet, limits, Hold != null ? wall : (Vector3?)null);
            if (!arc.Good) arc = new Arc { From = Feet, Time = Goal.Arc.Time, Speed = Jump.Steer(Feet, Goal.Feet, Goal.Arc.Time), Wall = Goal.Arc.Wall };
            turnFrom = Yaw; turnTo = Goal.Node != null && Goal.Node.Ledge != null ? YawOf(-Goal.Node.Normal) : YawOf(Flat(Goal.Feet - Feet));
            Fly(arc); Say(Cue.Jump);
        }

        void Fly(Arc arc) { Arc = arc; at = Feet; vel = arc.Speed; left = arc.Time; Hold = null; apex = Feet.y; Speed = vel; Enter(State.Air, arc.Time); }

        void Loose(Vector3 speed) { if (Hold != null) { dropped = Hold.Ledge; droppedFor = 0.4f; } Hold = null; Goal = null; Speed = speed; apex = Feet.y; Enter(State.Air); }

        void Air(Pad pad, float dt)
        {
            apex = Mathf.Max(apex, Feet.y);
            if (Goal != null && Goal.Node != null && Goal.Node.Gone) { Goal = null; }
            if (Goal != null)
            {
                Jump.Fly(ref at, ref vel, ref left, Goal.Feet, dt);
                Feet = at + Arc.Out(Arc.Time - left); Speed = vel;
                float t = 1f - left / Arc.Time; Yaw = Mathf.LerpAngle(turnFrom, turnTo, Goal.Way == Way.LeapBack ? Ease(t / 0.6f) : Ease(t * 1.5f));
                if (left <= 0f) Arrive(pad);
                return;
            }
            // A free flight
            coyote -= dt;
            var wish = Wish(pad); var flat = Vector3.MoveTowards(Flat(Speed), wish * Mathf.Max(Flat(Speed).magnitude, 2f), 6f * dt);
            if (wanted > 0f && coyote > 0f && Speed.y <= 0f) { wanted = coyote = 0f; Speed = flat; Choose(pad); Go(flat); return; }
            float vy = Speed.y - Jump.Gravity * dt; var p = Feet + flat * dt + Up * ((Speed.y + vy) * 0.5f * dt);
            var pushed = World.Push(p, 0.3f, out var normal); if (normal != Vector3.zero) flat -= normal * Mathf.Min(0f, Vector3.Dot(flat, normal));
            if (vy > 0f && World.Touches(pushed + Up * 1.55f, 0.2f)) { vy = 0f; pushed.y = Feet.y; }
            Speed = flat + Up * vy;
            if (vy <= 0f && World.Floor(pushed, 0.15f, Feet.y - pushed.y + 0.02f, 0.02f, out float y, out var ground)) { pushed.y = y; Feet = pushed; World.Touch(ground); Landing(Speed, -vy); return; }
            Feet = pushed; if (flat.magnitude > 1f) Turn(YawOf(flat), 360f * dt);
            if (apex - Feet.y > 8f) { Lost(); return; }
            if (vy < 2f) Catch(wish);
        }

        /// <summary> A hold or a rope that passes close to the hands is taken; a little farther if the stick points at it </summary>
        void Catch(Vector3 wish)
        {
            var hands = Feet + Up * 1.8f;
            foreach (var r in Place.Ropes)
                if (again <= 0f && Mathf.Abs(Vector3.Distance(hands, r.Pivot) - r.Length) < 0.7f && Flat(hands - r.Rest).magnitude < 0.6f) { TakeRope(r, hands); return; }
            var g = FindGrip(hands + Facing(Yaw) * 0.2f, 1f); if (g == null || !g.Ledge.Near(g.U).Free || g.Ledge.Near(g.U).Low <= LedgeFinder.High) return;
            var d = g.Point - hands; if (Vector3.Dot(Feet - g.Point, g.Normal) < 0f) return;
            float reach = wish.magnitude > 0.3f && Vector3.Dot(Flat(d).normalized - g.Normal, wish) > 0.3f ? 0.7f : 0.45f;
            if (d.magnitude > reach + 0.2f || Mathf.Abs(d.y) > reach) return;
            Take(g);
        }

        void Take(Grip g) { Hold = g; from = Feet; Goal = null; turnTo = 0f; Impact = Mathf.Max(0f, -Speed.y); Yaw = YawOf(-g.Normal); Speed = Vector3.zero; Enter(State.Catch, 0.48f); World.Touch(g.Stone); Say(Cue.Catch); }

        void TakeRope(Rope r, Vector3 hands) { Rope = r; r.Grab(hands, Speed); Goal = null; Hold = null; Yaw = YawOf(Flat(Speed)); Enter(State.Rope); Say(Cue.Grab); }

        /// <summary> Puts the body on a rope with some speed, for checks </summary>
        public void Hang(Rope r, Vector3 speed) { Speed = speed; TakeRope(r, r.Rest); }

        void Arrive(Pad pad)
        {
            var goal = Goal; var v = vel; Goal = null; Speed = v; var node = goal.Node;
            if (node != null && node.Rope != null) { TakeRope(node.Rope, goal.Feet + Up * Rope.Reach); return; }
            Feet = goal.Feet;
            if (node != null && node.Ledge != null) { var g = new Grip { Ledge = node.Ledge, U = node.Ledge.Of(node.Grip) }; Take(g); return; }
            if (World.Floor(Feet, 0.15f, 0.2f, 0.2f, out float y, out var ground)) { Feet.y = y; World.Touch(ground); Landing(v, -v.y); } else Loose(v);
        }

        void Landing(Vector3 v, float down)
        {
            Impact = Mathf.Max(0f, down); float fell = apex - Feet.y, flat = Flat(v).magnitude; apex = Feet.y; Aim = null;
            if (fell > 8f) { Lost(); return; }
            var dir = Flat(v).normalized; bool room = World.Floor(Feet + dir * 1.2f, 0.2f, 0.36f, 0.36f, out _, out _);
            if (room && (fell > 3f || flat > 5.5f && down > 6f)) { Speed = Flat(v) * 0.8f; Yaw = YawOf(dir); Enter(State.Roll, 0.72f); Say(Cue.Roll); }
            else { Speed = Flat(v) * (room ? 0.7f : 0.15f); Enter(State.Land, 0.3f); Say(Cue.Land); }
            coyote = Coyote;
        }

        void Over(float dt)
        {
            float t = Time / Length, top = turnTo; var p = Vector3.Lerp(from, to, t);
            if (State == State.Vault) p.y = Mathf.Lerp(from.y, to.y, t) + Mathf.Sin(Mathf.PI * t) * (top - from.y + 0.1f);
            else { float up = Ease(t / 0.65f), in_ = Ease((t - 0.5f) / 0.5f); p = Vector3.Lerp(from, to, in_ * 0.85f + up * 0.15f); p.y = Mathf.Lerp(from.y, to.y, up); }
            Speed = (p - Feet) / dt; Feet = p;
            if (t < 1f) return;
            Feet = to; apex = to.y; Speed = State == State.Vault ? Flat(to - from).normalized * 5f : Vector3.zero; Goal = null; Enter(State.Ground);
            if (World.Floor(Feet, 0.15f, 0.36f, 0.36f, out _, out var g)) World.Touch(g);
        }

        void Sliding(Pad pad, float dt)
        {
            var dir = Facing(Yaw); bool covered = World.BodyHits(Feet + Up * 0.05f, 0.25f) || World.BodyHits(Feet + Up * 0.05f + dir * 0.3f, 0.25f);
            float speed = Mathf.Max(Vector3.Dot(Speed, dir) - 5f * dt, covered ? 2.8f : 0f); Speed = dir * speed;
            Feet = World.Push(Feet + Speed * dt, 0.3f, out var normal, 0.36f, 0.9f);
            if (World.Floor(Feet, 0.15f, 0.36f, 0.3f, out float y, out var g)) { Feet.y = y; apex = y; World.Touch(g); } else { Loose(Speed); return; }
            wanted = 0f; Aim = null;
            if (!covered && (Time > Length || speed < 1f)) Enter(State.Ground);
        }

        void OnHold(Pad pad, float dt)
        {
            if (Hold.Stone.Gone) { Loose(Vector3.zero); return; }
            var n = Hold.Normal; World.Touch(Hold.Stone); apex = Feet.y;
            if (State == State.Catch)
            {
                Feet = Vector3.Lerp(from, Hold.Feet, Ease(Time / 0.1f));
                if (Time > Length) Enter(State.Hang);
                ChooseHanging(pad);
                if (Time < 0.1f || Time < 0.33f && wanted <= 0f) return;
            }
            else { Feet = Hold.Feet; ChooseHanging(pad); }
            Yaw = YawOf(-n);
            var stick = OnWall(pad, n);
            if (wanted > 0f)
            {
                wanted = 0f;
                if (Aim == null && Hold.Stand && !World.BodyHits(Hold.Point - n * 0.45f + Up * 0.05f)) Aim = new Target { Way = Way.Climb, Feet = Hold.Point - n * 0.45f, Point = Hold.Point };
                if (Aim == null) return;
                if (Aim.Way == Way.Climb) { StartClimb(); return; }
                Goal = Aim; Enter(State.Crouch, Aim.Way == Way.LeapUp ? 0.16f : Aim.Way == Way.LeapSide ? 0.18f : Aim.Way == Way.LeapBack ? 0.24f : 0.06f); return;
            }
            if (pushUp > 0.25f && (Aim == null || Aim.Way == Way.Climb) && Hold.Stand && !World.BodyHits(Hold.Point - n * 0.45f + Up * 0.05f) && (stick.y > 0.7f || pad.JumpHeld))
            { Aim = new Target { Way = Way.Climb, Feet = Hold.Point - n * 0.45f, Point = Hold.Point }; StartClimb(); return; }
            if (pad.Low)
            {
                var below = DropBelow(); Say(Cue.Drop);
                if (below != null) { Goal = below; Enter(State.Crouch, 0.06f); } else { Loose(Vector3.zero); }
                return;
            }
            if (Mathf.Abs(stick.x) > 0.35f && Mathf.Abs(stick.x) >= Mathf.Abs(stick.y)) Shimmy(Mathf.Sign(stick.x), dt);
            else if (State == State.Shimmy) Enter(State.Hang);
        }

        void StartClimb() { from = Feet; to = Aim.Feet; next = Hold; turnTo = Hold.Point.y; Goal = Aim; bool low = Hold.Ledge.Near(Hold.U).Low <= LedgeFinder.High; Enter(State.Climb, low ? 0.75f : 1.25f); Say(Cue.Climb); }

        Target DropBelow()
        {
            Target best = null; float d = 99f; Graph.Around(Feet, 0.8f, near);
            foreach (var node in near)
            {
                if (node.Ledge != Hold.Ledge) continue;
                foreach (var e in Graph.From[node.Id])
                {
                    var t = Graph.Nodes[e.To]; if (e.Way != Way.DropTo || t.Gone) continue;
                    var arc = Jump.Drop(World, Feet, t.Feet, Hold.Normal); float far = (t.Grip - Hold.Point).magnitude; if (arc.Good && far < d) { d = far; best = new Target { Way = Way.DropTo, Node = t, Feet = t.Feet, Point = t.Grip, Arc = arc }; }
                }
            }
            return best;
        }

        void Shimmy(float side, float dt)
        {
            var right = Vector3.Cross(Up, -Hold.Normal); var l = Hold.Ledge; float way = Vector3.Dot(l.Along, right) >= 0f ? side : -side, edge = Mathf.Min(0.2f, l.Length * 0.5f);
            float u = Mathf.Clamp(Hold.U + way * ShimmySpeed * dt, edge, l.Length - edge);
            if (Mathf.Abs(u - Hold.U) > 1e-5f && l.Near(u).Free) { Hold.U = u; Feet = Hold.Feet; if (State != State.Shimmy) Enter(State.Shimmy, 0.42f); return; }
            // At the end of the ledge: round the corner
            Graph.Around(Feet, 0.9f, near);
            foreach (var node in near)
            {
                if (node.Ledge != l || Mathf.Abs(l.Of(node.Grip) - Hold.U) > 0.4f) continue;
                foreach (var e in Graph.From[node.Id])
                {
                    var t = Graph.Nodes[e.To]; if (e.Way != Way.Corner || t.Gone || Vector3.Dot(t.Grip - Hold.Point, right) * side <= 0f) continue;
                    next = new Grip { Ledge = t.Ledge, U = t.Ledge.Of(t.Grip) }; from = Feet; Enter(State.Corner, 0.7f); return;
                }
            }
            if (State == State.Shimmy) Enter(State.Hang);
        }

        void Turning()
        {
            float t = Ease((Time - 0.08f) / 0.54f); Vector3 a = Hold.Normal, b = next.Normal;
            Feet = Vector3.Lerp(from, next.Feet, t) + (a + b) * (0.14f * Mathf.Sin(Mathf.PI * t)) * (Vector3.Dot(next.Feet - from, a) > 0f ? 0f : 1f);
            Yaw = Mathf.LerpAngle(YawOf(-a), YawOf(-b), t);
            if (Time >= Length) { Hold = next; next = null; Feet = Hold.Feet; World.Touch(Hold.Stone); Enter(State.Hang); }
        }

        void Climbing()
        {
            float t = Time / Length, up = Ease(Mathf.InverseLerp(0.05f, 0.65f, t)), in_ = Ease(Mathf.InverseLerp(0.65f, 0.95f, t));
            var p = new Vector3(from.x, Mathf.Lerp(from.y, turnTo, up), from.z); p += Flat(to - from) * in_; Feet = p; Speed = Vector3.zero;
            if (t < 1f) return;
            Feet = to; apex = to.y; Hold = null; next = null; Goal = null; Aim = null; Enter(State.Ground);
            if (World.Floor(Feet, 0.15f, 0.36f, 0.36f, out float y, out var g)) { Feet.y = y; World.Touch(g); }
        }

        // ───────────────────────────── The rope ─────────────────────────────

        void OnRope(Pad pad, float dt)
        {
            var wish = Wish(pad); Rope.Step(dt, wish.magnitude > 0.3f);
            Feet = Rope.Hands + Vector3.down * Rope.Reach; Speed = Rope.Speed; apex = Feet.y; if (Flat(Speed).magnitude > 1f) Turn(YawOf(Flat(Speed) * (Vector3.Dot(Speed, Facing(Yaw)) < 0f ? -1f : 1f)), 180f * dt);
            if (Time < 0.15f) return;
            if (wanted > 0f || tick % 4 == 0)
            {
                Aim = Rope.LetGo(World, Graph, Vector3.zero, out var node, out var arc, out float help) && help <= Rope.Help ? new Target { Way = Way.Rope, Node = node, Feet = node.Feet, Point = node.Grip, Arc = arc, Help = help } : null;
            }
            if (wanted <= 0f) return;
            wanted = 0f; var rope = Rope; Rope = null; rope.Held = false; again = 1f; Say(Cue.Release);
            if (Aim != null) { Goal = Aim; turnFrom = Yaw; turnTo = Aim.Node.Ledge != null ? YawOf(-Aim.Node.Normal) : YawOf(Flat(Aim.Feet - Feet)); Fly(Aim.Arc); }
            else Loose(rope.Speed);
        }
    }
}
