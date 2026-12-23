// Miguel Rodríguez Gallego
using UnityEngine;

namespace Gameplay.Parkour
{
    /// <summary> Round soft shadows under the feet and the hands, which the one shadow map is too coarse to give </summary>
    public sealed class Blobs
    {
        readonly Vector3[] points = new Vector3[16]; readonly Color32[] colours = new Color32[16]; readonly Mesh mesh = new Mesh { name = "Blobs" };

        public Blobs(Transform parent, Material material)
        {
            var uv = new Vector2[16]; var faces = new int[24];
            for (int i = 0; i < 4; i++)
            {
                int k = i * 4; uv[k] = new Vector2(-1f, -1f); uv[k + 1] = new Vector2(1f, -1f); uv[k + 2] = new Vector2(1f, 1f); uv[k + 3] = new Vector2(-1f, 1f);
                new[] { k, k + 1, k + 2, k, k + 2, k + 3 }.CopyTo(faces, i * 6);
            }
            mesh.MarkDynamic(); mesh.vertices = points; mesh.uv = uv; mesh.colors32 = colours; mesh.triangles = faces; mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
            var go = new GameObject("Blobs"); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void Step(World w, Skeleton s)
        {
            for (int i = 0; i < 4; i++)
            {
                bool foot = i < 2; int bone = i == 0 ? Bones.FootR : i == 1 ? Bones.FootL : i == 2 ? Bones.HandR : Bones.HandL;
                var at = s.At[bone]; float dark = 0f, r = foot ? 0.17f : 0.09f; var centre = at; var n = Vector3.up;
                if (w.Ray(at + Vector3.up * 0.1f, Vector3.down, 1.5f, out var hit) && hit.Distance > 0.005f) { centre = hit.Point; n = hit.Normal; dark = 0.6f * Mathf.Clamp01(1f - (hit.Distance - 0.18f) / 1.1f); }
                // a foot braced on a wall throws its shadow on the wall
                var ahead = s.Turn[Bones.Hips] * Vector3.forward; ahead.y = 0f;
                if (dark < 0.2f && ahead.sqrMagnitude > 0.1f && w.Ray(at - ahead.normalized * 0.1f, ahead.normalized, 0.45f, out var wall) && wall.Distance > 0.005f) { centre = wall.Point; n = wall.Normal; dark = 0.5f * Mathf.Clamp01(1f - (wall.Distance - 0.2f) / 0.25f); }
                var a = Vector3.Cross(n, Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.up).normalized * r; var b = Vector3.Cross(n, a);
                centre += n * 0.006f; int k = i * 4;
                points[k] = centre - a - b; points[k + 1] = centre + a - b; points[k + 2] = centre + a + b; points[k + 3] = centre - a + b;
                var c = new Color32(0, 0, 0, (byte)(dark * 255f)); colours[k] = colours[k + 1] = colours[k + 2] = colours[k + 3] = c;
            }
            mesh.vertices = points; mesh.colors32 = colours;
        }

        public void Dispose() => Object.Destroy(mesh);
    }
}
