# Gameplay Systems

[![CI](https://github.com/miguelrg14/U_Gameplay-Systems/actions/workflows/ci.yml/badge.svg)](https://github.com/miguelrg14/U_Gameplay-Systems/actions/workflows/ci.yml)
[![Unity 6000.7.0f1](https://img.shields.io/badge/Unity-6000.7.0f1-black?logo=unity)](https://unity.com/releases/editor/archive)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

Reusable gameplay systems written from scratch in Unity (C#, URP): character controller, Bézier paths, vehicle suspension, inverse kinematics, an in-game programming language and rollback netcode. All in one project, all started from one menu.

Each demo starts from an idea I studied elsewhere, often one of Sebastian Lague's Coding Adventures. I write it again from zero with my own architecture, tests and measurements, and add something the original does not have.

## Demos

| # | Technique | Demo |
|---|-----------|------|
| 01 | Capsule sweeps · slope limit · step-up · ground snapping · moving platforms | Character controller |
| 02 | Cubic Bézier · arc length · rotation-minimising frames | Bézier paths |
| 03 | Ray-cast springs · damping ratio · friction-circle tyres | Rover |
| 04 | FABRIK · CCD · two-bone legs · procedural steps | Inverse kinematics |
| 05 | Tokenizer · parser · bytecode compiler · stack machine | Programming game |
| 06 | Deterministic fixed-point simulation · input prediction · rollback · lockstep | Rollback netcode |
| 07 | Hierarchical tags · attributes and modifiers · stacking effects · reactions | Abilities and effects |
| 08 | Motion matching · inertialization · foot locking | Motion matching |
| 09 | Skills raised by use · perk graphs · situational bonuses · builds as text | Skills and stars |
| 10 | Signed distance fields · surface nets · automatic skinning · editing by pulling on the surface | Character creator |
| 11 | Shapes in a grid · packing · loot tables · crafting plans | Inventory |
| 12 | Doors to other places · doors that change size or gravity · stencil recursion | Portals |
| 13 | Ledges found in the geometry · move graph · solved jumps · rope · follow camera · autopilot | Parkour |

Every demo has a help panel (**H**), a settings panel on the right, and **Esc** to return to the menu.

## Screenshots

| **01 · Character Controller** | **01 · Riding the lift** |
|---|---|
| ![An orange capsule walking up a 40° ramp on an obstacle course of stairs, ramps, a roof and platforms; its trail and the settings panel are shown](docs/media/01_character_controller.png) | ![The capsule standing on a yellow lift that carries it up to a 4 m ledge](docs/media/01_character_controller_lift.png) |
| **02 · Bézier Paths** | **02 · Same track on Frenet frames** |
| ![A closed 3D Bézier track with a flat road, carts spaced evenly, green ticks at equal arc length and red ticks at equal steps of t](docs/media/02_bezier_paths.png) | ![The same track with the road laid on Frenet frames: it stands on edge and turns over at every change of bend; the curvature comb is shown](docs/media/02_bezier_frenet.png) |
| **03 · Rover** | **03 · Drop test** |
| ![A six-wheeled rover driving across rough red ground with all six springs loaded](docs/media/03_rover.png) | ![The rover after a 60 cm drop: the chart shows one dip and a small rebound, 15 % measured against 16 % for an ideal spring](docs/media/03_rover_drop.png) |
| **04 · Inverse Kinematics** | **04 · With 40° joint limits** |
| ![Two six-bone arms, FABRIK in blue and CCD in orange, reaching the same target; below, a four-legged walker on rolling ground](docs/media/04_inverse_kinematics.png) | ![The same arms with each joint limited to 40°: CCD reaches this target, FABRIK stops 36 cm short after 20 passes](docs/media/04_inverse_kinematics_limits.png) |
| **05 · Programming Game** | **05 · Gem field** |
| ![A robot following the right-hand wall through a maze, driven by the program shown in the editor on the right](docs/media/05_programming_game.png) | ![The robot sweeping a room row by row and taking gems, five of seven taken](docs/media/05_programming_game_gems.png) |
| **06 · Rollback Netcode** | **06 · Guessing without correcting** |
| ![The same match on two computers, one above the other, with packets flying between them and red bars where ticks were played again](docs/media/06_rollback.png) | ![The two computers have ended up in different games, with different scores, and the checksums say since which tick](docs/media/06_rollback_desync.png) |
| **07 · Abilities and Effects** | **07 · What each one is worth** |
| ![A bolt of lightning jumps from the hero through five soaked enemies, which take double damage and are stunned](docs/media/07_abilities.png) | ![The panel lists how many of the unseen fights are won with every ability and without each one](docs/media/07_abilities_worth.png) |
| **08 · Motion Matching** | **08 · Changing direction** |
| ![A figure walking over its own footprints, with the path it is asked for and a map of every recorded frame in the panel](docs/media/08_motion_matching.png) | ![The figure from behind, turning: the path asked for in orange and the one that was found in blue](docs/media/08_motion_matching_turn.png) |
| **09 · Skills and Stars** | **09 · A thief's sky** |
| ![A constellation of perks for fire magic with six of its stars lit, nine small skies above it and a hero throwing fire at a bandit on the road below](docs/media/09_skills.png) | ![The constellation for stealth of a hero who has lived as a thief](docs/media/09_skills_thief.png) |
| **10 · Character Creator** | **10 · A line-up** |
| ![A knight in armour, skirt and cape made from a formula, with the sliders of the body on the right](docs/media/10_character_creator.png) | ![Seven people with different builds, faces, hair, beards and clothes](docs/media/10_character_creator_lineup.png) |
| **11 · Inventory** | **11 · The first chests** |
| ![A bag packed with swords, bows, helmets and rings of odd shapes, an open chest beside it, and the things that can be made below](docs/media/11_inventory.png) | ![A bag nearly empty with a bow and a sword in it, and two charts of how long a fabled thing takes to come out](docs/media/11_inventory_start.png) |
| **12 · Portals** | **12 · Portals: the endless corridor** |
| ![A wooden cupboard in the middle of a room, with a long nave of columns inside its front door and a green corridor in the one on its side](docs/media/12_portals.png) | ![A corridor whose end is its own beginning: somebody of wood seen from behind, over and over, through one arch after another](docs/media/12_portals_corridor.png) |
| **12 · Portals: doors that turn what is down** | **12 · Portals: put by hand** |
| ![A cubic room with a table on the wall and doors standing on the walls and the ceiling](docs/media/12_portals_cube.png) | ![Two bright boards, one on the floor with a green door and one high on the wall with a pink one](docs/media/12_portals_workshop.png) |
| **13 · Parkour** | **13 · Parkour: hanging** |
| ![A courier hanging from a rope over a shining sea, with rock stacks and a far ruin](docs/media/13_parkour.png) | ![The courier hanging from a stone ledge on a tall wall, a white ring on the ledge above where the next leap goes](docs/media/13_parkour_climb.png) |
| **13 · Parkour: the last bell** | |
| ![The courier under the bell tower, the bell swinging and the time and falls on screen](docs/media/13_parkour_bell.png) | |

## Highlights

- **Kinematic character controller (01).** No rigidbody: each move is a capsule sweep, stopped a skin (1.5 cm) short of what it hits and slid along that surface, up to five times, keeping only the motion along a crease when two surfaces meet. Floor and wall are told apart by slope; while walking, a steep surface counts as a vertical wall, so no input can push the capsule up it. A blocked move is tried again lifted by the step height and put back down, and kept only if the real height of the step, measured with a ray past the rounded edge the capsule lands on, is within the limit. When grounded and not jumping, the capsule is pulled down up to 0.45 m onto walkable ground, so stairs and crests are walked, not fallen down. Jumps integrate gravity exactly over each step, so they peak at the set height at any frame rate, with coyote time, jump buffering and a shorter hop when the button is released. Moving and spinning platforms carry the player by the transform change of their last step. An autopilot tours the course and the trail shows ground, air and step-ups.
- **Bézier paths (02).** Anchors with in and out handles in three modes (free corners, aligned, or automatic from the neighbouring anchors). Arc length is integrated with 5-point Gauss-Legendre on 32 pieces per segment and inverted by a table lookup plus Newton steps (ds/dt = |B′|), so points can be spaced, and carts driven, by distance rather than by t: on the default track the largest gap over the smallest is 1.000 by arc length and 2.16 by equal steps of t, and a cart advancing t at a constant rate swings between 4.7 and 10.3 m/s. The road is laid on rotation-minimising frames (double reflection, Wang et al. 2008), and on a closed loop the leftover twist (−21.7° here) is spread evenly along it; switching to Frenet frames shows why: the road stands on edge and flips at each inflection. A curvature comb shows |B′ × B″| / |B′|³ along the curve.
- **Rover (03).** A rigid body held up by six vertical rays, one per wheel. Each spring pushes k·x + c·ẋ along the chassis up, never pulling; the damping c = 2ζ√(k m) is set from a damping ratio, and ẋ comes from the chassis velocity at the mount, since differencing compressions kicked the body hard on the first frame of contact. Tyres push against sideways slip and with the motor, and the sum is kept inside the friction circle μ·N, so a wheel with no load has no grip. Front and rear wheels steer opposite ways. A drop test records the body height and compares the rebound with e^(−ζπ/√(1−ζ²)): 15 % against 16 % at ζ = 0.5 from 60 cm. Its limit is shown too: a vertical ray cannot see a rock face ahead, so tall rocks stop the chassis; the autopilot backs off when stuck.
- **Inverse kinematics (04).** Two arms of six bones reach for the same target, one solved with FABRIK (move the tip to the target and pull each joint after it, then pin the base and push back) and one with cyclic coordinate descent (turn each joint, tip first, to point the tip at the target). Both keep bone lengths to 1 mm and both lay the arm straight when the target is out of reach. Measured on 197 random targets: FABRIK lands within 1 mm on all of them in 4.2 passes on average, CCD on 146 in 24.5. With each joint limited to 40° and the bend clamped one joint at a time, both stop short of most targets (51 and 46 of 200 reached), each on different ones: per-joint clamping is not a full constrained solver. Below, a four-legged walker keeps its feet planted until one trails too far behind its rest point, then swings it forward on an arc, diagonal pairs taking turns; the knees come from the law of cosines.
- **Programming game (05).** A small language of my own: numbers, true/false and text, if / else if / else, while, functions with parameters, return and recursion, and and / or that skip their right side. Source goes through a tokenizer, a recursive-descent parser with one method per precedence level, and a compiler that resolves every name once (a local, a global, a function, or a built-in left to the host) into code for a stack machine. The machine runs in slices of at most 20 000 instructions a frame, so an endless loop never freezes the game, and pauses after each move until the robot gets there. Every mistake names its line, with words for a player rather than a programmer. Each of the three levels ships with a program that solves it: 10, 73 and 65 robot actions.
- **Rollback netcode (06).** Two copies of a small game for two run on their own clocks and only exchange button presses, through a simulated network that delays, shuffles and loses packets. When the other's press has not arrived, a machine can wait (lockstep), carry on with a guess, or carry on and, once the real press arrives and differs, restore the state of that tick and play everything since again within the same frame. The guess is that the other keeps holding what it held, right about nine times in ten with the bots. At 60 ± 10 ms each way with 5 % of packets lost and 2 ticks of input delay, waiting runs the game at 56 % of its speed and needs 5 to 7 ticks of delay (83 to 117 ms on every press) to run smoothly; rollback keeps full speed with 33 ms, going back 1.6 to 2.7 ticks on average and 5 at most. All of it depends on the simulation giving the same bits on both sides: positions are 48.16 fixed-point integers, square root included, and the state is one plain struct, so saving it is copying it. Every packet repeats all unacknowledged inputs, so a lost one needs no resending, and carries a checksum of a tick that is already settled: turn the corrections off and the machines find out by themselves that they are in different games. The machine that runs ahead slows down until both share the guessing, and corrections are spread over a few frames so discs glide instead of jumping.
- **Abilities and effects (07).** The system under spells and status effects. Abilities, effects and reactions are plain data that never mention each other: rules ask for tags, which have families, so whatever blocks `State.Helpless` also covers stunned and frozen. Attributes are always worked out from their base and what is on now, so an effect that ends leaves nothing behind. Water puts out fire, frost freezes the wet and lightning stuns them. An ability that cannot be used says why and takes nothing. A button plays 280 whole fights unseen, with everything and then without each ability, to say what each is worth to the bot.
- **Motion matching (08).** No animation states and no transitions: ten times a second, 32,400 frames are searched for the one most like now that is about to go where the player asks. Boxes of frames that cannot win are skipped, which gives the same answer as looking at everything in a quarter of the time. On a jump the difference in pose and speed is kept and a spring fades it, so a hand never goes over 4.5 m/s where without it it reaches 31.6; planted feet are held and slip 0.7 cm/s instead of 25. The motion itself is made by a program that plants each foot, not captured, and is the only part a real recording would replace.
- **Skills and stars (09).** The whole progress of a role-playing hero. Using a skill raises it, raising skills raises the level, and each level gives a star for one of nine constellations with 50 perks. Doing the same thing over and over teaches less each time, and doing others brings it back. No number on the sheet is stored: each one is added up from its sources, some of which only count while unseen, hurt or against the dead, so a star can be given back without leaving anything behind and the panel can say where every number comes from. A hero fits in one line of text, and reading it refuses any the rules do not allow. On half an hour of road, spending stars takes every calling at least twice as far as not spending them.
- **Character creator (10).** Nobody here was modelled. A body, its face, hair and clothes are one formula that gives the distance to the skin, with 20 measures and some 60 round pieces that melt into each other. Surface nets turn it into a mesh, skipping whole blocks far from the surface and working out one side only, and each point is tied to the bones it is deepest in. Clothes are the same distance a little further out and cut to size, so all five outfits fit anyone, from the smallest to the largest; ambient shadow is read from the distance too. You can pull on the body itself: the formula is asked how far each measure moves the point that was caught, and those that move it most take most of the pull, so no table says that pulling a nose is about the nose. Two people can have children, and anyone fits in 40 letters.
- **Inventory (11).** A bag of cells where things have a shape: a bow is hollow and something fits inside. They turn, pile up, split and swap, and every operation happens whole or not at all, so nothing is lost or doubled. Tidying tries several orders of packing, each piece where it touches most, and keeps the one that leaves the biggest rectangle free: 9.6 cells before and 25.5 after, on average over 60 bags. Making something plans every step before it, so a sword with no ingots starts at the ore. Loot comes from nested tables with one throw for any number of options (aliases, after Vose), and the odds of each thing are worked out exactly and checked against 400,000 throws. Luck that remembers gives as many fabled things as plain luck, 2 %, but the longest wait in a million goes from 510 pieces to 187.
- **Portals (12).** A cupboard of two metres holds a nave of twenty-four, a corridor whose end is its beginning, a cube where each door changes what is down, and a workshop where doors are put by hand. A door can be half the size of its pair, and then whoever goes through is half as tall, falls half as fast and takes half the steps. Everything is drawn in one picture: the stencil counts the doors crossed at each pixel, so a view through eight doors stays as sharp as the first one and needs no extra textures. The walls really have holes, things halfway through are cut in two and drawn on both sides, and the light of the rooms is worked out when the demo starts.
- **Parkour (13).** A courier climbs a ruined monastery above the sea. The level is plain boxes and no ledge is marked by hand: holds are found along their edges, joined in a graph of moves, and every jump is solved as a parabola that touches no stone. The same graph drives the autopilot and the small ring that shows where Space will take you. Body, poses, scarf, camera, stone, sea and sounds are all made by code.
- **Modular project.** Each demo is its own assembly (`.asmdef`) and namespace, depends only on `Gameplay.Shared`, and keeps its logic under `Scripts/Core` so the EditMode tests run it directly. 3D levels are built from code with `LevelKit` and drawn by one small shader with a world-space metre grid.

## Tests

| Assembly | What it checks |
|----------|----------------|
| `Gameplay.CharacterController.Tests` | A 30° ramp is climbed onto its top and a 60° one stays a wall; 0.3 m steps are climbed and 0.5 m ones are not (step height 0.4 m), and without step-up even 0.3 m blocks; a move of 40 m into a 5 cm wall stops a skin short of it; sliding along a wall keeps the full motion along it; walking down stairs stays grounded every frame with snapping and is airborne for over ten frames without; a jump peaks at its height within 2 % and a roof stops the head; a shuttle and a spinning disc carry their rider (to 5 cm and 1°); a capsule spawned inside a box is pushed out |
| `Gameplay.Bezier.Tests` | Segments start and end at their anchors and leave along 3× their handles, and the derivative matches finite differences; a straight segment with uneven handles is exactly its chord long and a point at distance d is d along it; a quarter circle is π r / 2 long within 0.03 % and its curvature 1 / r within 1 %; distance and parameter invert each other and t(s) is monotonic; evenly spaced points are equal within 0.1 % along the curve while equal steps of t differ over 3×; a closed path adjusts the spacing so the seam gap matches; auto handles keep every anchor smooth after a move, aligned handles keep their partner opposite and its length, free handles move alone; rotation-minimising frames keep a flat S-bend flat while Frenet turns over; a non-planar loop has a leftover twist, and once it is spread out neighbouring frames turn by small, even steps |
| `Gameplay.Rover.Tests` | At rest the springs sag by m g / (n k) within 3 % and the body sits at the height that predicts; at ζ = 0.2 the rebound over the dip matches e^(−ζπ/√(1−ζ²)) and the extremes are half a damped period apart (5 %); critically damped, the body never sinks past rest; side grip stops a 3 m/s sideslip within a second and without it the slide goes on; full throttle drives straight and full steer turns the right way; brakes hold on 15° and slide on 50° (μ = 1); a wheel in the air pushes nothing |
| `Gameplay.InverseKinematics.Tests` | FABRIK reaches all of 197 random targets within 1 mm and CCD most, with FABRIK in a third of the passes or fewer, and both keep every bone length and the base; out of reach the chain points straight at the target and FABRIK does it in one pass; with 40° limits no joint bends past its limit; the two-bone solver lands on the target with both lengths exact and the knee on the chosen side, and goes straight when out of reach; over ten seconds the walker always has two feet down, planted feet stay on the ground without sliding, and every foot steps |
| `Gameplay.ProgrammingGame.Tests` | Arithmetic, comparison and logic follow the usual precedence, the remainder is never negative and + joins text; and / or skip their right side when the left decides; while loops, functions, recursion (fib 15 = 610) and globals assigned from a function work, and every call returns; ten kinds of mistake (unclosed bracket or block, unknown name or function, wrong argument count, division by zero, a number as a condition, endless recursion, a stray character) are reported on the right line; an endless loop runs in slices of exactly the budget and a move pauses the machine; each level's starter program solves it without bumping a wall; the robot stops at walls and only counts real gems |
| `Gameplay.RollbackNetcode.Tests` | Fixed-point arithmetic is within a bit and square roots are the largest that fit; the same inputs give the same game and one different press another checksum; nothing leaves the arena and a goal counts once; with up to 240 ms of latency, 80 ms of jitter or 40 % of packets lost, both machines settle on exactly the game that perfect knowledge of the inputs plays; rollback keeps 98 % of full speed where waiting falls below 55 %, and enough input delay makes waiting smooth; input delay makes rollbacks shallower; guessing without correcting is caught by the checksums; a machine that starts late ends up in step; with no packets at all it stops at the limit of guesses and goes on when they return; changing the delay in the middle of a match loses nothing; the ping measured is the one set |
| `Gameplay.Abilities.Tests` | Tags belong to their families and are counted, not flagged; modifiers give the same result in any order; when effects end, attributes are back to the last bit; burning stacks to five and hurts tick by tick; water puts fire out and keeps it out; frost slows the dry and freezes the wet; lightning jumps five times and doubles on the wet; armour of 100 halves damage; a refused ability takes nothing; a stun cuts a cast; nothing touches a dash; the same seed is the same fight |
| `Gameplay.MotionMatching.Tests` | Springs take the same path in one step or fifty and turn the short way; planted feet do not move in the recordings; standing, walking, running and both turns are covered; skipping boxes finds exactly what looking at everything does; a frame asked for its own future finds itself; the body stays near where it is asked; fading cuts the worst hand speed to a third; held feet slip under 2 cm/s; it never runs off a take; stepping allocates nothing |
| `Gameplay.Skills.Tests` | Every star can be reached and asks for a skill, a path and a point; giving stars back leaves the sheet as it was; situational bonuses only count in their situation; routine stops teaching and recovers; a hero survives becoming text and an impossible one is refused; the same seed is the same road; every calling gets at least 1.4 times as far with stars |
| `Gameplay.Characters.Tests` | A ball is covered by a closed surface of the right volume; skipping blocks loses no point; everyone is as tall as their genes say; cloth comes before skin for every outfit on the smallest, largest and random people; bone weights add up to one and stay on their side; pulling the nose, an ear or the belly brings the skin to the hand; codes come back the same; children take after their parents |
| `Gameplay.Inventory.Tests` | 30,000 random moves, turns, splits and swaps between two bags lose and double nothing; tidying never leaves a smaller gap and on average more than doubles it; the biggest gap is the one counted by brute force; making spends exactly what the plan says, or nothing if there is no room; 400,000 things come out as often as the tables say; luck that remembers keeps its average and its longest wait |
| `Gameplay.Portals.Tests` | Through a door and back is the same place, whatever their sizes; the 16 fixed doors can be walked through and there is floor on the other side; each lap of the corridor halves who walks it, down to a limit; turning doors change what is down, and balls fall that way; what falls into a door in the floor flies out of the wall at the same speed; the high block is reached from the plank and not by walking, jumping or with a lower door; doors put by hand always fit in their board; 60 people and balls moving at random never get out of the house |
| `Gameplay.Parkour.Tests` | Every hold found is a real one and at least 98 % of those a brute search finds; jumps land where they aim and no flight of the level goes through stone; the bell can be reached from every checkpoint and the autopilot rings it without falling; the rope keeps its energy and length; early and late presses are forgiven; hands and feet stay on the stone; the dressing leaves the holds where they were; the camera never loses the courier; the scarf stays behind and below the head |

## How to run

1. Open the `Project/` folder with Unity Hub (Unity 6000.7.0f1).
2. Open `Assets/_Menu/Scenes/MainMenu.unity` and press Play.

## Adding a demo

1. Create `Assets/NN_Name/` with its own `.asmdef` that references `Gameplay.Shared`.
2. Put the logic in plain C# under `Scripts/Core`, so EditMode tests can run it without a scene.
3. Mark the MonoBehaviour that runs the demo with `[DemoScene("SceneName")]`.
4. Fill in its entry in `Assets/_Menu/Scripts/DemoCatalog.cs` with the scene name.
5. Run **Lab → Rebuild scenes and build settings**: it creates the scene and adds it to the build profile.

## Project structure

```
Project/                        Unity project
  Assets/
    _Menu/                      Main menu, demo catalog, help panel, navigation and editor setup
    _Shared/                    Code reused by every demo: skin, settings panel, charts, shape drawing, cameras, input
    01_CharacterController/     Kinematic capsule controller on an obstacle course
    02_BezierPaths/             Editable Bézier track with even spacing, road and carts
    03_Rover/                   Six-wheeled rover on ray-cast springs over rough ground
    04_InverseKinematics/       FABRIK against CCD, and a four-legged walker placing its feet
    05_ProgrammingGame/         A small language, compiled to bytecode, driving a robot on a grid
    06_RollbackNetcode/         One match on two simulated machines joined by a bad network
    07_Abilities/               Tags, attributes, effects, reactions and abilities as data, in an arena
    08_MotionMatching/          Generated motion, feature search with boxes, inertialization, foot locking
    09_Skills/                  Skills raised by use, perk graphs, situational sheet, builds as text, the road
    10_CharacterCreator/        Body as a distance field, surface nets, clothes, bones and poses, pulling on the skin
    11_Inventory/               Bag of shapes, packing, crafting plans, alias tables, luck with memory
    12_Portals/                 Doors between rooms, a body with its own size and gravity, stencil recursion, baked light
    13_Parkour/                 Ledges found in boxes, a graph of moves, a climbing body, rope, camera and a ruined monastery
Documentacion/                  Study notes for each demo (Spanish)
docs/media/                     Screenshots for this README
```

## References

- Kasper Fauerby, "Improved Collision detection and Response" (2003), for collide-and-slide: demo 01.
- Wenping Wang, Bert Jüttler, Dayue Zheng and Yang Liu, "Computation of Rotation Minimizing Frames" (ACM TOG, 2008): demo 02.
- Tony Cannon, [GGPO](https://www.ggpo.net/) (2006), and Glenn Fiedler, "Deterministic Lockstep" (Gaffer On Games, 2014): demo 06.
- Michael D. Vose, "A Linear Algorithm for Generating Random Numbers with a Given Distribution" (IEEE TSE, 1991): the loot tables of demo 11.
- Sebastian Lague, "Coding Adventure: Portals" (2019): the idea of demo 12. The drawing, the physics and the rooms are written from scratch.
- Thomas Jakobsen, "Advanced Character Physics" (GDC, 2001), for the threads of demo 13.
- Sebastian Lague, [Coding Adventures](https://www.youtube.com/@SebastianLague) and [his repositories](https://github.com/SebLague): the starting ideas of several demos. No code from them is used.

All code and assets: Miguel Rodríguez Gallego, [MIT License](LICENSE).
