// Miguel Rodríguez Gallego
using UnityEngine;

namespace Gameplay.Menu
{
    /// <summary>
    ///     Single place to register the demos. Scene names must match the scenes in the build profile
    ///     (menu <c>Lab/Rebuild scenes and build settings</c> adds them).
    /// </summary>
    public static class DemoCatalog
    {
        public const string MenuScene = "MainMenu";
        public const string AppTitle = "Gameplay Systems";
        public const string AppSubtitle = "Reusable gameplay systems built from scratch in Unity";
        public const string Author = "Miguel Rodríguez Gallego";

        public const string Movement = "Movement";
        public const string Animation = "Animation";
        public const string Mechanics = "Mechanics";

        public static readonly string[] Categories = { Movement, Animation, Mechanics };

        public static string CategoryBlurb(string category) => category switch
        {
            Movement => "How characters and vehicles move through the world",
            Animation => "Bodies that place themselves, without keyframes",
            _ => "Systems a game is built on",
        };

        public static Color CategoryColor(string category) => category switch
        {
            Movement => new Color32(96, 190, 235, 255),
            Animation => new Color32(240, 186, 90, 255),
            _ => new Color32(110, 205, 165, 255),
        };

        public static readonly DemoInfo[] Demos =
        {
            new DemoInfo("01", "Character Controller", "Kinematic Controller", Movement,
                "A kinematic capsule moved by sweeps, not forces: slope limit, step-up, ground snapping, a jump of set height and moving platforms, on an obstacle course.",
                "CC_CharacterController",
                new[] { "WASD: move (relative to the camera)  ·  Shift: sprint  ·  Space: jump",
                        "Right drag: turn the camera  ·  Wheel: zoom",
                        "F: autopilot tour on or off  ·  R: respawn",
                        "Right panel: slope limit, step height, snapping, speed, jump" },
                "Watch the trail: green on the ground, orange in the air, blue ticks where the motor stepped up. " +
                "The 0.55 m stairs and the 55° ramp are red: above the 0.4 m step height and the 50° slope limit, they stay walls. " +
                "Turn snapping off and walk down the stairs or over the crest: the trail turns orange, every step becomes a small fall.",
                "Sebastian Lague, \"First Person Controller\" and \"Controller Challenge\"; Kasper Fauerby, \"Improved Collision detection and Response\" (2003)"),

            new DemoInfo("02", "Bézier Paths", "Splines · Path Following", Movement,
                "An editable 3D track of cubic Bézier segments: points spaced by arc length, a road laid on rotation-minimising frames, and carts at constant speed.",
                "BZ_BezierPaths",
                new[] { "Left drag: move an anchor or handle across  ·  Shift + drag: up and down",
                        "Shift + click: add an anchor  ·  Ctrl + click: remove one",
                        "Right drag: orbit  ·  Middle drag: pan  ·  Wheel: zoom",
                        "Right panel: handle mode, spacing, road frames, carts" },
                "Compare the green ticks (equal distance along the curve) with the red ones (equal steps of t): the red bunch " +
                "up where handles are short, and the red cart, moving t at a constant rate, speeds up and slows down with " +
                "them. Switch the road to Frenet: it twists over at every change of bend, and has no normal on straights.",
                "Sebastian Lague, \"Path Creator\"; Wang, Jüttler, Zheng & Liu, \"Computation of Rotation Minimizing Frames\" (2008)"),

            new DemoInfo("03", "Rover", "Raycast Suspension · Vehicle Physics", Movement,
                "A six-wheeled rover with raycast suspension crossing rough terrain.",
                null, null, null, "Sebastian Lague, \"Spirit Rover\""),

            new DemoInfo("04", "Inverse Kinematics", "FABRIK · CCD", Animation,
                "Arms and legs that reach for targets, and procedural walking that places the feet on the ground.",
                null, null, null, "Sebastian Lague, \"Cloth and IK Test\"; Aristidou & Lasenby, \"FABRIK\" (2011)"),

            new DemoInfo("05", "Programming Game", "Tokenizer · Interpreter", Mechanics,
                "A tiny language interpreted at runtime that the player writes to control a robot.",
                null, null, null, "Sebastian Lague, \"Coding Game\"; Robert Nystrom, \"Crafting Interpreters\""),
        };

        public static bool TryGet(string scene, out DemoInfo demo)
        {
            foreach (var d in Demos)
            {
                if (d.Playable && d.Scene == scene)
                {
                    demo = d;
                    return true;
                }
            }
            demo = default;
            return false;
        }
    }
}
