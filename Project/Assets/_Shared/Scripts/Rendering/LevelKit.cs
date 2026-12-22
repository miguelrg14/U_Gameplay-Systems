// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Shared
{
    /// <summary> Builds simple level geometry from code: coloured blocks with colliders, lit by Gameplay-Lit </summary>
    public static class LevelKit
    {
        static Shader shader;
        static readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();

        public static Material Material(Color color)
        {
            if (materials.TryGetValue(color, out var material) && material != null) return material;
            if (shader == null) shader = Shader.Find("Hidden/Gameplay/Lit");
            material = new Material(shader) { hideFlags = HideFlags.DontSave };
            material.SetColor("_Color", color);
            materials[color] = material;
            return material;
        }

        /// <summary> A box with a collider, centred at <paramref name="center"/> </summary>
        public static GameObject Block(Transform parent, string name, Vector3 center, Vector3 size, Quaternion rotation, Color color)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(parent, false);
            block.transform.SetPositionAndRotation(center, rotation);
            block.transform.localScale = size;
            block.GetComponent<MeshRenderer>().sharedMaterial = Material(color);
            return block;
        }

        public static GameObject Block(Transform parent, string name, Vector3 center, Vector3 size, Color color) =>
            Block(parent, name, center, size, Quaternion.identity, color);

        /// <summary>
        ///     A ramp rising from <paramref name="foot"/> (the middle of its lower edge) at <paramref name="degrees"/>,
        ///     reaching <paramref name="height"/>; it climbs along +z turned by <paramref name="yaw"/> degrees
        /// </summary>
        public static GameObject Ramp(Transform parent, string name, Vector3 foot, float width, float height, float degrees, Color color, float yaw = 0f)
        {
            float length = height / Mathf.Sin(degrees * Mathf.Deg2Rad);
            const float thickness = 0.4f;
            var rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-degrees, 0f, 0f);
            // The top face runs from the foot up the slope; the box hangs below it
            Vector3 center = foot + rotation * new Vector3(0f, -thickness / 2f, length / 2f);
            return Block(parent, name, center, new Vector3(width, thickness, length), rotation, color);
        }

        // CreatePrimitive adds these by itself. Unless some code names them, a build leaves them out and logs an error each time
        static readonly System.Type[] Kept = { typeof(BoxCollider), typeof(SphereCollider), typeof(CapsuleCollider), typeof(MeshCollider) };

        /// <summary> A primitive with no collider, for markers and the player's body </summary>
        public static GameObject Visual(Transform parent, PrimitiveType type, Color color)
        {
            var visual = GameObject.CreatePrimitive(type);
            foreach (var kind in Kept)
                if (visual.TryGetComponent(kind, out var collider)) Object.DestroyImmediate(collider);
            visual.transform.SetParent(parent, false);
            visual.GetComponent<MeshRenderer>().sharedMaterial = Material(color);
            return visual;
        }
    }
}
