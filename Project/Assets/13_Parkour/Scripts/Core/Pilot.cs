// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Parkour
{
    /// <summary> Plays the level by itself: it plans on the graph and only ever makes a Pad </summary>
    public sealed class Pilot
    {
        public List<Edge> Plan; public int From, Step; public int Plans, Gives; public bool Trace; public string Log = "";
        float since, stuck, hang, ban; bool moved; State last; int goalCheck = -1;
        readonly List<Node> near = new List<Node>();

        public void Reset() { Plan = null; moved = true; goalCheck = -1; stuck = 0f; }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary> The node where the body is: on the floor one that can be walked to, on a hold the nearest of its ledge </summary>
        int Here(Climber c, Graph g)
        {
            int best = -1; float d = float.MaxValue;
            if (c.Hold != null)
            {
                g.Around(c.Feet, 1.2f, near);
                foreach (var n in near) if (n.Ledge == c.Hold.Ledge) { float e = (n.Grip - c.Hold.Point).sqrMagnitude; if (e < d) { d = e; best = n.Id; } }
                return best;
            }
            g.Around(c.Feet, 2.5f, near);
            foreach (var n in near)
            {
                if (!n.Floor || n.Gone || Mathf.Abs(n.Feet.y - c.Feet.y) > 0.5f) continue;
                float e = Flat(n.Feet - c.Feet).magnitude; if (e > 0.3f && !Graph.Walkable(c.World, c.Feet, n.Feet)) e += 10f;
                if (e < d) { d = e; best = n.Id; }
            }
            return best;
        }

        static bool IsGoal(Climber c, Node n, Checkpoint k) =>
            k.Hang ? n.Ledge != null && (n.Feet - k.Feet).magnitude < 1f : n.Floor && Flat(n.Feet - k.Feet).magnitude < Mathf.Max(k.Wide, 1.3f) && Mathf.Abs(n.Feet.y - k.Feet.y) < 0.2f;

        public Pad Drive(Climber c, Graph g, World w, float dt)
        {
            var pad = new Pad { Yaw = c.Yaw, Pitch = 10f }; var place = c.Place;
            if (c.State != last) { if (c.State == State.Air || c.State == State.Corner || c.State == State.Climb || c.State == State.Mantle || c.State == State.Vault || c.State == State.Rope) moved = true; if (c.State == State.Hang) hang = 0f; last = c.State; }
            since += dt; ban += dt; if (ban > 20f) { g.Banned.Clear(); ban = 0f; }
            if (c.State == State.Rope)
            {
                var d = Flat(c.Rope.Speed); if (d.magnitude < 0.3f) d = Vector3.right; pad.Yaw = Climber.YawOf(d); pad.Stick = Vector2.up;
                // Past the bottom and on the way up: the swing is seen, and the flight is longer
                var swing = c.Rope.Hands - c.Rope.Rest; bool rising = c.Rope.Speed.y > 0f && Vector3.Dot(Flat(swing), Flat(c.Rope.Speed)) > 0f && c.Rope.Angle > 26f;
                if (c.Aim != null && c.Aim.Help < 1.5f && (rising || c.Time > 6f)) pad.Jump = true;
                return pad;
            }
            if (!c.Stable || c.State == State.Catch && c.Time < 0.35f) return pad;
            hang += dt;

            if (place.HasBell && c.Checkpoint == place.Checks.Count - 1 && c.Hold == null)
            {
                var d = Flat(place.Bell - c.Feet); if (d.magnitude > 1f) Walk(ref pad, d); else if (!c.Rang) pad.Jump = since > 0.2f && c.State == State.Ground; if (pad.Jump) since = 0f; return pad;
            }
            if (!place.HasBell && c.Checkpoint == place.Checks.Count - 1) return pad;

            int check = c.Checkpoint + 1; if (check >= place.Checks.Count) return pad;
            bool bridge = c.Hold == null && c.State == State.Ground && Plan != null && c.Feet.y > -100f && OnSlab(c);
            stuck += dt;
            if (check != goalCheck || Plan == null || moved && !bridge || stuck > 3f)
            {
                if (stuck > 3f && Plan != null && Step < Plan.Count) { g.Ban(Step == 0 ? From : Plan[Step - 1].To, Plan[Step].To); Gives++; if (Trace) Log += $"ban {Plan[Step].Way} {g.Nodes[Plan[Step].To].Feet:F1} at {c.Feet:F1}; "; }
                int here = Here(c, g); if (here < 0) { Walk(ref pad, Climber.Facing(c.Yaw)); pad.Stick *= 0f; return pad; }
                var k = place.Checks[check]; Plan = g.Path(here, n => IsGoal(c, n, k)); From = here; Step = 0; goalCheck = check; moved = false; stuck = 0f; Plans++;
                if (Plan == null) { g.Banned.Clear(); return pad; }
            }
            // Edges already done
            while (Step < Plan.Count)
            {
                var t = g.Nodes[Plan[Step].To];
                bool there = t.Floor ? c.Hold == null && Flat(t.Feet - c.Feet).magnitude < (Plan[Step].Way == Way.Walk || Plan[Step].Way == Way.Slide ? 0.5f : 0.3f) && Mathf.Abs(t.Feet.y - c.Feet.y) < 0.4f
                    : t.Ledge != null && c.Hold != null && c.Hold.Ledge == t.Ledge && Mathf.Abs(t.Ledge.Of(t.Grip) - c.Hold.U) < 0.12f;
                if (!there) break; Step++; stuck = 0f; hang = 0.1f;
            }
            if (Step >= Plan.Count)
            {
                // Arrived at the node; a few steps more to count the checkpoint
                var k = place.Checks[check]; if (c.Hold == null) { var d = Flat(k.Feet - c.Feet); if (d.magnitude > 0.2f) Walk(ref pad, d); } else moved = true; return pad;
            }
            var edge = Plan[Step]; var target = g.Nodes[edge.To]; var source = g.Nodes[Step == 0 ? From : Plan[Step - 1].To];
            if (c.Hold == null) OnFloor(ref pad, c, g, edge, source, target); else OnHold(ref pad, c, edge, target);
            return pad;
        }

        static bool OnSlab(Climber c) => c.World.Floor(c.Feet, 0.1f, 0.1f, 0.1f, out _, out var s) && s.Role == Role.Slab;

        static void Walk(ref Pad pad, Vector3 d) { pad.Yaw = Climber.YawOf(d); pad.Stick = Vector2.up; }

        static bool Matches(Target aim, Node t)
        {
            if (aim == null) return false; if (aim.Node == t) return true;
            if (aim.Node == null) return false;
            if (t.Ledge != null) return aim.Node.Ledge == t.Ledge && (aim.Point - t.Grip).magnitude < 0.6f;
            return t.Floor ? aim.Node.Floor && (aim.Feet - t.Feet).magnitude < 1.1f : aim.Node == t;
        }

        void OnFloor(ref Pad pad, Climber c, Graph g, Edge edge, Node source, Node target)
        {
            if (c.State != State.Ground && c.State != State.Land && c.State != State.Roll) return;
            if (edge.Way == Way.Walk)
            {
                // Look ahead along the walk, as far as it is straight
                var to = target.Feet; int i = Step;
                while (i + 1 < Plan.Count && Plan[i + 1].Way == Way.Walk && Flat(to - c.Feet).magnitude < 1.4f && Graph.Walkable(c.World, c.Feet, g.Nodes[Plan[i + 1].To].Feet)) { i++; to = g.Nodes[Plan[i].To].Feet; Step = i; stuck = 0f; }
                Walk(ref pad, Flat(to - c.Feet)); return;
            }
            if (edge.Way == Way.Slide) { Walk(ref pad, Flat(target.Feet - c.Feet)); pad.Low = Flat(target.Feet - c.Feet).magnitude < 2.2f; return; }
            if (edge.Way == Way.Climb) { moved = true; return; }
            // Holds are aimed at by their edge, floors by the spot
            var point = target.Ledge != null ? target.Grip : target.Feet; var here = Flat(point - c.Feet);
            var dir = here.magnitude > 0.6f ? here : target.Ledge != null ? -Flat(target.Normal) : here;
            // First to the take-off, then on towards the target
            var back = Flat(source.Feet - c.Feet); bool away = back.magnitude > 0.8f && Vector3.Dot(back, here) > -0.2f * back.magnitude * here.magnitude;
            Walk(ref pad, away && c.Aim == null ? back : dir);
            pad.Pitch = -Mathf.Atan2(target.Feet.y - c.Feet.y, Mathf.Max(0.5f, here.magnitude)) * Mathf.Rad2Deg;
            var aim = c.Aim; if (aim == null) return;
            bool context = aim.Way == Way.Mantle || aim.Way == Way.Vault;
            bool press = context ? Vector3.Dot(Flat(aim.Feet - c.Feet).normalized, dir.normalized) > 0.8f && (edge.Way == Way.Reach || edge.Way == Way.Jump)
                : Matches(aim, target) && Flat(c.Feet - source.Feet).magnitude < 1.2f && (edge.Way == Way.Rope || c.Speed.magnitude > 2f || edge.Time < 0.8f);
            if (press && since > 0.15f) { pad.Jump = true; since = 0f; }
        }

        void OnHold(ref Pad pad, Climber c, Edge edge, Node target)
        {
            var n = c.Hold.Normal; var right = Vector3.Cross(Vector3.up, -n); var d = target.Grip - c.Hold.Point; pad.Yaw = Climber.YawOf(-n);
            float along = Vector3.Dot(d, right);
            switch (edge.Way)
            {
                case Way.Shimmy: pad.Stick = new Vector2(Mathf.Sign(along), 0f); return;
                case Way.Corner: pad.Stick = new Vector2(Mathf.Sign(along), 0f); return;
                case Way.Climb:
                    pad.Stick = Vector2.up; if (c.Aim != null && c.Aim.Way == Way.Climb && hang > 0.2f && since > 0.3f) { pad.Jump = true; since = 0f; }
                    return;
                case Way.Drop: if (since > 0.3f) { pad.Low = true; since = 0f; } return;
                case Way.LeapBack:
                    pad.Yaw = Climber.YawOf(n); var flat = new Vector2(-along, Mathf.Max(0.1f, Vector3.Dot(d, n))).normalized; pad.Stick = flat; break;
                case Way.DropTo:
                    pad.Stick = new Vector2(0f, -1f); if (hang > 0.25f && since > 0.3f) { pad.Low = true; since = 0f; }
                    return;
                default:
                    var s = new Vector2(along, d.y).normalized; if (Mathf.Abs(s.x) < 0.3f) s = Vector2.up; pad.Stick = s; break;
            }
            pad.Pitch = -Mathf.Atan2(d.y, Mathf.Max(0.5f, Flat(d).magnitude)) * Mathf.Rad2Deg;
            if (hang > 0.3f && since > 0.2f && Matches(c.Aim, target)) { pad.Jump = true; since = 0f; }
        }
    }
}
