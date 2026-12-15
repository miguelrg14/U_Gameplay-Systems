# Gameplay Systems

[![CI](https://github.com/miguelrg14/U_Gameplay-Systems/actions/workflows/ci.yml/badge.svg)](https://github.com/miguelrg14/U_Gameplay-Systems/actions/workflows/ci.yml)
[![Unity 6000.7.0f1](https://img.shields.io/badge/Unity-6000.7.0f1-black?logo=unity)](https://unity.com/releases/editor/archive)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

Reusable gameplay systems written from scratch in Unity (C#, URP): character controller, Bézier paths, vehicle suspension, inverse kinematics and an in-game programming language. All in one project, all started from one menu.

Each demo starts from an idea I studied elsewhere, often one of Sebastian Lague's Coding Adventures. I write it again from zero with my own architecture, tests and measurements, and add something the original does not have.

## Demos

| # | Technique | Demo | Status |
|---|-----------|------|--------|
| 01 | Capsule sweeps · slope limit · step-up · ground snapping · moving platforms | Character controller | ✅ |
| 02 | Cubic Bézier · arc length · rotation-minimising frames | Bézier paths | ✅ |
| 03 | Ray-cast springs · damping ratio · friction-circle tyres | Rover | ✅ |
| 04 | FABRIK · CCD | Inverse kinematics | Planned |
| 05 | Tokenizer · interpreter | Programming game | Planned |

Every demo has a help panel (**H**), a settings panel on the right, and **Esc** to return to the menu.

## Screenshots

| **01 · Character Controller** | **01 · Riding the lift** |
|---|---|
| ![An orange capsule walking up a 40° ramp on an obstacle course of stairs, ramps, a roof and platforms; its trail and the settings panel are shown](docs/media/01_character_controller.png) | ![The capsule standing on a yellow lift that carries it up to a 4 m ledge](docs/media/01_character_controller_lift.png) |
| **02 · Bézier Paths** | **02 · Same track on Frenet frames** |
| ![A closed 3D Bézier track with a flat road, carts spaced evenly, green ticks at equal arc length and red ticks at equal steps of t](docs/media/02_bezier_paths.png) | ![The same track with the road laid on Frenet frames: it stands on edge and turns over at every change of bend; the curvature comb is shown](docs/media/02_bezier_frenet.png) |
| **03 · Rover** | **03 · Drop test** |
| ![A six-wheeled rover driving across rough red ground with all six springs loaded](docs/media/03_rover.png) | ![The rover after a 60 cm drop: the chart shows one dip and a small rebound, 15 % measured against 16 % for an ideal spring](docs/media/03_rover_drop.png) |

## Highlights

- **Kinematic character controller (01).** No rigidbody: each move is a capsule sweep, stopped a skin (1.5 cm) short of what it hits and slid along that surface, up to five times, keeping only the motion along a crease when two surfaces meet. Floor and wall are told apart by slope; while walking, a steep surface counts as a vertical wall, so no input can push the capsule up it. A blocked move is tried again lifted by the step height and put back down, and kept only if the real height of the step, measured with a ray past the rounded edge the capsule lands on, is within the limit. When grounded and not jumping, the capsule is pulled down up to 0.45 m onto walkable ground, so stairs and crests are walked, not fallen down. Jumps integrate gravity exactly over each step, so they peak at the set height at any frame rate, with coyote time, jump buffering and a shorter hop when the button is released. Moving and spinning platforms carry the player by the transform change of their last step. An autopilot tours the course and the trail shows ground, air and step-ups.
- **Bézier paths (02).** Anchors with in and out handles in three modes (free corners, aligned, or automatic from the neighbouring anchors). Arc length is integrated with 5-point Gauss-Legendre on 32 pieces per segment and inverted by a table lookup plus Newton steps (ds/dt = |B′|), so points can be spaced, and carts driven, by distance rather than by t: on the default track the largest gap over the smallest is 1.000 by arc length and 2.16 by equal steps of t, and a cart advancing t at a constant rate swings between 4.7 and 10.3 m/s. The road is laid on rotation-minimising frames (double reflection, Wang et al. 2008), and on a closed loop the leftover twist (−21.7° here) is spread evenly along it; switching to Frenet frames shows why: the road stands on edge and flips at each inflection. A curvature comb shows |B′ × B″| / |B′|³ along the curve.
- **Rover (03).** A rigid body held up by six vertical rays, one per wheel. Each spring pushes k·x + c·ẋ along the chassis up, never pulling; the damping c = 2ζ√(k m) is set from a damping ratio, and ẋ comes from the chassis velocity at the mount, since differencing compressions kicked the body hard on the first frame of contact. Tyres push against sideways slip and with the motor, and the sum is kept inside the friction circle μ·N, so a wheel with no load has no grip. Front and rear wheels steer opposite ways. A drop test records the body height and compares the rebound with e^(−ζπ/√(1−ζ²)): 15 % against 16 % at ζ = 0.5 from 60 cm. Its limit is shown too: a vertical ray cannot see a rock face ahead, so tall rocks stop the chassis; the autopilot backs off when stuck.
- **Modular project.** Each demo is its own assembly (`.asmdef`) and namespace, depends only on `Gameplay.Shared`, and keeps its logic under `Scripts/Core` so the EditMode tests run it directly. 3D levels are built from code with `LevelKit` and drawn by one small shader with a world-space metre grid.

## Tests

| Assembly | What it checks |
|----------|----------------|
| `Gameplay.CharacterController.Tests` | A 30° ramp is climbed onto its top and a 60° one stays a wall; 0.3 m steps are climbed and 0.5 m ones are not (step height 0.4 m), and without step-up even 0.3 m blocks; a move of 40 m into a 5 cm wall stops a skin short of it; sliding along a wall keeps the full motion along it; walking down stairs stays grounded every frame with snapping and is airborne for over ten frames without; a jump peaks at its height within 2 % and a roof stops the head; a shuttle and a spinning disc carry their rider (to 5 cm and 1°); a capsule spawned inside a box is pushed out |
| `Gameplay.Bezier.Tests` | Segments start and end at their anchors and leave along 3× their handles, and the derivative matches finite differences; a straight segment with uneven handles is exactly its chord long and a point at distance d is d along it; a quarter circle is π r / 2 long within 0.03 % and its curvature 1 / r within 1 %; distance and parameter invert each other and t(s) is monotonic; evenly spaced points are equal within 0.1 % along the curve while equal steps of t differ over 3×; a closed path adjusts the spacing so the seam gap matches; auto handles keep every anchor smooth after a move, aligned handles keep their partner opposite and its length, free handles move alone; rotation-minimising frames keep a flat S-bend flat while Frenet turns over; a non-planar loop has a leftover twist, and once it is spread out neighbouring frames turn by small, even steps |
| `Gameplay.Rover.Tests` | At rest the springs sag by m g / (n k) within 3 % and the body sits at the height that predicts; at ζ = 0.2 the rebound over the dip matches e^(−ζπ/√(1−ζ²)) and the extremes are half a damped period apart (5 %); critically damped, the body never sinks past rest; side grip stops a 3 m/s sideslip within a second and without it the slide goes on; full throttle drives straight and full steer turns the right way; brakes hold on 15° and slide on 50° (μ = 1); a wheel in the air pushes nothing |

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
Documentacion/                  Study notes for each demo (Spanish)
docs/media/                     Screenshots for this README
```

## References

- Kasper Fauerby, "Improved Collision detection and Response" (2003), for collide-and-slide: demo 01.
- Wenping Wang, Bert Jüttler, Dayue Zheng and Yang Liu, "Computation of Rotation Minimizing Frames" (ACM TOG, 2008): demo 02.
- Sebastian Lague, [Coding Adventures](https://www.youtube.com/@SebastianLague) and [his repositories](https://github.com/SebLague): the starting ideas of several demos. No code from them is used.

All code and assets: Miguel Rodríguez Gallego, [MIT License](LICENSE).
