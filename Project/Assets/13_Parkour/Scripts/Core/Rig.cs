// Miguel Rodríguez Gallego
using UnityEngine;
using Gameplay.Characters;

namespace Gameplay.Parkour
{
    /// <summary> Bones: the seventeen of the body of demo 10, a collarbone and half a bone at each big joint, the satchel, and two for each finger </summary>
    public static class Bones
    {
        public const int Hips = 0, Spine = 1, Chest = 2, Neck = 3, Head = 4, ArmR = 5, ForeR = 6, HandR = 7, ArmL = 8, ForeL = 9, HandL = 10, ThighR = 11, ShinR = 12, FootR = 13, ThighL = 14, ShinL = 15, FootL = 16,
            ClavR = 17, ClavL = 18, HalfShoulder = 19, HalfElbow = 21, HalfHip = 23, HalfKnee = 25, Satchel = 27, FingersR = 28, FingersL = 38, Count = 48;
    }

    /// <summary> The measures of the courier, taken from the body that is drawn </summary>
    public sealed class Rig
    {
        public readonly Body Body; public readonly Vector3[] Rest = new Vector3[Bones.Count];
        public readonly float UpperArm, Forearm, Thigh, Shin, AnkleHigh;
        public Vector3 Hip => Body.Hip; public Vector3 Shoulder => Body.Shoulder; public Vector3 Elbow => Body.Elbow; public Vector3 Wrist => Body.Wrist; public Vector3 Knee => Body.Knee; public Vector3 Ankle => Body.Ankle;

        /// <summary> Who the courier is: a face with some character, dark swept hair, teal and ochre </summary>
        public static Genes Courier()
        {
            var g = new Genes { Hair = Hair.Cropped, Beard = Beard.None, Outfit = Outfit.Ranger };
            void Set(Gene k, float v) => g[k] = v;
            Set(Gene.Muscle, 0.6f); Set(Gene.Shoulders, 0.58f); Set(Gene.Weight, 0.42f); Set(Gene.Head, 0.34f); Set(Gene.Jaw, 0.68f); Set(Gene.Chin, 0.42f); Set(Gene.Cheeks, 0.3f);
            Set(Gene.NoseLength, 0.48f); Set(Gene.NoseWidth, 0.34f); Set(Gene.NoseTip, 0.45f); Set(Gene.EyeSize, 0.4f); Set(Gene.EyeGap, 0.5f); Set(Gene.EyeTilt, 0.56f); Set(Gene.Brow, 0.45f); Set(Gene.Mouth, 0.62f); Set(Gene.Lips, 0.7f); Set(Gene.Ears, 0.4f);
            Set(Gene.Skin, 0.55f); Set(Gene.HairColour, 0.17f); Set(Gene.EyeColour, 0.22f); Set(Gene.Cloth, 0.5f); Set(Gene.Trim, 0.1f);
            return g;
        }

        public Rig(Body body)
        {
            Body = body;
            for (int b = 0; b < 17; b++) Rest[b] = body.Of((Bone)b).from;
            var clav = new Vector3(0.035f, body.Shoulder.y - 0.01f, body.Shoulder.z);
            Rest[Bones.ClavR] = clav; Rest[Bones.ClavL] = Mirror(clav);
            for (int s = 0; s < 2; s++)
            {
                Rest[Bones.HalfShoulder + s] = Rest[s == 0 ? Bones.ArmR : Bones.ArmL]; Rest[Bones.HalfElbow + s] = Rest[s == 0 ? Bones.ForeR : Bones.ForeL];
                Rest[Bones.HalfHip + s] = Rest[s == 0 ? Bones.ThighR : Bones.ThighL]; Rest[Bones.HalfKnee + s] = Rest[s == 0 ? Bones.ShinR : Bones.ShinL];
            }
            Rest[Bones.Satchel] = new Vector3(-(body.Hip.x + 0.105f), body.Hip.y + 0.03f, -0.01f);
            UpperArm = (body.Elbow - body.Shoulder).magnitude; Forearm = (body.Wrist - body.Elbow).magnitude; Thigh = (body.Knee - body.Hip).magnitude; Shin = (body.Ankle - body.Knee).magnitude; AnkleHigh = body.Ankle.y;
        }

        public static Vector3 Mirror(Vector3 v) => new Vector3(-v.x, v.y, v.z);
    }

    /// <summary>
    ///     A hand in its own measures: wrist at zero, fingers along +z, the back towards +y. The right one has its thumb towards -x.
    ///     Each finger bends twice, towards the palm
    /// </summary>
    public static class Hand
    {
        public static readonly Vector3[] Knuckle = { new Vector3(-0.0285f, 0f, 0.078f), new Vector3(-0.0095f, 0.001f, 0.081f), new Vector3(0.0095f, 0f, 0.079f), new Vector3(0.028f, -0.001f, 0.073f), new Vector3(-0.022f, -0.008f, 0.022f) };
        public static readonly float[] First = { 0.041f, 0.046f, 0.043f, 0.033f, 0.038f }, Second = { 0.036f, 0.040f, 0.038f, 0.031f, 0.030f }, Thick = { 0.0098f, 0.01f, 0.0095f, 0.0087f, 0.0125f };
        static readonly Vector3 ThumbWay = new Vector3(-0.62f, -0.22f, 0.75f);

        /// <summary> Which way a finger runs when straight, and the axis it bends about </summary>
        public static void Frame(int finger, int side, out Vector3 way, out Vector3 hinge)
        {
            way = finger < 4 ? Vector3.forward : new Vector3(ThumbWay.x * side, ThumbWay.y, ThumbWay.z).normalized;
            hinge = finger < 4 ? Vector3.right : Vector3.Cross(way, new Vector3(0.45f * side, -1f, 0f)).normalized;
        }

        public static Vector3 Base(int finger, int side) { var k = Knuckle[finger]; k.x *= side; return k; }

        /// <summary> The turns of the two bones of a finger for two bends in degrees; positive closes the hand </summary>
        public static void Bend(int finger, int side, float a, float b, out Quaternion first, out Quaternion second)
        {
            Frame(finger, side, out _, out var hinge);
            if (finger == 4) { a *= 0.45f; b *= 0.55f; }
            first = Q.Axis(hinge, a); second = Q.Axis(hinge, a + b);
        }

        /// <summary> Knuckle, middle joint and tip of a finger, in the hand's measures </summary>
        public static void Joints(int finger, int side, float a, float b, out Vector3 knuckle, out Vector3 middle, out Vector3 tip)
        {
            Frame(finger, side, out var way, out _); Bend(finger, side, a, b, out var q1, out var q2);
            knuckle = Base(finger, side); middle = knuckle + q1 * way * First[finger]; tip = middle + q2 * way * Second[finger];
        }
    }
}
