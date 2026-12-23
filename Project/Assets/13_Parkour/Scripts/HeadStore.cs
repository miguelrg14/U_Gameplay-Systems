// Miguel Rodríguez Gallego
using UnityEngine;

namespace Gameplay.Parkour
{
    /// <summary> The meshes of the courier's head, sculpted once in the editor: working them out takes far too long to do at every start </summary>
    [PreferBinarySerialization]
    public sealed class HeadStore : ScriptableObject
    {
        public Mesh Skin, Brows, Hair;
    }
}
