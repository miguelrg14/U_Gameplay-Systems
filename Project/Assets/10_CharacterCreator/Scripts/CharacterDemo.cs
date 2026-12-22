// Miguel Rodríguez Gallego
using System;
using System.Collections;
using System.Collections.Generic;
using Gameplay.Shared;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Gameplay.Characters
{
    /// <summary> A character creator: someone made from a formula that can be shaped with sliders, by pulling on them, or by having parents </summary>
    [DemoScene("CC_CharacterCreator")]
    public class CharacterDemo : MonoBehaviour
    {
        static readonly Color32 Back = new Color32(26, 31, 44, 255);
        static readonly string[] GeneNames =
        {
            "Height", "Weight", "Muscle", "Shoulders", "Hips", "Legs", "Head", "Jaw", "Chin", "Cheeks", "Nose length", "Nose width", "Nose tip", "Eye size", "Eye distance", "Eye slant", "Brow", "Mouth", "Lips", "Ears",
            "Skin", "Hair", "Eyes", "Cloth", "Trim",
        };
        const int Crowd = 7;

        Figure figure;
        readonly List<Figure> crowd = new List<Figure>();
        readonly System.Random random = new System.Random(12);
        Genes genes, wanted, mother, father;
        IEnumerator work;
        bool workFine, lined;
        float still, turn = 18f;
        int tab;
        Grab grab;
        Genes caught;
        Vector3 catchPoint;
        float catchDepth;
        Pose before = Pose.Stand;
        Camera cam;
        OrbitCamera orbit;
        Mesh disc;
        Transform floor, shade, glow;
        string code = "", says = "";
        GUIStyle tag;
        float target = 1f, distance = 3f, height = 0.95f;

        void Awake()
        {
            cam = Camera.main;
            if (cam != null)
            {
                if (!cam.TryGetComponent(out orbit)) orbit = cam.gameObject.AddComponent<OrbitCamera>();
                orbit.Pitch = 6f;
                orbit.Yaw = 180f;
                orbit.MinDistance = 0.45f;
                orbit.MaxDistance = 12f;
                cam.nearClipPlane = 0.05f;
                cam.fieldOfView = 32f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Back;
            }
            disc = Round();
            glow = Flat("Glow", new Color(0.32f, 0.42f, 0.62f, 0.5f));
            floor = Flat("Floor", new Color(0.36f, 0.44f, 0.6f, 0.42f));
            shade = Flat("Shade", new Color(0.01f, 0.012f, 0.02f, 0.8f));
            floor.SetPositionAndRotation(new Vector3(0f, -0.004f, 0f), Quaternion.Euler(90f, 0f, 0f));
            shade.SetPositionAndRotation(new Vector3(0f, -0.002f, 0f), Quaternion.Euler(90f, 0f, 0f));

            // -ccSeed N, -ccView body|face|crowd, -ccPose N, -ccTab N, -ccOutfit N: for pictures
            var args = Environment.GetCommandLineArgs();
            string Said(string flag) { int at = Array.IndexOf(args, flag); return at >= 0 && at + 1 < args.Length ? args[at + 1] : null; }
            int.TryParse(Said("-ccSeed") ?? "5", out int seed);
            var r = new System.Random(seed);
            genes = Genes.Anyone(r);
            if (int.TryParse(Said("-ccOutfit"), out int outfit)) genes.Outfit = (Outfit)Mathf.Clamp(outfit, 0, 4);
            mother = Genes.Anyone(r);
            father = Genes.Anyone(r);
            figure = new Figure(transform, "Someone");
            if (int.TryParse(Said("-ccPose"), out int pose)) figure.Pose = before = (Pose)Mathf.Clamp(pose, 0, 4);
            if (int.TryParse(Said("-ccTab"), out int t)) tab = Mathf.Clamp(t, 0, 3);
            Finish(figure.Build(genes, 1.6f));
            string view = Said("-ccView");
            if (view == "crowd") LineUp(false);
            See(view == "face");
        }

        static void Finish(IEnumerator w) { while (w.MoveNext()) System.Threading.Thread.Sleep(0); }

        void OnDestroy()
        {
            figure?.Dispose();
            foreach (var f in crowd) f.Dispose();
            Destroy(disc);
        }

        Mesh Round()
        {
            var m = new Mesh();
            var p = new List<Vector3>();
            var c = new List<Color>();
            var t = new List<int>();
            const int Rings = 12, Around = 48;
            for (int r = 0; r <= Rings; r++)
                for (int i = 0; i <= Around; i++)
                {
                    float a = i * Mathf.PI * 2f / Around, u = r / (float)Rings;
                    p.Add(new Vector3(Mathf.Cos(a) * u, Mathf.Sin(a) * u, 0f));
                    float fade = (1f - u * u) * (1f - u * u);
                    c.Add(new Color(1f, 1f, 1f, fade));
                    if (r == 0 || i == 0) continue;
                    int k = p.Count - 1, up = k - Around - 1;
                    t.AddRange(new[] { k, up, up - 1, k, up - 1, k - 1 });
                }
            m.SetVertices(p);
            m.SetColors(c);
            m.SetTriangles(t, 0);
            return m;
        }

        Transform Flat(string name, Color colour)
        {
            var mesh = Instantiate(disc);
            var c = mesh.colors;
            for (int i = 0; i < c.Length; i++) c[i] = new Color(colour.linear.r, colour.linear.g, colour.linear.b, colour.a * c[i].a);
            mesh.colors = c;
            var t = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
            t.SetParent(transform, false);
            t.GetComponent<MeshFilter>().mesh = mesh;
            var r = t.GetComponent<MeshRenderer>();
            r.sharedMaterial = ShapeBatch.Material;
            r.sortingOrder = name == "Glow" ? -3 : name == "Floor" ? -2 : -1;
            return t;
        }

        void See(bool face)
        {
            var b = figure.Body;
            target = distance = height = 0f;
            distance = lined ? 8.2f : face ? 0.92f : 3.9f;
            height = lined ? 0.92f : face ? b.HeadMiddle.y - 0.01f : b.Height * 0.52f;
            target = 1f;
            if (orbit.Distance < 0.01f || Time.frameCount < 3) { orbit.Distance = distance; orbit.Target = new Vector3(0f, height, 0f); }
        }

        void Want(Genes g)
        {
            wanted = g;
            still = 0f;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (LabInput.KeyDown(Key.Space)) Someone();
            if (LabInput.KeyDown(Key.F)) See(orbit.Distance > 1.6f);
            if (LabInput.KeyDown(Key.L)) { if (lined) Leave(); else LineUp(false); }
            if (target > 0f)
            {
                float k = 1f - Mathf.Exp(-dt * 7f);
                orbit.Distance = Mathf.Lerp(orbit.Distance, distance, k);
                orbit.Target = Vector3.Lerp(orbit.Target, new Vector3(0f, height, 0f), k);
                target -= dt;
                if (LabInput.Scroll != 0f || LabInput.MiddleHeld) target = 0f;
            }

            if (lined) { if (LabInput.LeftDown && !LabInput.MouseOverPanel) Pick(); }
            else Catch();

            // A quick body while something changes, and the good one when it stops
            still += dt;
            if (work != null)
            {
                float until = Time.realtimeSinceStartup + 0.012f;
                while (work != null && Time.realtimeSinceStartup < until)
                    if (!work.MoveNext()) work = null;
            }
            else if (wanted != null)
            {
                genes = wanted;
                wanted = null;
                work = figure.Build(genes.Copy(), 2.1f);
                workFine = false;
            }
            else if (!workFine && still > 0.25f && (!lined || crowdWork == null))
            {
                work = figure.Build(genes.Copy(), 1f);
                workFine = true;
            }
            if (crowdWork != null && !crowdWork.MoveNext()) crowdWork = null;

            var look = LabInput.MouseOverPanel ? cam.transform.position : cam.ScreenPointToRay(LabInput.MousePosition).GetPoint(orbit.Distance * 0.6f);
            figure.Look = look;
            figure.Root.gameObject.SetActive(!lined);
            if (!lined)
            {
                figure.Root.localRotation = Quaternion.Slerp(figure.Root.localRotation, Quaternion.Euler(0f, grab != null ? turn : turn, 0f), 1f - Mathf.Exp(-dt * 8f));
                figure.Move(dt);
            }
            foreach (var f in crowd) { f.Look = look; f.Move(dt); }
            shade.gameObject.SetActive(!lined);
            shade.localScale = new Vector3(0.46f, 0.36f, 1f);
            floor.localScale = Vector3.one * (lined ? 6.5f : 2.6f);
        }

        void LateUpdate()
        {
            // The light on the wall stays behind whoever is being looked at
            glow.position = cam.transform.position + cam.transform.forward * (orbit.Distance + 6f);
            glow.rotation = cam.transform.rotation;
            glow.localScale = Vector3.one * (orbit.Distance + 6f) * 0.42f;
        }

        void Someone()
        {
            var g = Genes.Anyone(random);
            if (lined) { Leave(); }
            Want(g);
        }

        // ───────────────────────────── Pulling ─────────────────────────────

        Ray Local(Ray ray) => new Ray(figure.Root.InverseTransformPoint(ray.origin), figure.Root.InverseTransformDirection(ray.direction));

        void Catch()
        {
            var ray = Local(cam.ScreenPointToRay(LabInput.MousePosition));
            if (grab == null)
            {
                if (!LabInput.LeftDown || LabInput.MouseOverPanel) return;
                // The formula knows the body at rest, so that is how it stands while it is shaped
                before = figure.Pose;
                figure.Pose = Pose.Rest;
                figure.Move(0f);
                if (!Grab.Hit(figure.Body, ray, out catchPoint)) { figure.Pose = before; return; }
                caught = genes.Copy();
                grab = new Grab(caught, figure.Body, catchPoint);
                catchDepth = Vector3.Dot(catchPoint - ray.origin, ray.direction);
                return;
            }
            if (LabInput.LeftHeld)
            {
                Vector3 by = ray.GetPoint(catchDepth) - catchPoint;
                if (by.sqrMagnitude < 1e-7f) return;
                var g = caught.Copy();
                grab.Pull(caught, g, by);
                bool same = true;
                var now = wanted ?? genes;
                for (int i = 0; i < Genes.Shape; i++) same &= Mathf.Abs(now.Values[i] - g.Values[i]) < 1e-3f;
                if (!same) Want(g);
                return;
            }
            grab = null;
            figure.Pose = before;
        }

        // ───────────────────────────── Many ─────────────────────────────

        IEnumerator crowdWork;

        void LineUp(bool children)
        {
            lined = true;
            var all = new List<Genes>();
            for (int i = 0; i < Crowd; i++)
                all.Add(!children ? Genes.Anyone(random) : i == 0 ? mother.Copy() : i == Crowd - 1 ? father.Copy() : Genes.Child(mother, father, random));
            crowdWork = MakeCrowd(all);
            See(false);
        }

        IEnumerator MakeCrowd(List<Genes> all)
        {
            foreach (var f in crowd) f.Root.gameObject.SetActive(false);
            for (int i = 0; i < all.Count; i++)
            {
                if (i >= crowd.Count) crowd.Add(new Figure(transform, "One of many"));
                var f = crowd[i];
                float x = i - (all.Count - 1) * 0.5f;
                f.Root.localPosition = new Vector3(-x * 0.66f, 0f, (i % 2 == 0 ? 0f : -0.35f));
                f.Root.localRotation = Quaternion.Euler(0f, x * 3f, 0f);
                f.Pose = i % 3 == 1 ? Pose.Proud : Pose.Stand;
                f.Phase = i * 1.7f;
                var w = f.Build(all[i], 1.5f);
                while (w.MoveNext()) yield return null;
                f.Root.gameObject.SetActive(true);
                yield return null;
            }
        }

        void Pick()
        {
            var ray = cam.ScreenPointToRay(LabInput.MousePosition);
            Figure best = null;
            float near = 0.32f;
            foreach (var f in crowd)
            {
                if (!f.Root.gameObject.activeSelf || f.Body == null) continue;
                Vector3 middle = f.Root.position + Vector3.up * f.Body.Height * 0.5f;
                float t = (middle.z - ray.origin.z) / ray.direction.z;
                Vector3 at = ray.GetPoint(t);
                float d = Mathf.Abs(at.x - middle.x);
                if (d < near && Mathf.Abs(at.y - middle.y) < f.Body.Height * 0.55f) { near = d; best = f; }
            }
            if (best == null) return;
            var g = best.Genes.Copy();
            Leave();
            Want(g);
        }

        void Leave()
        {
            lined = false;
            crowdWork = null;
            foreach (var f in crowd) f.Root.gameObject.SetActive(false);
            See(false);
        }

        // ───────────────────────────── Panel ─────────────────────────────

        void OnGUI()
        {
            if (grab != null)
            {
                tag ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
                float scale = OverlayScale.Current;
                tag.fontSize = Mathf.RoundToInt(17f * scale);
                var m = LabInput.MousePosition;
                var order = new List<int>();
                for (int i = 0; i < Genes.Shape; i++) if (Mathf.Abs(grab.Moves[i]) > 0.18f * Mathf.Abs(grab.Moves[(int)grab.Main])) order.Add(i);
                order.Sort((a, b) => Mathf.Abs(grab.Moves[b]).CompareTo(Mathf.Abs(grab.Moves[a])));
                var r = new Rect(m.x + 22f * scale, Screen.height - m.y - 12f * scale, 300f * scale, 26f * scale);
                LabSkin.DrawRounded(new Rect(r.x - 10f * scale, r.y - 6f * scale, 236f * scale, (Mathf.Min(4, order.Count) * 24f + 12f) * scale), 7f * scale, new Color(0.05f, 0.06f, 0.09f, 0.88f));
                for (int k = 0; k < Mathf.Min(4, order.Count); k++)
                {
                    int i = order[k];
                    float v = (wanted ?? genes).Values[i], by = v - caught.Values[i];
                    tag.normal.textColor = Mathf.Abs(by) > 0.004f ? new Color(1f, 0.88f, 0.55f) : new Color(0.75f, 0.8f, 0.9f);
                    GUI.Label(r, $"{GeneNames[i]}  {v * 100f:0} %", tag);
                    r.y += 24f * scale;
                }
            }
            PanelGUI.Begin();
            PanelGUI.Title("Character Creator", "A person from a formula");
            tab = PanelGUI.Toolbar(tab, new[] { "Body", "Face", "Style", "Family" });
            var g = wanted ?? genes;
            if (tab == 0) Sliders(g, 0, (int)Gene.Jaw);
            else if (tab == 1) Sliders(g, (int)Gene.Jaw, Genes.Shape);
            else if (tab == 2) Style(g);
            else Family();

            PanelGUI.Header("See");
            int view = PanelGUI.Toolbar(-1, new[] { "Whole", "Face", "Line-up" });
            if (view == 2) LineUp(false);
            else if (view >= 0) { if (lined) Leave(); See(view == 1); }
            var pose = PanelGUI.Toolbar(grab != null ? before : figure.Pose, new[] { "Rest", "Stand", "Walk", "Wave", "Proud" });
            if (grab == null) figure.Pose = pose;
            turn = PanelGUI.Slider("Turn", turn, -180f, 180f, "0°");
            if (PanelGUI.Button("Someone else (Space)")) Someone();

            PanelGUI.Header("Made of");
            PanelGUI.Value("Pieces of clothing and hair", $"{figure.Body.Layers.Count - 2}");
            PanelGUI.Value("Points of the mesh", $"{figure.Points:N0}");
            PanelGUI.Value("Worked out in", $"{figure.BuildMs:0} ms");

            PanelGUI.Header("This person in one line");
            if (PanelGUI.Button("Write it")) { code = genes.Code(); says = ""; }
            code = GUILayout.TextField(code, 60);
            if (code.Length > 0 && PanelGUI.Button("Read it"))
            {
                var read = Genes.Read(code);
                says = read == null ? "That is nobody" : "";
                if (read != null) { if (lined) Leave(); Want(read); }
            }
            if (says.Length > 0) PanelGUI.Muted(says);
            PanelGUI.End();
        }

        void Sliders(Genes g, int from, int to)
        {
            PanelGUI.Header(from == 0 ? "Build" : "Features");
            Genes changed = null;
            for (int i = from; i < to; i++)
            {
                float v = PanelGUI.Slider(GeneNames[i], g.Values[i], 0f, 1f, "0 %");
                if (Mathf.Abs(v - g.Values[i]) > 1e-4f && grab == null) (changed ??= g.Copy()).Values[i] = v;
            }
            if (changed != null) Want(changed);
        }

        void Style(Genes g)
        {
            var c = g.Copy();
            PanelGUI.Header("Clothes");
            c.Outfit = PanelGUI.Toolbar(c.Outfit, new[] { "Traveller", "Ranger", "Knight", "Mage", "Smith" });
            PanelGUI.Header("Hair");
            int hair = (int)c.Hair;
            int a = PanelGUI.Toolbar(hair < 5 ? hair : -1, new[] { "None", "Cropped", "Swept", "Bob", "Long" }), b = PanelGUI.Toolbar(hair >= 5 ? hair - 5 : -1, new[] { "Bun", "Crest", "Curly", "Spiky" });
            if (a >= 0 && a != hair) c.Hair = (Hair)a;
            else if (b >= 0 && b + 5 != hair) c.Hair = (Hair)(b + 5);
            c.Beard = PanelGUI.Toolbar(c.Beard, new[] { "None", "Lip", "Goatee", "Full", "Long" });
            PanelGUI.Header("Colours");
            for (int i = Genes.Shape; i < Genes.Count; i++) c.Values[i] = PanelGUI.Slider(GeneNames[i], c.Values[i], 0f, 1f, "0 %");
            if (c.Code() != g.Code()) Want(c);
        }

        void Family()
        {
            PanelGUI.Header("Family");
            PanelGUI.Muted("Each thing comes from one parent, from the other or from between, with a little of its own.");
            if (PanelGUI.Button("This one is a parent")) { mother = genes.Copy(); }
            if (PanelGUI.Button("This one is the other parent")) { father = genes.Copy(); }
            if (PanelGUI.Button("See five children between them")) LineUp(true);
            if (lined) PanelGUI.Muted("Click on anyone to go on with them.");
        }
    }
}
