// Miguel Rodríguez Gallego
using System;
using UnityEngine;

namespace Gameplay.Parkour
{
    /// <summary> A wall 18 by 18 m with random holds: a chain that the solver says can be climbed, and some more </summary>
    public static class Lab
    {
        public const float Top = 18f;

        public static Place Wall(int seed, float hard)
        {
            for (int again = 0; ; again++)
            {
                var p = Try(seed + again * 1000, hard); if (p != null) return p;
            }
        }

        static Place Try(int seed, float hard)
        {
            var random = new System.Random(seed); float R() => (float)random.NextDouble();
            var place = new Place(); var w = place.World; var n = Vector3.back;
            var wall = w.Box("wall", new Vector3(-9f, -1f, 0f), new Vector3(9f, Top, 1f), Role.Rock);
            w.Box("floor", new Vector3(-9f, -2f, -5f), new Vector3(9f, 0f, 0f), Role.Rock);
            w.Box("coping", new Vector3(-9f, Top - 0.22f, -0.18f), new Vector3(9f, Top, 0f), Role.Trim).NoFloor = true;

            bool Room(float x, float y, float width, float gapX, float gapY)
            {
                foreach (var s in w.Stones)
                    if (s.Name == "hold" && s.Min.x < x + width * 0.5f + gapX && s.Max.x > x - width * 0.5f - gapX && s.Min.y < y + gapY && s.Max.y > y - 0.22f - gapY) return false;
                return true;
            }
            Stone Hold(float x, float y, float width) { var s = w.Box("hold", new Vector3(x - width * 0.5f, y - 0.22f, -0.18f), new Vector3(x + width * 0.5f, y, 0f), Role.Trim); s.NoFloor = true; return s; }
            static float Grip(float c, float width, float to) => Mathf.Clamp(to, c - width * 0.5f + 0.27f, c + width * 0.5f - 0.27f);

            float x = (R() - 0.5f) * 8f, y = 2.5f, wide = 1.2f; Hold(x, y, wide); int tries = 0;
            while (y < 16.72f && tries++ < 600)
            {
                bool up = R() < 0.55f; float next = 0.7f + R() * 1.1f * (1f - hard * 0.5f), nx, ny;
                if (up) { ny = y + 0.9f + 0.42f * R(); nx = x + (R() - 0.5f) * 0.8f; }
                else { nx = x + (wide * 0.5f + next * 0.5f + 0.5f + R() * (0.8f + hard * 0.9f)) * (R() < 0.5f ? -1f : 1f); ny = y + (R() - 0.35f) * 0.5f; }
                if (Mathf.Abs(nx) + next * 0.5f > 8.6f || ny > 17.05f || !Room(nx, ny, next, 0.3f, 0.6f)) continue;
                float a = Grip(x, wide, nx), b = Grip(nx, next, a); bool above = Mathf.Abs(b - a) < 0.6f && ny > y; var stone = Hold(nx, ny, next);
                var arc = Jump.Solve(w, LedgeFinder.Hang(new Vector3(a, y, -0.18f), n), LedgeFinder.Hang(new Vector3(b, ny, -0.18f), n), above ? Limits.LeapUp : Limits.LeapSide, n);
                if (!arc.Good) { w.Take(stone); continue; }
                x = nx; y = ny; wide = next;
            }
            if (y < 16.72f) return null;
            for (int k = 0; k < 6; k++) { float dx = (R() - 0.5f) * 16f, dy = 3f + R() * 13f, width = 0.6f + R(); if (Room(dx, dy, width, 0.3f, 2.1f)) Hold(dx, dy, width); }
            place.Checks.Add(new Checkpoint { Name = "Foot of the wall", Feet = new Vector3(0f, 0f, -3f) });
            place.Checks.Add(new Checkpoint { Name = "Top", Feet = new Vector3(Mathf.Clamp(x, -8f, 8f), Top, 0.5f), Wide = 20f });
            return place;
        }

    }
}
