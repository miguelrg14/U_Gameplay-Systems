// Miguel Rodríguez Gallego
using UnityEngine;
using Gameplay.Shared;

namespace Gameplay.Cameras
{
    /// <summary> The second picture: the market from above with its roofs off, every virtual camera drawn as what it sees </summary>
    public sealed class Map : System.IDisposable
    {
        public const int Layer = 30, Wide = 360, High = 300;
        public readonly RenderTexture Picture; public readonly Camera Eye; readonly ShapeBatch shapes = new ShapeBatch { Layer = Layer };
        static readonly Color Yellow = new Color(1f, 0.85f, 0.2f), Dim = new Color(0.55f, 0.75f, 1f, 0.45f);
        const float Top = 9f;

        public Map(Transform parent)
        {
            Picture = new RenderTexture(Wide, High, 16) { hideFlags = HideFlags.DontSave };
            Eye = new GameObject("Map camera").AddComponent<Camera>(); Eye.transform.SetParent(parent, false);
            Eye.orthographic = true; Eye.orthographicSize = 11f; Eye.transform.SetPositionAndRotation(new Vector3(0f, 40f, -0.2f), Quaternion.Euler(90f, 0f, 0f));
            Eye.clearFlags = CameraClearFlags.SolidColor; Eye.backgroundColor = new Color(0.02f, 0.025f, 0.05f); Eye.targetTexture = Picture; Eye.depth = -2f;
        }

        void Box(Vector3 min, Vector3 max, Color c)
        {
            Vector3 a = new Vector3(min.x, Top, min.z), b = new Vector3(max.x, Top, min.z), d = new Vector3(max.x, Top, max.z), e = new Vector3(min.x, Top, max.z);
            shapes.Line(a, b, c); shapes.Line(b, d, c); shapes.Line(d, e, c); shapes.Line(e, a, c);
        }

        static Vector3 Up(Vector3 p) => new Vector3(p.x, Top + p.y * 0.01f, p.z);
        void Line(Vector3 a, Vector3 b, Color c) => shapes.Line(Up(a), Up(b), c);

        void Frustum(Shot s, float aspect, float length, Color c)
        {
            float t = Mathf.Tan(s.Field * 0.5f * Mathf.Deg2Rad) * length; Vector3 f = s.Forward * length, r = s.Right * (t * aspect), u = s.Up * t;
            Vector3 a = s.At + f - r - u, b = s.At + f + r - u, d = s.At + f + r + u, e = s.At + f - r + u;
            Line(s.At, a, c); Line(s.At, b, c); Line(s.At, d, c); Line(s.At, e, c); Line(a, b, c); Line(b, d, c); Line(d, e, c); Line(e, a, c);
        }

        void Dot(Vector3 p, float r, Color c) { Line(p + new Vector3(-r, 0f, 0f), p + new Vector3(0f, 0f, r), c); Line(p + new Vector3(0f, 0f, r), p + new Vector3(r, 0f, 0f), c); Line(p + new Vector3(r, 0f, 0f), p + new Vector3(0f, 0f, -r), c); Line(p + new Vector3(0f, 0f, -r), p + new Vector3(-r, 0f, 0f), c); }

        public void Draw(Session s)
        {
            shapes.Clear(); var d = s.Director; float aspect = s.Scene.Aspect;
            foreach (var z in s.Scene.Stage.Zones) Box(z.Min, z.Max, new Color(1f, 1f, 1f, d.Live != null && d.Live.Id == z.Cam ? 0.5f : 0.13f));
            var rail = d.Rail; var last = rail.At(0f); for (int i = 1; i <= 20; i++) { var p = rail.At(i / 20f); Line(last, p, new Color(0.8f, 0.5f, 1f, 0.7f)); last = p; }
            for (int i = 0; i < d.Fixed.At.Length; i++) Dot(d.Fixed.At[i], 0.18f, new Color(1f, 0.55f, 0.3f));
            foreach (var c in d.All)
            {
                if (c == d.Live || c.Id == Cam.Simple || c.Id == Cam.Cine) continue;
                Frustum(c.Shot, aspect, 0.9f, Dim);
            }
            if (d.Live != null && d.Live.Id == Cam.Cine)
                for (int i = 1; i < Cinema.Kept; i++) if (d.Cinema.Best[i].Total > -5f) Frustum(d.Cinema.Best[i].Shot, aspect, 0.7f, new Color(1f, 0.4f, 0.8f, 0.5f));
            if (d.Live != null && d.Live.Id == Cam.Cine) { var u = (d.Cinema.B.Feet - d.Cinema.A.Feet).normalized; Line(d.Cinema.A.Head - u * 3f, d.Cinema.B.Head + u * 3f, new Color(1f, 0.3f, 0.3f)); }
            // feelers of the orbit camera, red where they meet something
            var o = d.Orbit;
            for (int i = 0; i < 4; i++) { Line(o.Pivot, o.Feeler[i], o.Met[i] ? new Color(1f, 0.3f, 0.25f) : new Color(0.3f, 1f, 0.5f, 0.5f)); if (o.Met[i]) Dot(o.Feeler[i], 0.1f, new Color(1f, 0.3f, 0.25f)); }
            // what is on screen, lit
            Frustum(d.Shown, aspect, 2.4f, Yellow); Dot(d.Shown.At, 0.22f, Yellow);
            Dot(s.Hero.Feet, 0.28f, new Color(0.3f, 1f, 0.9f)); Line(s.Hero.Feet, s.Hero.Feet + Mathq.Ahead(s.Hero.Yaw, 0f) * 0.6f, new Color(0.3f, 1f, 0.9f));
            Dot(s.Rival.Feet, 0.28f, new Color(1f, 0.35f, 0.35f)); Dot(s.Friend.Feet, 0.22f, new Color(1f, 0.8f, 0.3f)); Dot(s.Cook.Feet, 0.25f, new Color(0.9f, 0.9f, 0.9f));
            shapes.Render();
        }

        public void Dispose() { shapes.Dispose(); if (Picture != null) Object.Destroy(Picture); }
    }
}
