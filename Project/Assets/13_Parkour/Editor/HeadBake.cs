// Miguel Rodríguez Gallego
using System.Diagnostics;
using UnityEditor;
using UnityEngine;
using Gameplay.Characters;

namespace Gameplay.Parkour
{
    /// <summary> Sculpts the courier's head again and stores it. Run it after changing Face or Sculpt. </summary>
    public static class HeadBake
    {
        const string At = "Assets/13_Parkour/Resources/Courier-Head.asset";

        [MenuItem("Lab/13 Parkour: sculpt the courier's head")]
        public static void Run()
        {
            var clock = Stopwatch.StartNew(); var body = new Body(Rig.Courier()); var rig = new Rig(body); var face = new Face(body);
            var bind = new Matrix4x4[Bones.Count]; for (int b = 0; b < Bones.Count; b++) bind[b] = Matrix4x4.Translate(-rig.Rest[b]);
            Mesh Make(Face.Piece piece)
            {
                var mesh = new Mesh { name = piece.Name, indexFormat = piece.Points.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                mesh.SetVertices(piece.Points); mesh.SetNormals(piece.Normals); mesh.SetColors(piece.Colours); mesh.boneWeights = piece.Weights.ToArray(); mesh.SetTriangles(piece.Triangles, 0); mesh.bindposes = bind;
                if (piece.Uv != null) { mesh.SetUVs(0, piece.Uv); mesh.SetTangents(piece.Tangents); }
                if (piece.Shut != null) mesh.AddBlendShapeFrame("Blink", 1f, piece.Shut, null, null);
                return mesh;
            }
            var store = ScriptableObject.CreateInstance<HeadStore>(); store.name = "Courier-Head";
            store.Skin = Make(face.Skin()); store.Brows = Make(face.Brows()); store.Hair = Make(face.Hair());
            AssetDatabase.DeleteAsset(At); AssetDatabase.CreateAsset(store, At);
            foreach (var mesh in new[] { store.Skin, store.Brows, store.Hair }) AssetDatabase.AddObjectToAsset(mesh, store);
            EditorUtility.SetDirty(store); AssetDatabase.SaveAssets();
            UnityEngine.Debug.Log($"[HeadBake] {store.Skin.vertexCount} + {store.Brows.vertexCount} + {store.Hair.vertexCount} points in {clock.ElapsedMilliseconds} ms");
        }
    }
}
