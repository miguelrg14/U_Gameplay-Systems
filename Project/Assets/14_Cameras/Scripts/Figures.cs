// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Cameras
{
    /// <summary> Who a robot is: its paint, its build and what it wears on its head </summary>
    public sealed class Look
    {
        public Color Body, Trim, Metal, Eyes; public float Size = 1f, Wide = 1f; public int Kind;
        static Color C(int r, int g, int b) => ((Color)new Color32((byte)r, (byte)g, (byte)b, 255)).linear;
        static readonly Color Steel = C(84, 88, 104);
        public static Look Courier => new Look { Kind = 0, Body = C(44, 150, 156), Trim = C(240, 148, 52), Metal = Steel, Eyes = C(150, 245, 255) };
        public static Look Friend => new Look { Kind = 1, Body = C(238, 190, 72), Trim = C(232, 104, 76), Metal = Steel, Eyes = C(170, 255, 190), Size = 0.84f, Wide = 1.08f };
        public static Look Cook => new Look { Kind = 2, Body = C(230, 222, 204), Trim = C(196, 62, 52), Metal = Steel, Eyes = C(255, 216, 140), Size = 1.06f, Wide = 1.3f };
        public static Look Rival => new Look { Kind = 3, Body = C(56, 50, 70), Trim = C(186, 38, 46), Metal = C(118, 104, 96), Eyes = C(255, 172, 40), Size = 1.12f, Wide = 0.95f };
        public static Look Vendor => new Look { Kind = 4, Body = C(96, 150, 92), Trim = C(232, 190, 96), Metal = Steel, Eyes = C(255, 240, 200), Size = 0.96f, Wide = 1.12f };
    }

    /// <summary>
    ///     A robot put together from rounded parts and posed from where its feet and hands are: feet step to where the body is
    ///     going and stay put on the floor or the stair they land on, and knees and elbows follow
    /// </summary>
    public sealed class Figure : System.IDisposable
    {
        const int Hips = 0, Torso = 1, Head = 2, Eyes = 3, Upper = 4, Fore = 6, Thigh = 8, Shin = 10, Foot = 12, Parts = 14;
        const float Leg = 0.43f, Arm = 0.3f, HipHigh = 0.86f;
        readonly Transform[] bone = new Transform[Parts]; readonly List<Object> made = new List<Object>();
        public readonly Transform Root; readonly Look look; readonly Stage stage;
        readonly Vector3[] foot = new Vector3[2], from = new Vector3[2], to = new Vector3[2]; readonly float[] step = { 1f, 1f }, turn = new float[2];
        bool live; float hipY, clock, blink = 2f, gaze, lean; int last;

        static float Side(int i) => i == 0 ? -1f : 1f;

        public Figure(Look look, Stage stage, Material paint, Transform parent, string name)
        {
            this.look = look; this.stage = stage;
            Root = new GameObject(name).transform; Root.SetParent(parent, false);
            for (int b = 0; b < Parts; b++)
            {
                var pile = new Pile(); Build(b, pile);
                var mesh = pile.Mesh(name + b); made.Add(mesh);
                var go = new GameObject(name + b, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(Root, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh; var draw = go.GetComponent<MeshRenderer>(); draw.sharedMaterial = paint;
                draw.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; bone[b] = go.transform;
                bone[b].localScale = Vector3.one * look.Size;
            }
        }

        static Color Glow(Color c, float shine) { c.a = shine; return c; }
        static Color Flat(Color c) { c.a = 0f; return c; }

        void Build(int b, Pile p)
        {
            Color body = Flat(look.Body), trim = Flat(look.Trim), metal = Flat(look.Metal), dark = Flat(new Color(0.008f, 0.01f, 0.018f)), eyes = Glow(look.Eyes, 0.75f);
            float w = look.Wide; int k = look.Kind;
            if (b == Hips)
            {
                p.Egg(new Vector3(0f, 0f, 0f), new Vector3(0.15f * w, 0.09f, 0.11f * w), metal, 0.6f);
                p.Egg(new Vector3(0f, 0.035f, 0f), new Vector3(0.158f * w, 0.03f, 0.118f * w), trim, 0.5f);
                if (k == 3) for (int i = -1; i <= 1; i += 2) p.Egg(new Vector3(i * 0.14f, -0.12f, 0.01f), new Vector3(0.045f, 0.16f, 0.11f), body, 0.45f, Quaternion.Euler(0f, 0f, i * 14f), 12, 8, -0.25f);
                if (k == 2) p.Egg(new Vector3(0f, -0.14f, 0.13f * w), new Vector3(0.15f, 0.19f, 0.02f), trim, 0.3f, Quaternion.Euler(-6f, 0f, 0f));
            }
            else if (b == Torso)
            {
                p.Tube(new Vector3(0f, 0.02f, 0f), new Vector3(0f, 0.16f, 0f), 0.075f, 0.085f, metal);
                p.Egg(new Vector3(0f, 0.31f, 0f), new Vector3(0.19f * w, 0.19f, 0.14f * w), body, k == 2 ? 0.85f : 0.65f, null, 20, 14, k == 2 ? 0f : 0.22f);
                // a chest lamp in a ring
                p.Egg(new Vector3(0f, 0.34f, 0.135f * w), new Vector3(0.05f, 0.05f, 0.018f), trim, 1f, null, 14, 8);
                p.Egg(new Vector3(0f, 0.34f, 0.15f * w), new Vector3(0.028f, 0.028f, 0.012f), Glow(look.Eyes, 0.5f), 1f, null, 12, 8);
                // neck and collar, or scarf
                p.Tube(new Vector3(0f, 0.45f, 0f), new Vector3(0f, 0.56f, 0f), 0.05f, 0.045f, metal);
                if (k == 0 || k == 3)
                {
                    p.Egg(new Vector3(0f, 0.485f, 0.005f), new Vector3(0.125f, 0.048f, 0.115f), trim, 0.75f);
                    p.Tube(new Vector3(0.07f, 0.47f, -0.09f), new Vector3(0.13f, 0.27f, -0.19f), 0.035f, 0.022f, trim, 8);
                }
                else p.Egg(new Vector3(0f, 0.475f, 0f), new Vector3(0.1f * w, 0.028f, 0.085f * w), trim, 0.6f);
                if (k == 0)
                {
                    // the satchel and its strap
                    p.Egg(new Vector3(0f, 0.27f, -0.19f), new Vector3(0.14f, 0.15f, 0.075f), trim, 0.35f);
                    p.Egg(new Vector3(0f, 0.34f, -0.268f), new Vector3(0.12f, 0.065f, 0.015f), Flat(look.Trim * 0.6f), 0.3f);
                    p.Egg(new Vector3(0f, 0.33f, -0.286f), new Vector3(0.022f, 0.022f, 0.01f), Glow(look.Eyes, 0.4f), 1f, null, 8, 6);
                    for (int i = -1; i <= 1; i += 2) p.Tube(new Vector3(i * 0.11f, 0.4f, -0.14f), new Vector3(i * 0.12f, 0.46f, 0.07f), 0.018f, 0.018f, metal, 6);
                }
                if (k == 2) p.Egg(new Vector3(0f, 0.22f, 0.135f * w), new Vector3(0.13f, 0.14f, 0.022f), trim, 0.3f);
                if (k == 3) for (int i = -1; i <= 1; i += 2) p.Egg(new Vector3(i * 0.23f, 0.44f, 0f), new Vector3(0.1f, 0.05f, 0.1f), trim, 0.6f, Quaternion.Euler(0f, 0f, -i * 22f));
            }
            else if (b == Head)
            {
                // the helmet, its dark face plate proud of it, and ears
                p.Egg(new Vector3(0f, 0.12f, 0f), new Vector3(0.165f, 0.148f, 0.155f), body, k == 3 ? 0.7f : 0.82f, null, 24, 16);
                p.Egg(new Vector3(0f, 0.11f, 0.085f), new Vector3(0.132f, 0.093f, 0.09f), dark, 0.7f, null, 24, 14);
                for (int i = -1; i <= 1; i += 2)
                {
                    p.Egg(new Vector3(i * 0.165f, 0.11f, 0f), new Vector3(0.028f, 0.052f, 0.052f), trim, 0.7f, null, 12, 8);
                    p.Egg(new Vector3(i * 0.19f, 0.11f, 0f), new Vector3(0.012f, 0.022f, 0.022f), metal, 1f, null, 8, 6);
                }
                if (k == 0)
                {
                    p.Egg(new Vector3(0f, 0.262f, -0.01f), new Vector3(0.028f, 0.022f, 0.13f), trim, 0.6f);
                    p.Egg(new Vector3(0f, 0.196f, 0.14f), new Vector3(0.105f, 0.018f, 0.045f), trim, 0.6f, Quaternion.Euler(12f, 0f, 0f));
                }
                if (k == 1) { p.Tube(new Vector3(0f, 0.26f, 0f), new Vector3(0.02f, 0.37f, -0.02f), 0.012f, 0.008f, metal, 6); p.Egg(new Vector3(0.022f, 0.39f, -0.022f), Vector3.one * 0.035f, Glow(look.Trim, 0.8f), 1f, null, 10, 8); }
                if (k == 2)
                {
                    var white = Flat(((Color)new Color32(246, 242, 232, 255)).linear);
                    p.Egg(new Vector3(0f, 0.255f, 0f), new Vector3(0.13f, 0.045f, 0.125f), white, 0.35f);
                    for (int i = 0; i < 5; i++) { float a = i * 1.257f; p.Egg(new Vector3(Mathf.Cos(a) * 0.065f, 0.325f, Mathf.Sin(a) * 0.065f), new Vector3(0.078f, 0.066f, 0.078f), white); }
                }
                if (k == 3)
                {
                    // a white mask with red marks and two horns swept back
                    var bone_ = Flat(((Color)new Color32(236, 226, 204, 255)).linear);
                    p.Egg(new Vector3(0f, 0.182f, 0.142f), new Vector3(0.125f, 0.043f, 0.042f), bone_, 0.6f, Quaternion.Euler(14f, 0f, 0f));
                    p.Egg(new Vector3(0f, 0.048f, 0.148f), new Vector3(0.094f, 0.038f, 0.036f), bone_, 0.6f, Quaternion.Euler(-12f, 0f, 0f), 16, 10, 0.4f);
                    p.Egg(new Vector3(0f, 0.19f, 0.182f), new Vector3(0.014f, 0.04f, 0.008f), trim, 1f);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        p.Egg(new Vector3(i * 0.062f, 0.048f, 0.184f), new Vector3(0.012f, 0.026f, 0.006f), trim, 1f, Quaternion.Euler(0f, 0f, i * 30f), 8, 6);
                        p.Tube(new Vector3(i * 0.09f, 0.22f, 0.05f), new Vector3(i * 0.16f, 0.33f, 0f), 0.033f, 0.022f, bone_, 8);
                        p.Tube(new Vector3(i * 0.16f, 0.33f, 0f), new Vector3(i * 0.17f, 0.4f, -0.1f), 0.022f, 0.005f, trim, 8);
                    }
                }
                if (k == 4) p.Egg(new Vector3(0f, 0.262f, 0f), new Vector3(0.25f, 0.05f, 0.25f), trim, 0.55f, null, 20, 8);
            }
            else if (b == Eyes)
            {
                // drawn about their own middle, so that a blink squeezes them shut
                for (int i = -1; i <= 1; i += 2)
                {
                    var at = new Vector3(i * 0.052f, 0f, 0f);
                    if (k == 3) p.Egg(at, new Vector3(0.033f, 0.012f, 0.008f), Glow(look.Eyes, 1f), 0.7f, Quaternion.Euler(0f, 0f, i * 18f), 12, 8);
                    else
                    {
                        p.Egg(at, k == 1 ? new Vector3(0.03f, 0.038f, 0.01f) : new Vector3(0.022f, 0.031f, 0.009f), eyes, 0.9f, null, 14, 10);
                        p.Egg(at + new Vector3(0.007f, 0.011f, 0.008f), Vector3.one * 0.0065f, Glow(Color.white, 1f), 1f, null, 8, 6);
                    }
                }
                if (k != 3)
                    for (int i = -3; i <= 3; i++) p.Egg(new Vector3(i * 0.009f, -0.05f + i * i * 0.0011f, 0f), Vector3.one * 0.0058f, Glow(look.Eyes, 0.4f), 1f, null, 6, 4);
            }
            else if (b < Fore)
            {
                p.Egg(Vector3.zero, Vector3.one * 0.062f, trim);
                p.Tube(Vector3.zero, new Vector3(0f, 0f, Arm), 0.036f, 0.032f, metal);
            }
            else if (b < Thigh)
            {
                p.Egg(Vector3.zero, Vector3.one * 0.038f, metal);
                p.Tube(new Vector3(0f, 0f, 0.03f), new Vector3(0f, 0f, Arm * 0.82f), 0.04f, 0.05f, body);
                p.Egg(new Vector3(0f, 0f, Arm * 0.84f), new Vector3(0.052f, 0.052f, 0.025f), trim, 0.8f);
                // a mitten and its thumb
                p.Egg(new Vector3(0f, 0f, Arm + 0.035f), new Vector3(0.033f, 0.045f, 0.055f), metal, 0.75f);
                p.Tube(new Vector3((b - Fore == 0 ? 1f : -1f) * 0.03f, 0.01f, Arm + 0.01f), new Vector3((b - Fore == 0 ? 1f : -1f) * 0.045f, 0f, Arm + 0.055f), 0.015f, 0.012f, metal, 6);
            }
            else if (b < Shin)
            {
                p.Egg(Vector3.zero, Vector3.one * 0.062f, metal);
                p.Tube(new Vector3(0f, 0f, 0.04f), new Vector3(0f, 0f, Leg - 0.05f), 0.063f * w, 0.047f, body);
            }
            else if (b < Foot)
            {
                p.Egg(Vector3.zero, Vector3.one * 0.048f, metal);
                p.Tube(new Vector3(0f, 0f, 0.05f), new Vector3(0f, 0f, Leg - 0.05f), 0.042f, 0.056f, body);
                p.Egg(new Vector3(0f, 0.025f, 0f), new Vector3(0.042f, 0.035f, 0.05f), trim, 0.7f);
            }
            else
            {
                p.Egg(new Vector3(0f, -0.035f, 0.04f), new Vector3(0.074f, 0.052f, 0.125f), trim, 0.55f);
                p.Egg(new Vector3(0f, -0.072f, 0.04f), new Vector3(0.08f, 0.018f, 0.132f), metal, 0.4f);
            }
        }

        /// <summary> Two bones from a root towards a goal, the joint on the side of the pole </summary>
        static void Reach(Vector3 root, ref Vector3 goal, Vector3 pole, float a, float b, out Vector3 joint)
        {
            var d = goal - root; float length = d.magnitude; var way = length > 1e-5f ? d / length : Vector3.down;
            float c = Mathf.Clamp(length, Mathf.Abs(a - b) + 0.02f, (a + b) * 0.999f), cos = Mathf.Clamp((a * a + c * c - b * b) / (2f * a * c), -1f, 1f);
            var side = (pole - way * Vector3.Dot(pole, way)).normalized;
            joint = root + way * (a * cos) + side * (a * Mathf.Sqrt(1f - cos * cos)); goal = root + way * c;
        }

        void Along(int b, Vector3 a, Vector3 to_, Vector3 up, float length)
        {
            var d = to_ - a; bone[b].SetPositionAndRotation(a, Quaternion.LookRotation(d, up));
            bone[b].localScale = new Vector3(look.Size, look.Size, d.magnitude / length);
        }

        /// <summary> talk: 0 to 1, how much the hands speak; gazeAt: what the head turns to </summary>
        public void Step(in Actor actor, Vector3 gazeAt, float talk, float dt)
        {
            clock += dt;
            float size = look.Size; var facing = Quaternion.Euler(0f, actor.Yaw, 0f); Vector3 right = facing * Vector3.right, ahead = facing * Vector3.forward;
            var v = new Vector3(actor.Velocity.x, 0f, actor.Velocity.z); float speed = v.magnitude;
            float wide = 0.11f * size * look.Wide;
            if (!live || (foot[0] - actor.Feet).sqrMagnitude > 2.5f)
            {
                live = true; for (int i = 0; i < 2; i++) { foot[i] = from[i] = to[i] = actor.Feet + right * (Side(i) * wide); step[i] = 1f; turn[i] = actor.Yaw; }
                hipY = actor.Feet.y + HipHigh * size;
            }
            float time = Mathf.Clamp(0.34f - speed * 0.045f, 0.15f, 0.32f);
            // where each foot wants to be: under the hip, a little ahead when going somewhere
            int far = -1; float most = speed > 0.2f ? 0.1f : 0.07f;
            for (int i = 0; i < 2; i++)
            {
                var want = actor.Feet + right * (Side(i) * wide) + v * (time * (speed > 2.8f ? 0.65f : 0.95f));
                if (step[i] < 1f)
                {
                    step[i] = Mathf.Min(1f, step[i] + dt / time);
                    want.y = stage.Ground(want.x, want.z, actor.Feet.y); to[i] = want;
                    float t = step[i] * step[i] * (3f - 2f * step[i]);
                    foot[i] = Vector3.Lerp(from[i], to[i], t); foot[i].y = Mathf.Lerp(from[i].y, to[i].y, t) + Mathf.Sin(Mathf.PI * step[i]) * (0.07f + 0.02f * speed + Mathf.Abs(to[i].y - from[i].y) * 0.35f);
                    turn[i] = Mathf.MoveTowardsAngle(turn[i], actor.Yaw, 500f * dt);
                }
                else
                {
                    var off = want - foot[i]; off.y = 0f;
                    float lag = off.magnitude + Mathf.Abs(Mathf.DeltaAngle(turn[i], actor.Yaw)) * 0.002f + (i == last ? -0.04f : 0f);
                    if (lag > most) { most = lag; far = i; }
                }
            }
            if (far >= 0 && step[1 - far] > (speed > 2.8f ? 0.35f : 0.9f)) { step[far] = 0f; from[far] = foot[far]; last = far; }

            float swing = 0f; for (int i = 0; i < 2; i++) swing += Vector3.Dot(foot[i] - actor.Feet, ahead) * Side(i);
            float bob = Mathf.Sin(clock * 2.1f) * 0.006f;
            float wantY = actor.Feet.y + (HipHigh - 0.012f * speed) * size + bob;
            var at = actor.Feet;
            // the hips come down as far as both legs need
            for (int i = 0; i < 2; i++)
            {
                var hip = new Vector2(at.x + right.x * Side(i) * wide, at.z + right.z * Side(i) * wide); float flat = Vector2.Distance(hip, new Vector2(foot[i].x, foot[i].z)), l = Leg * 2f * size * 0.995f;
                wantY = Mathf.Min(wantY, foot[i].y + 0.085f * size + Mathf.Sqrt(Mathf.Max(0.04f, l * l - flat * flat)));
            }
            // but never into a squat: a foot left far behind trails instead
            wantY = Mathf.Max(wantY, actor.Feet.y + 0.73f * size);
            hipY = Mathf.Lerp(hipY, wantY, 1f - Mathf.Exp(-dt * 18f));
            lean = Mathf.Lerp(lean, speed * 3.2f, 1f - Mathf.Exp(-dt * 6f));
            var pelvis = new Vector3(at.x, hipY, at.z);
            var hips = facing * Quaternion.Euler(lean * 0.4f, -swing * 11f, 0f);
            var chest = facing * Quaternion.Euler(lean, swing * 9f, 0f);
            bone[Hips].SetPositionAndRotation(pelvis, hips); bone[Torso].SetPositionAndRotation(pelvis + Vector3.up * (0.04f * size), chest);

            var neck = bone[Torso].position + chest * new Vector3(0f, 0.53f * size, 0f);
            var to3 = gazeAt - (neck + Vector3.up * 0.12f); float yawTo = Mathf.Clamp(Mathf.DeltaAngle(actor.Yaw, Mathf.Atan2(to3.x, to3.z) * Mathf.Rad2Deg), -65f, 65f);
            float pitchTo = Mathf.Clamp(-Mathf.Atan2(to3.y, new Vector2(to3.x, to3.z).magnitude) * Mathf.Rad2Deg, -22f, 22f);
            gaze = Mathf.Lerp(gaze, speed > 1.5f ? 0f : yawTo, 1f - Mathf.Exp(-dt * 6f));
            var head = facing * Quaternion.Euler(pitchTo + talk * Mathf.Sin(clock * 7f) * 3.5f, gaze, 0f);
            bone[Head].SetPositionAndRotation(neck, head); bone[Head].localScale = Vector3.one * size;
            blink -= dt; float shut = blink < 0f ? Mathf.Sin(Mathf.Clamp01(-blink / 0.16f) * Mathf.PI) : 0f;
            if (blink < -0.16f) blink = 1.6f + Mathf.Repeat(clock * 7.3f, 3f);
            bone[Eyes].SetPositionAndRotation(neck + head * (new Vector3(0f, 0.118f, look.Kind == 3 ? 0.182f : 0.177f) * size), head);
            bone[Eyes].localScale = new Vector3(size, size * (1f - shut * 0.9f), size);

            for (int i = 0; i < 2; i++)
            {
                float s = Side(i);
                var hip = pelvis + hips * new Vector3(s * wide, -0.02f * size, 0f);
                var ankle = foot[i] + Vector3.up * (0.085f * size);
                Reach(hip, ref ankle, Quaternion.Euler(0f, turn[i], 0f) * new Vector3(s * 0.12f, 0f, 1f), Leg * size, Leg * size, out var knee);
                Along(Thigh + i, hip, knee, ahead, Leg); Along(Shin + i, knee, ankle, ahead, Leg);
                bone[Foot + i].SetPositionAndRotation(ankle, Quaternion.Euler(step[i] < 1f ? Mathf.Sin(step[i] * Mathf.PI * 2f) * 16f : 0f, turn[i] + s * 7f, 0f));

                var shoulder = bone[Torso].position + chest * (new Vector3(s * (0.2f * look.Wide + 0.045f), 0.4f, 0f) * size);
                float other = Vector3.Dot(foot[1 - i] - actor.Feet, ahead);
                var rest = new Vector3(s * 0.07f, -0.54f, 0.04f);
                var move = new Vector3(0f, Mathf.Abs(other) * 0.3f, other * 0.85f);
                // one hand talks, the other barely
                float say = talk * (i == 1 ? 1f : 0.3f);
                var gesture = new Vector3(s * 0.06f + Mathf.Sin(clock * 3.1f + i) * 0.04f, -0.28f + Mathf.Sin(clock * 4.7f + i * 2f) * 0.07f, 0.3f + Mathf.Sin(clock * 2.3f) * 0.04f);
                var hand = shoulder + chest * (Vector3.Lerp(rest + move, gesture, say) * size);
                Reach(shoulder, ref hand, chest * new Vector3(s * 0.6f, -0.2f, -1f), Arm * size, Arm * size, out var elbow);
                Along(Upper + i, shoulder, elbow, chest * Vector3.up, Arm); Along(Fore + i, elbow, hand, chest * new Vector3(0f, 1f, 0.3f), Arm);
            }
        }

        public void Dispose() { foreach (var o in made) if (o != null) Object.Destroy(o); made.Clear(); }
    }
}
