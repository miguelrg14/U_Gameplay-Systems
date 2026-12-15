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
| 02 | Cubic Bézier splines | Bézier paths | Planned |
| 03 | Raycast suspension | Rover | Planned |
| 04 | FABRIK · CCD | Inverse kinematics | Planned |
| 05 | Tokenizer · interpreter | Programming game | Planned |

Every demo has a help panel (**H**), a settings panel on the right, and **Esc** to return to the menu.

## Screenshots

| **01 · Character Controller** | **01 · Riding the lift** |
|---|---|
| ![An orange capsule walking up a 40° ramp on an obstacle course of stairs, ramps, a roof and platforms; its trail and the settings panel are shown](docs/media/01_character_controller.png) | ![The capsule standing on a yellow lift that carries it up to a 4 m ledge](docs/media/01_character_controller_lift.png) |

## Highlights

- **Kinematic character controller (01).** No rigidbody: each move is a capsule sweep, stopped a skin (1.5 cm) short of what it hits and slid along that surface, up to five times, keeping only the motion along a crease when two surfaces meet. Floor and wall are told apart by slope; while walking, a steep surface counts as a vertical wall, so no input can push the capsule up it. A blocked move is tried again lifted by the step height and put back down, and kept only if the real height of the step, measured with a ray past the rounded edge the capsule lands on, is within the limit. When grounded and not jumping, the capsule is pulled down up to 0.45 m onto walkable ground, so stairs and crests are walked, not fallen down. Jumps integrate gravity exactly over each step, so they peak at the set height at any frame rate, with coyote time, jump buffering and a shorter hop when the button is released. Moving and spinning platforms carry the player by the transform change of their last step. An autopilot tours the course and the trail shows ground, air and step-ups.
- **Modular project.** Each demo is its own assembly (`.asmdef`) and namespace, depends only on `Gameplay.Shared`, and keeps its logic under `Scripts/Core` so the EditMode tests run it directly. 3D levels are built from code with `LevelKit` and drawn by one small shader with a world-space metre grid.

## Tests

| Assembly | What it checks |
|----------|----------------|
| `Gameplay.CharacterController.Tests` | A 30° ramp is climbed onto its top and a 60° one stays a wall; 0.3 m steps are climbed and 0.5 m ones are not (step height 0.4 m), and without step-up even 0.3 m blocks; a move of 40 m into a 5 cm wall stops a skin short of it; sliding along a wall keeps the full motion along it; walking down stairs stays grounded every frame with snapping and is airborne for over ten frames without; a jump peaks at its height within 2 % and a roof stops the head; a shuttle and a spinning disc carry their rider (to 5 cm and 1°); a capsule spawned inside a box is pushed out |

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
Documentacion/                  Study notes for each demo (Spanish)
docs/media/                     Screenshots for this README
```

## References

- Kasper Fauerby, "Improved Collision detection and Response" (2003), for collide-and-slide: demo 01.
- Sebastian Lague, [Coding Adventures](https://www.youtube.com/@SebastianLague) and [his repositories](https://github.com/SebLague): the starting ideas of several demos. No code from them is used.

All code and assets: Miguel Rodríguez Gallego, [MIT License](LICENSE).
