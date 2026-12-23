// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Parkour
{
    public struct Checkpoint { public string Name; public Vector3 Feet, Normal; public bool Hang; public float Wide; }

    /// <summary> A place worth looking at differently: within reach of At the camera stands Far back, this wide and this far down </summary>
    public struct View { public Vector3 At, Half; public float Far, Field, Pitch; }

    /// <summary> A level: its stones, ropes, checkpoints and, maybe, a bell </summary>
    public sealed class Place
    {
        public World World = new World(); public readonly List<Rope> Ropes = new List<Rope>(); public readonly List<Checkpoint> Checks = new List<Checkpoint>();
        public readonly List<View> Views = new List<View>(); public Vector3 Bell; public bool HasBell; public float Sea = -22f;

        const float Deep = 0.18f;
        Stone Box(string name, float x0, float x1, float y0, float y1, float z0, float z1, Role role = Role.Rock, bool floor = true, bool crumbles = false)
        { var s = World.Box(name, new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), role); s.NoFloor = !floor; s.Crumbles = crumbles; return s; }
        void Hold(string name, float x0, float x1, float top, bool crumbles = false) => Box(name, x0, x1, top - 0.22f, top, -Deep, 0f, Role.Trim, false, crumbles);
        void Band(string name, float x0, float x1, float top, float z0, float z1, bool crumbles = false) => Box(name, x0, x1, top - 0.22f, top, z0, z1, Role.Trim, false, crumbles);
        void Check(string name, float x, float y, float z) => Checks.Add(new Checkpoint { Name = name, Feet = new Vector3(x, y, z) });
        void CheckHang(string name, Vector3 grip, Vector3 n) => Checks.Add(new Checkpoint { Name = name, Feet = LedgeFinder.Hang(grip, n), Normal = n, Hang = true });

        /// <summary> A monastery above the sea: x along the coast, the cliff at z = 0 facing the sea </summary>
        public static Place Monastery()
        {
            var p = new Place();
            p.Box("cliff", -30f, 34f, -30f, 30f, 0f, 20f, floor: false);
            p.Box("terrace", -8f, 11f, -30f, 0f, -5f, 0f);
            p.Box("low wall", -0.2f, 0.2f, 0f, 0.95f, -5f, 0f, floor: false);
            p.Box("block", 4.6f, 11f, 0f, 1.9f, -5f, 0f);
            p.Box("lintel", 7.2f, 7.8f, 2.95f, 6.5f, -5f, 0f, floor: false);
            p.Box("stump", 15.4f, 19.4f, -30f, 3.3f, -4f, 0f);
            p.Hold("c1", 17.4f, 20.4f, 5.7f); p.Hold("c2", 19.6f, 22.6f, 7f); p.Hold("c3", 24.6f, 26.8f, 6.9f, true); p.Hold("c4", 26.2f, 28f, 8.2f);
            p.Box("buttress", 28f, 30.6f, -30f, 12f, -1.6f, 0f, floor: false);
            p.Band("band w", 28f - Deep, 28f, 8.2f, -1.6f - Deep, -Deep); p.Band("band s", 28f, 30.6f, 8.2f, -1.6f - Deep, -1.6f);
            p.Box("pillar", 28.2f, 31.2f, -30f, 11f, -7.2f, -4.8f);
            p.Band("pillar band", 28.2f, 31.2f, 8.4f, -4.8f, -4.8f + Deep); p.Band("pillar band 2", 28.2f, 31.2f, 9.7f, -4.8f, -4.8f + Deep);

            p.Ropes.Add(new Rope(new Vector3(36f, 20.4f, -6f), 7.05f));

            p.Box("cliff 2", 41.2f, 58f, -30f, 40f, 0f, 20f, floor: false);
            p.Box("court", 41.2f, 55f, -30f, 10f, -8f, 0f);
            p.Box("fallen wall", 46.8f, 47.2f, 10f, 10.95f, -8f, 0f, floor: false);
            p.Box("step", 49.5f, 55f, 10f, 11.8f, -8f, 0f);
            p.Box("arch lintel", 51.7f, 52.3f, 12.85f, 18f, -8f, 0f, floor: false);
            for (int i = 0; i < 10; i++) p.Box("slab " + i, 55f + i * 1.4f, 56.36f + i * 1.4f, 11.5f, 11.8f, -5.2f, -2.8f, Role.Slab);
            p.Box("tower", 73f, 79f, -30f, 25.8f, -7f, -1f);
            float[] west = { 13.2f, 14.5f, 15.8f };
            for (int i = 0; i < 3; i++) p.Band("tw" + i, 73f - Deep, 73f, west[i], -5f + i * 0.4f, -2.8f + i * 0.4f);
            p.Band("ring w", 73f - Deep, 73f, 17.1f, -7f - Deep, -3f); p.Band("ring s", 73f, 75.2f, 17.1f, -7f - Deep, -7f);
            p.Band("ts1", 77f, 79f, 17.2f, -7f - Deep, -7f, true); p.Band("ts2", 76.4f, 78.4f, 18.5f, -7f - Deep, -7f);
            p.Box("spire", 75.4f, 79f, -30f, 20.1f, -12.4f, -10f);
            p.Band("spire band", 75.4f, 79f, 18.8f, -10f, -10f + Deep);
            p.Box("balcony", 73.6f, 76.6f, 21.6f, 22f, -8.4f, -7f);
            p.Band("t1", 74f, 76.4f, 24.5f, -7f - Deep, -7f);
            p.Bell = new Vector3(75f, 25.8f, -4f); p.HasBell = true;
            // The top of the pillar, where the rope and the court first show, and the whole run of the bridge
            p.Views.Add(new View { At = new Vector3(29.7f, 11f, -6f), Half = new Vector3(1.8f, 0.6f, 1.6f), Far = 6.5f, Field = 60f, Pitch = 14f });
            p.Views.Add(new View { At = new Vector3(62f, 11.9f, -4f), Half = new Vector3(7.5f, 1.6f, 1.8f), Far = 6f, Field = 66f, Pitch = 18f });

            p.Check("Start", -6f, 0f, -2.5f);
            p.Check("Past the low wall", 2.2f, 0f, -2.5f);
            p.Check("On the block", 6.2f, 1.9f, -2.5f);
            p.Check("Past the low arch", 9.6f, 1.9f, -2.5f);
            p.Check("The stump", 17f, 3.3f, -2f);
            p.Check("Pillar top", 29.7f, 11f, -6f);
            p.Check("The court", 43f, 10f, -4f);
            p.Check("The step", 50.6f, 11.8f, -4f);
            p.Check("Past the arch", 53.8f, 11.8f, -4f);
            p.CheckHang("Tower foot", new Vector3(73f - Deep, 13.2f, -3.9f), Vector3.left);
            p.CheckHang("The ring", new Vector3(73f - Deep, 17.1f, -5f), Vector3.left);
            p.Check("Spire top", 76.5f, 20.1f, -11f);
            p.Check("Balcony", 75f, 22f, -7.7f);
            p.Check("The roof", 75f, 25.8f, -4.6f);
            return p;
        }
    }
}
