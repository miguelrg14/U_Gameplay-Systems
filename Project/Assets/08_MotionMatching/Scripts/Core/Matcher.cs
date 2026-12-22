// Miguel Rodríguez Gallego
using System;
using UnityEngine;

namespace Gameplay.MotionMatching
{
    /// <summary>
    ///     Finds the moment of the recordings most like now that is about to go where it is wanted. "Like" is a distance
    ///     between a few numbers: where the feet are, how they and the hips move, and where the body will be soon
    /// </summary>
    public sealed class Matcher
    {
        public const int Size = 27, Trajectory = 15;
        static readonly int[] Ahead = { 20, 40, 60 };
        const int Small = 16, Large = 64;

        public readonly MotionData Data;
        readonly float[] raw, features, mean = new float[Size], scale = new float[Size];
        readonly float[] smallMin, smallMax, largeMin, largeMax;
        float footWeight = 0.75f, trajectoryWeight = 1f;

        /// <summary> Frames whose distance was worked out in the last search </summary>
        public int Looked { get; private set; }

        public Matcher(MotionData data)
        {
            Data = data;
            int n = data.Frames;
            raw = new float[n * Size];
            features = new float[n * Size];
            for (int f = 0; f < n; f++) Describe(f);
            int small = (n + Small - 1) / Small, large = (n + Large - 1) / Large;
            smallMin = new float[small * Size];
            smallMax = new float[small * Size];
            largeMin = new float[large * Size];
            largeMax = new float[large * Size];
            Weigh(footWeight, trajectoryWeight);
        }

        void Describe(int f)
        {
            int o = f * Size, p = f * PoseMap.Size;
            for (int side = 0; side < 2; side++)
                for (int k = 0; k < 3; k++)
                {
                    raw[o + side * 3 + k] = Data.Pose[p + PoseMap.Foot(side) + k];
                    raw[o + 6 + side * 3 + k] = Data.Rate[p + PoseMap.Foot(side) + k];
                }
            raw[o + 12] = Data.Velocity[f].x;
            raw[o + 13] = Data.Rate[p + PoseMap.Hips + 1];
            raw[o + 14] = Data.Velocity[f].y;
            int end = Data.EndOfTake(f);
            for (int i = 0; i < 3; i++)
            {
                int then = Math.Min(end, f + Ahead[i]);
                Vector2 place = Springs.In(Data.Path[then] - Data.Path[f], Data.Yaw[f]), way = Springs.Heading(Data.Yaw[then] - Data.Yaw[f]);
                raw[o + Trajectory + i * 2] = place.x;
                raw[o + Trajectory + i * 2 + 1] = place.y;
                raw[o + Trajectory + 6 + i * 2] = way.x;
                raw[o + Trajectory + 6 + i * 2 + 1] = way.y;
            }
        }

        /// <summary> How much each part counts. Every group is first divided by how much it varies, or metres a second would drown metres </summary>
        public void Weigh(float feet, float trajectory)
        {
            footWeight = feet;
            trajectoryWeight = trajectory;
            Group(0, 3, feet);
            Group(3, 3, feet);
            Group(6, 3, feet);
            Group(9, 3, feet);
            Group(12, 3, 1);
            Group(15, 6, trajectory);
            Group(21, 6, trajectory * 1.5f);
            int n = Data.Frames;
            for (int i = 0; i < n * Size; i++) features[i] = (raw[i] - mean[i % Size]) * scale[i % Size];
            Box(Small, smallMin, smallMax);
            Box(Large, largeMin, largeMax);
        }

        void Group(int from, int count, float weight)
        {
            int n = Data.Frames;
            double spread = 0;
            for (int k = from; k < from + count; k++)
            {
                double sum = 0, squares = 0;
                for (int f = 0; f < n; f++) sum += raw[f * Size + k];
                mean[k] = (float)(sum / n);
                for (int f = 0; f < n; f++) squares += (raw[f * Size + k] - mean[k]) * (raw[f * Size + k] - mean[k]);
                spread += Math.Sqrt(squares / n) / count;
            }
            for (int k = from; k < from + count; k++) scale[k] = weight / (float)spread;
        }

        void Box(int length, float[] min, float[] max)
        {
            for (int i = 0; i < min.Length; i++)
            {
                min[i] = float.MaxValue;
                max[i] = float.MinValue;
            }
            for (int f = 0; f < Data.Frames; f++)
                for (int k = 0; k < Size; k++)
                {
                    int at = f / length * Size + k;
                    min[at] = Math.Min(min[at], features[f * Size + k]);
                    max[at] = Math.Max(max[at], features[f * Size + k]);
                }
        }

        /// <summary> What is asked for: the pose of a frame, and a path ahead seen from the body </summary>
        public void Query(int frame, Vector2[] places, Vector2[] ways, float[] query)
        {
            Array.Copy(features, frame * Size, query, 0, Trajectory);
            for (int i = 0; i < 3; i++)
            {
                Put(query, Trajectory + i * 2, places[i].x);
                Put(query, Trajectory + i * 2 + 1, places[i].y);
                Put(query, Trajectory + 6 + i * 2, ways[i].x);
                Put(query, Trajectory + 6 + i * 2 + 1, ways[i].y);
            }
        }

        void Put(float[] query, int k, float value) => query[k] = (value - mean[k]) * scale[k];

        public float Cost(int frame, float[] query)
        {
            float cost = 0;
            for (int k = 0, o = frame * Size; k < Size; k++) cost += (features[o + k] - query[k]) * (features[o + k] - query[k]);
            return cost;
        }

        bool Usable(int frame) => Data.EndOfTake(frame) - frame > Ahead[2];

        /// <summary> The best frame. With <paramref name="best"/> below infinity only something better than it will do; -1 if there is none </summary>
        public int Search(float[] query, ref float best, bool boxes = true)
        {
            int found = -1, n = Data.Frames;
            Looked = 0;
            for (int f = 0; f < n;)
            {
                // Nothing inside a box can be nearer than the box itself: most are skipped without looking in
                if (boxes && f % Large == 0 && Outside(query, largeMin, largeMax, f / Large, best))
                {
                    f += Large;
                    continue;
                }
                if (boxes && f % Small == 0 && Outside(query, smallMin, smallMax, f / Small, best))
                {
                    f += Small;
                    continue;
                }
                int end = boxes ? Math.Min(n, (f / Small + 1) * Small) : n;
                for (; f < end; f++)
                {
                    if (!Usable(f)) continue;
                    Looked++;
                    float cost = 0;
                    int o = f * Size;
                    for (int k = 0; k < Size && cost < best; k++)
                    {
                        float d = features[o + k] - query[k];
                        cost += d * d;
                    }
                    if (cost >= best) continue;
                    best = cost;
                    found = f;
                }
            }
            return found;
        }

        static bool Outside(float[] query, float[] min, float[] max, int box, float best)
        {
            float cost = 0;
            for (int k = 0, o = box * Size; k < Size; k++)
            {
                float d = query[k] < min[o + k] ? min[o + k] - query[k] : query[k] > max[o + k] ? query[k] - max[o + k] : 0;
                cost += d * d;
                if (cost >= best) return true;
            }
            return false;
        }
    }
}
