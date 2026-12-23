// Miguel Rodríguez Gallego
using UnityEngine;

namespace Gameplay.Parkour
{
    /// <summary> What hangs and swings after the body: the two tails of the scarf and the satchel </summary>
    public sealed class Threads
    {
        public const int Points = 6; const float Part = 0.064f;
        /// <summary> How far over the neck a tail may ever rise, and half its width at the knot and at the end </summary>
        public const float Wide = 0.046f, End = 0.034f;
        public readonly Vector3[][] Tails = { new Vector3[Points], new Vector3[Points] }; readonly Vector3[][] old = { new Vector3[Points], new Vector3[Points] };
        public float Swing, SwingAcross; float speed, across, time; Vector3 last, lastSpeed; bool fresh = true;

        public void Step(Skeleton s, Rig rig, float dt)
        {
            time += dt;
            var chest = s.At[Bones.Chest]; var turn = s.Turn[Bones.Chest]; var back = turn * Vector3.back;
            var neck = s.At[Bones.Neck];
            if (fresh || (neck - last).sqrMagnitude > 1f)
            {
                fresh = false; lastSpeed = Vector3.zero; last = neck;
                for (int t = 0; t < 2; t++) for (int i = 0; i < Points; i++) Tails[t][i] = old[t][i] = neck + back * (0.07f + 0.01f * i) + Vector3.down * (Part * i);
            }
            // The satchel is a pendulum that the hips push about
            var move = (neck - last) / dt; var push = Q.Inv(s.Turn[Bones.Hips]) * ((move - lastSpeed) / dt); last = neck; lastSpeed = move; push = Vector3.ClampMagnitude(push, 30f);
            const float w = 2f * Mathf.PI * 2f;
            speed += (-w * w * Swing - 2f * 0.3f * w * speed - push.z * 120f) * dt; Swing = Mathf.Clamp(Swing + speed * dt, -22f, 22f);
            across += (-w * w * SwingAcross - 2f * 0.3f * w * across + push.x * 120f) * dt; SwingAcross = Mathf.Clamp(SwingAcross + across * dt, -12f, 16f);

            var headTurn = s.Turn[Bones.Head]; Vector3 head = s.At[Bones.Head] + headTurn * Vector3.up * 0.07f, hips = s.At[Bones.Hips];
            Vector3 fore = turn * Vector3.forward, right = turn * Vector3.right, face = headTurn * Vector3.forward; face.y = 0f; face = face.normalized;
            float top = head.y + 0.1f;
            // Where it would lie with nothing in its way: down, out behind the back, and further out the faster he goes
            var pace = Vector3.ClampMagnitude(move, 7f) / 7f;
            var trail = Vector3.down * 0.9f - fore * (0.45f + 0.5f * pace.magnitude) - pace * 0.55f;
            for (int t = 0; t < 2; t++)
            {
                var p = Tails[t]; var was = old[t]; float side = t == 0 ? -0.05f : 0.045f;
                var flutter = right * Mathf.Sin(time * 7.3f + t * 2.6f) + Vector3.up * (0.7f * Mathf.Sin(time * 9.1f + t * 1.3f));
                p[0] = was[0] = neck + turn * new Vector3(side, -0.02f, -0.1f);
                for (int i = 1; i < Points; i++)
                {
                    var v = (p[i] - was[i]) * 0.9f; was[i] = p[i];
                    p[i] += v + (Vector3.down * 14f + flutter * ((0.6f + 3f * pace.magnitude) * i / Points)) * (dt * dt);
                }
                var rest = (trail + right * (side * 2f)).normalized;
                for (int pass = 0; pass < 3; pass++)
                    for (int i = 1; i < Points; i++)
                    {
                        // Stiff cloth: each piece leans back towards its place and towards the line of the one before
                        var line = i > 1 ? (p[i - 1] - p[i - 2]).normalized : rest;
                        var d = Vector3.Lerp((p[i] - p[i - 1]).normalized, (rest + line).normalized, 0.09f).normalized;
                        // It never points up, nor forward past the shoulders
                        float ahead = Vector3.Dot(d, fore); if (ahead > 0f) d -= fore * ahead;
                        if (d.y > 0.1f) d.y = 0.1f;
                        p[i] = p[i - 1] + d.normalized * Part;
                        Ball(ref p[i], head, 0.125f); Ball(ref p[i], neck + turn * new Vector3(0f, -0.07f, -0.11f), 0.1f);
                        Capsule(ref p[i], hips, neck, 0.155f);
                        for (int arm = 0; arm < 2; arm++)
                        {
                            int bone = arm == 0 ? Bones.ArmR : Bones.ArmL;
                            Capsule(ref p[i], s.At[bone], s.At[bone + 1], 0.065f); Capsule(ref p[i], s.At[bone + 1], s.At[bone + 2], 0.05f);
                        }
                        // Out of the face, and no higher than the top of the head
                        float front = Vector3.Dot(p[i] - head, face); if (front > 0f && (p[i] - head).sqrMagnitude < 0.09f) p[i] -= face * front;
                        if (p[i].y > top) p[i].y = top;
                    }
            }
        }

        static void Capsule(ref Vector3 p, Vector3 a, Vector3 b, float r)
        {
            var d = b - a; float k = Mathf.Clamp01(Vector3.Dot(p - a, d) / Mathf.Max(d.sqrMagnitude, 1e-6f)); Ball(ref p, a + d * k, r);
        }

        static void Ball(ref Vector3 p, Vector3 c, float r) { var d = p - c; float l = d.magnitude; if (l < r && l > 1e-4f) p = c + d * (r / l); }
    }
}
