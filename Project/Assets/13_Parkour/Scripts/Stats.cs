// Miguel Rodríguez Gallego
using System;
using System.Globalization;
using Unity.Profiling;
using UnityEngine;

namespace Gameplay.Parkour
{
    /// <summary> Frames a second and what each frame draws, written to the log every five seconds; only with -pkStats </summary>
    sealed class Stats : IDisposable
    {
        ProfilerRecorder draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count"), tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count"),
            sets = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count"),
            garbage = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        int collections; long made;
        float since; bool first = true; int frames, slow; float worst;
        /// <summary> Where a frame's time goes on the main thread: the longest of each part since the last line </summary>
        static readonly string[] Parts = { "pilot", "climb", "pose", "figure", "eye", "scenery" }; readonly double[] now = new double[6], most = new double[6];
        readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        public void Start() => clock.Restart();
        public void Mark(int part) { now[part] += clock.Elapsed.TotalMilliseconds; clock.Restart(); }

        public Stats() { Application.runInBackground = true; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; }
        public void Ready() => since = Time.realtimeSinceStartup;

        public void Step()
        {
            // counting begins once the scene has been on screen a moment
            if (first) { if (Time.realtimeSinceStartup - since < 1f) return; first = false; since = Time.realtimeSinceStartup; return; }
            int gc = GC.CollectionCount(0); made += garbage.LastValue;
            // a long frame says what happened in it: a collection, or which part of ours took the time
            if (Time.unscaledDeltaTime > 0.03f) Debug.Log(string.Format(CultureInfo.InvariantCulture, "PKSLOW at {0:0.00} s: {1:0} ms, collections {2}, allocated {3} KB, parts {4}", Time.realtimeSinceStartup, Time.unscaledDeltaTime * 1000f, gc - collections, garbage.LastValue / 1024, string.Join(" ", System.Linq.Enumerable.Select(now, n => n.ToString("0.0", CultureInfo.InvariantCulture)))));
            collections = gc;
            for (int i = 0; i < now.Length; i++) { most[i] = Math.Max(most[i], now[i]); now[i] = 0; }
            frames++; worst = Mathf.Max(worst, Time.unscaledDeltaTime); if (Time.unscaledDeltaTime > 0.03f) slow++; float spent = Time.realtimeSinceStartup - since; if (spent < 5f) return;
            Debug.Log(string.Format(CultureInfo.InvariantCulture, "PKSTATS fps {0:0.0} worst {1:0.0} ms, draws {2}, setpass {3}, triangles {4}, {5}x{6} on {7}",
                frames / spent, worst * 1000f, draws.LastValue, sets.LastValue, tris.LastValue, Screen.width, Screen.height, SystemInfo.graphicsDeviceName)
                + string.Format(CultureInfo.InvariantCulture, ", over 30 ms {0}; worst by part (ms) {1}", slow, string.Join(" ", System.Linq.Enumerable.Select(Parts, (n, i) => n + " " + most[i].ToString("0.0", CultureInfo.InvariantCulture)))));
            Array.Clear(most, 0, most.Length); slow = 0;
            since = Time.realtimeSinceStartup; frames = 0; worst = 0f;
        }

        public void Dispose() { draws.Dispose(); tris.Dispose(); sets.Dispose(); garbage.Dispose(); }
    }
}
