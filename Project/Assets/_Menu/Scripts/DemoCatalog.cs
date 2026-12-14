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
                "A first-person controller written over physics queries: slopes, steps, jumping and moving platforms.",
                null, null, null, "Sebastian Lague, \"First Person Controller\" and \"Controller Challenge\""),

            new DemoInfo("02", "Bézier Paths", "Splines · Path Following", Movement,
                "Draw cubic Bézier paths in the editor, space points evenly along them and send followers down them.",
                null, null, null, "Sebastian Lague, \"Path Creator\""),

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
