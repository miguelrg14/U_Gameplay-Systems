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
                "A six-wheeled rover held up by one ray-cast spring per wheel, with friction-circle tyres, crossing rough ground; a drop test measures the damping.",
                "RV_Rover",
                new[] { "WASD: drive  ·  Space: brake  ·  R: reset",
                        "F: autopilot on or off  ·  T: drop test",
                        "Right drag: orbit  ·  Wheel: zoom",
                        "Right panel: stiffness, damping ratio, rest length, grip, friction, motor" },
                "Run the drop test at a damping ratio of 0.1, 0.5 and 1: the chart goes from a long ring to a single dip that " +
                "comes straight back to rest. On the rocks, watch the green load lines: the springs share the rover's weight " +
                "unevenly, and a wheel in the air (red ray) carries nothing.",
                "Sebastian Lague, \"Spirit Rover\"; Hans Pacejka, \"Tire and Vehicle Dynamics\" (friction circle)"),

            new DemoInfo("04", "Inverse Kinematics", "FABRIK · CCD", Animation,
                "FABRIK and CCD chasing the same target side by side, with joint limits and measured iterations, and a four-legged walker that places its feet with a two-bone solver.",
                "IK_InverseKinematics",
                new[] { "Hold the left button: the target follows the mouse; let go and it goes back to its loop",
                        "Right panel: bones, joint limit, tolerance, iterations, walker gait",
                        "Wheel: zoom  ·  Middle drag: pan  ·  Shift + R: reset the view" },
                "Without limits FABRIK lands within 1 mm in about 4 passes; CCD needs about 25 and curls from the tip. Set the joint " +
                "limit to 40°: both now stop short of many targets, each on different ones, because clamping one joint at a time " +
                "is not a full solver. Turn off \"Start from the last pose\" to see what each costs from scratch. " +
                "Below, a foot only lifts once it trails too far, and only when the other pair is down.",
                "Sebastian Lague, \"Cloth and IK Test\"; Aristidou & Lasenby, \"FABRIK\" (2011)"),

            new DemoInfo("05", "Programming Game", "Tokenizer · Interpreter", Mechanics,
                "A small language of my own (tokenizer, recursive-descent parser, compiler to bytecode and a stack machine that runs in slices) that the player writes to drive a robot through three levels.",
                "PG_ProgrammingGame",
                new[] { "Right panel: pick a level, edit the program, Run or Stop, speed",
                        "Click outside the editor (or Esc) to give the keys back to the shortcuts",
                        "Built-ins: forward() left() right() take() wall() wall_left() wall_right() gem() exit() gems_left() print(...)",
                        "Language: x = 1   if / else if / else { }   while c { }   def f(a, b) { return a }   and or not   # comment" },
                "Each level starts with a program that solves it; change it and see what breaks. A mistake names its line. " +
                "An endless loop never freezes the game: the machine runs 20 000 instructions at most per frame and carries on " +
                "the next one. Moving pauses it until the robot gets there.",
                "Sebastian Lague, \"Coding Game\"; Robert Nystrom, \"Crafting Interpreters\""),

            new DemoInfo("06", "Rollback Netcode", "Online Play · Prediction", Mechanics,
                "The same match on two computers joined by a network that delays, shuffles and loses packets: play on with a guess of the other's input and, when it was wrong, go back and play those ticks again.",
                "RB_RollbackNetcode",
                new[] { "WASD or arrows: push your disc (takes over from the bot)  ·  Space: dash",
                        "Right panel: wait, guess or roll back, input delay, latency, jitter and lost packets",
                        "Play: bots, A, B, or two people on one keyboard  ·  Time: slow motion",
                        "R: restart" },
                "The outline is where the other player really is on its own computer. Choose Wait: both games stay equal but crawl, because " +
                "every tick waits for the network. Guess: they run smoothly and end with different scores. Rollback: smooth and equal; " +
                "the red bars are the ticks played again, and the red rings the places that were guessed wrong. Slow time down to see it happen.",
                "Tony Cannon, \"GGPO\" (2006); Glenn Fiedler, \"Deterministic Lockstep\" (Gaffer On Games)"),
            new DemoInfo("07", "Abilities and Effects", "Tags · Attributes · Stacking", Mechanics,
                "The system under spells and status effects in action and role-playing games. Abilities, effects and reactions are data; tags with families decide what blocks what. Water puts out fire, frost freezes the wet and lightning hits them twice as hard, without any of them knowing about the others.",
                "AB_Abilities",
                new[] { "WASD: move (takes over from the computer)  ·  Mouse: aim", "Click or 1: fire bolt  ·  2: downpour  ·  3: frost nova  ·  4: lightning  ·  5: war cry  ·  Space: dash", "P: pause  ·  R: start again" },
                "Rain on a crowd, then use frost or lightning: soaked enemies freeze solid or are stunned. Get hexed and only the dash and the war cry work. " +
                "Watch the attributes change and come back exactly. Rehearse plays 280 fights unseen to say what each ability is worth.",
                "Unreal's Gameplay Ability System; Dan Tan's community GAS documentation"),
            new DemoInfo("08", "Motion Matching", "Animation as a Search", Animation,
                "No states and no transitions: ten times a second, nine minutes of motion are searched for the moment most like this one that is about to go where the player wants. The body jumps to it, and what was different fades away.",
                "MM_MotionMatching",
                new[] { "WASD or arrows: walk (takes over from the computer)  ·  Shift: run", "Drag: orbit  ·  Wheel: zoom", "Panel: how jumps are hidden, how often it searches, and what counts more" },
                "The orange path is what the player asks for; the blue one, where the moment that was found went next. The map shows which moment that is. " +
                "Turn off fading and the arms snap at each jump; turn off holding feet and they skate. The motion is made by a program, not recorded: the search does not know the difference.",
                "Simon Clavet, \"Motion Matching and The Road to Next-Gen Animation\" (GDC 2016); Daniel Holden, \"Learned Motion Matching\" (2020)"),
            new DemoInfo("09", "Skills and Stars", "Nine Skies of Perks", Mechanics,
                "The progress of a role-playing hero, whole: skills rise by being used, raising them raises the level, and each level gives a star to light in one of nine constellations. Nothing on the sheet is stored, so any star can be given back.",
                "SK_Skills",
                new[] { "Click on a star: light it  ·  Right click: give it back", "Click on a small sky, or left and right arrows: change skill", "1 to 4: how to deal with what is on the road (takes over from the computer)", "R: start again" },
                "Leave it to a warrior, then to a mage, and see different skies fill. Switch the sheet to Unseen or Hurt: some stars only count then. " +
                "Below, each number says where it comes from. Forging a hundred times in a row hardly teaches anything: what is new teaches most.",
                "Ian Schreiber and Brenda Romero, \"Game Balance\"; Unreal's Gameplay Ability System"),
            new DemoInfo("10", "Character Creator", "A Person from a Formula", Animation,
                "People with no model behind them: body, face, hair and clothes are one distance formula with 20 measures, turned into a mesh and tied to bones on the spot. Clothes are the body a little further out, so they fit anyone.",
                "CC_CharacterCreator",
                new[] { "Click on the body or the face and drag: shape it with your hand", "Right drag: orbit  ·  Wheel: zoom  ·  F: face or whole", "Space: someone else  ·  L: line-up", "Panel: measures, clothes, hair, family and poses" },
                "Pull on the nose, the jaw or the belly: the label says which measures the pull is changing. No table says so; the formula is asked " +
                "how much each one moves that point. Make someone huge and change their clothes. Then choose two parents and see their children.",
                "Inigo Quilez, \"Distance functions\"; Frisken, \"Surface nets\" (1998)"),
            new DemoInfo("11", "Inventory", "Shapes · Loot · Making", Mechanics,
                "A bag of cells where things have a shape, turn, pile up and swap; chests with loot from tables whose odds are worked out and checked; and things made from others, with every step before them. Nothing is ever lost or doubled, and what does not fit does not happen.",
                "IV_Inventory",
                new[] { "Click or drag: take and leave  ·  R or right click: turn it", "Shift + click: to the other side  ·  Ctrl + click: half the pile  ·  X: sell", "T: tidy  ·  N: another chest  ·  P: it plays by itself", "Click on what can be made to make it" },
                "Leave it to itself: it takes the dearest first, tidies when something does not fit and sells what pays least for its room. Then ask for a sword with no " +
                "ingots: it starts at the ore. Below, two kinds of luck give as many fabled things, but with one of them nobody waits for ever.",
                "Vose, \"A Linear Algorithm for Generating Random Numbers with a Given Distribution\" (1991)"),
            new DemoInfo("12", "Portals", "Doors to Another Place · Stencil Recursion", Movement,
                "A cupboard of two metres with a nave, an endless corridor, a cube and a workshop inside. Doors keep the speed of whatever goes through, and some change its size or which way is down. What is seen through them is drawn in one picture, doors inside doors.",
                "PO_Portals",
                new[] { "WASD: walk  ·  Mouse: look (click first)  ·  Space: jump  ·  Shift: run  ·  F: throw a ball",
                        "Left and right click: put the two doors on a bright board  ·  Q: take them away",
                        "1 to 5: go to each room  ·  T: a colour for each level  ·  R: back to the start" },
                "In the corridor, walk forwards: each lap leaves you half as tall, and you can see yourself ahead. In the cube, take the blue door and look at the furniture. " +
                "In the workshop, put a door on the floor under the plank and the other one high up, and jump.",
                "Valve's talks on the portals of Portal (2007) and the stencil method used for flat mirrors; Sebastian Lague, \"Coding Adventure: Portals\" (2019), for the idea"),
            new DemoInfo("13", "Parkour", "The Last Bell · Ledges from Geometry", Movement,
                "Climb a ruined monastery to ring its bell. No ledge is marked by hand: holds are found in the stone.",
                "PK_Parkour",
                new[] { "WASD: run  ·  Mouse: look (click)  ·  Space: leap",
                        "C: slide or let go  ·  P: autopilot",
                        "R: checkpoint  ·  G: ledges  ·  L, N: lab" },
                "Press G: every hold was found in plain boxes.",
                "Jakobsen, \"Advanced Character Physics\" (2001), for the threads"),
            new DemoInfo("14", "Cameras", "A Virtual Camera System", Movement,
                "A night market watched by a whole camera system: virtual cameras propose, a director picks and blends, walls are kept out of the way and a little scene is filmed by itself.",
                "CM_Cameras",
                new[] { "WASD: walk  ·  Mouse: look (click)",
                        "1-9: a camera  ·  0: director  ·  C: cinema",
                        "B: debug  ·  V: simple  ·  P: autopilot",
                        "K: shake  ·  Z: dolly zoom  ·  R: restart" },
                "Watch the map: every camera is always working.",
                "Haigh-Hutchinson, \"Real-Time Cameras\" (2009)"),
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
