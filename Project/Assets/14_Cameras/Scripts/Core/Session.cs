// Miguel Rodríguez Gallego
using UnityEngine;

namespace Gameplay.Cameras
{
    public enum Cue { None, Landing, Drum, Cracker, Challenge }

    /// <summary> What the player, or the autopilot, asks of the courier this step </summary>
    public struct Pad { public Vector2 Stick; public bool Run; public float LookX, LookY; }

    /// <summary> The whole scene without a picture: the courier and the others, the walk that visits every camera, and the director </summary>
    public sealed class Session
    {
        public readonly Scene Scene = new Scene(); public readonly Director Director;
        public Actor Hero, Friend, Cook, Rival;
        public bool Auto = true, Cinematic, Running;
        public float Time { get; private set; }
        public int Loops { get; private set; }
        /// <summary> Something to hear and feel that happened on this step </summary>
        public Cue Said { get; private set; }

        struct Stop { public float X, Z, Wait; public bool Run, Film; }
        static readonly Stop[] Route =
        {
            S(-8f, -7.6f, 1.5f), S(-6f, -7.2f), S(-2.4f, -7f, run: true), S(-0.9f, -6.3f, 3.5f, film: true), S(1.4f, -7.4f), S(3.2f, -7.2f), S(4.6f, -8f), S(6.2f, -7f), S(6.3f, -5.6f, 2f),
            S(8.4f, -5f), S(8.4f, -1.8f), S(8.4f, 3.6f), S(8.6f, 6.8f), S(8f, 7f), S(2.4f, 7.1f), S(0.4f, 8.4f), S(-1.6f, 7f, 1.5f), S(-4f, 6.3f), S(-9f, 6.4f, run: true), S(-10.9f, 5.8f),
            S(-10.9f, 0f), S(-10f, -1.4f), S(-9.3f, -2.6f, 2.5f), S(-9.3f, -4.4f), S(-9.3f, -6.4f),
        };
        static Stop S(float x, float z, float wait = 0f, bool run = false, bool film = false) => new Stop { X = x, Z = z, Wait = wait, Run = run, Film = film };

        public const float Stride = 2.3f, Sprint = 4.2f, Radius = 0.34f;
        int leg = 1; float waited, rivalTurn; float filmed; bool filming, challenged; float fall, high; Vector2 basis; float basisYaw; bool holding;
        public int Leg => leg;

        public Session(Stage stage = null)
        {
            Scene.Stage = stage ?? Stage.Market(); Director = new Director(Scene);
            Restart();
        }

        static Actor At(float x, float z, float yaw, float y = 0f) => new Actor { Feet = new Vector3(x, y, z), Yaw = yaw };

        public void Restart()
        {
            Hero = At(Route[0].X, Route[0].Z, 75f); Friend = At(0.55f, -5.75f, -55f); Cook = At(-0.75f, -4.65f, 140f); Rival = At(4.7f, -6f, -100f);
            leg = 1; waited = 0f; Time = 0f; Loops = 0; filming = false; challenged = false; Auto = true; Cinematic = false; holding = false; high = 0f; fall = 0f;
            Director.Reset(); Tell(); 
        }

        void Tell()
        {
            Scene.Hero = Hero; Scene.Rival = Rival; Scene.Group[0] = Hero; Scene.Group[1] = Friend; Scene.Group[2] = Cook;
            Director.Cinema.A = Cook; Director.Cinema.B = Friend;
        }

        /// <summary> Sends the autopilot on from the stop nearest to the courier </summary>
        public void Resume()
        {
            float best = float.MaxValue;
            for (int i = 0; i < Route.Length; i++)
            {
                var p = new Vector3(Route[i].X, 0f, Route[i].Z); var feet = new Vector3(Hero.Feet.x, 0f, Hero.Feet.z);
                float far = (p - feet).magnitude;
                if (far < best && Scene.Stage.Sees(Hero.Head, new Vector3(Route[i].X, Hero.Feet.y + 1.3f, Route[i].Z))) { best = far; leg = i; }
            }
            Auto = true; waited = 0f;
        }

        public void Step(Pad pad, float dt)
        {
            Time += dt; Said = Cue.None;
            var wish = Vector3.zero; bool run = pad.Run;
            if (pad.Stick.sqrMagnitude > 0.01f) Auto = false;
            if (Auto)
            {
                var stop = Route[leg]; var to = new Vector3(stop.X - Hero.Feet.x, 0f, stop.Z - Hero.Feet.z); float far = to.magnitude;
                if (far < 0.25f)
                {
                    waited += dt;
                    if (stop.Film && waited > 3.5f && !filming && filmed < 0.5f) { filming = true; Cinematic = true; }
                    if (filming && Director.Cinema.Done) { filming = false; Cinematic = false; filmed = 1f; }
                    if (waited >= stop.Wait && !filming) { leg = (leg + 1) % Route.Length; waited = 0f; if (leg == 1) { Loops++; filmed = 0f; } }
                }
                else { wish = to / far * Mathf.Min(1f, 0.35f + far); run = stop.Run; }
                holding = false;
            }
            else
            {
                filming = false;
                // the stick is read against the camera; after a change the old reading holds until the stick moves
                if (!holding || (pad.Stick - basis).sqrMagnitude > 0.04f) { basis = pad.Stick; basisYaw = Director.Clean.Yaw; holding = true; }
                else if (Director.Live != null && (Director.Live.Id == Cam.Orbit || Director.Live.Id == Cam.First)) basisYaw = Director.Clean.Yaw;
                var stick = Vector2.ClampMagnitude(pad.Stick, 1f);
                wish = Mathq.Axis(Vector3.up, basisYaw) * new Vector3(stick.x, 0f, stick.y);
                if (stick.sqrMagnitude < 0.01f) holding = false;
            }
            Running = run && wish.sqrMagnitude > 0.2f;
            var target = wish * (Running ? Sprint : Stride);
            var flat = new Vector3(Hero.Velocity.x, 0f, Hero.Velocity.z);
            flat = Vector3.MoveTowards(flat, target, 9f * dt);
            var was = Hero.Feet; var moved = Scene.Stage.Walk(was, flat * dt, Radius);
            // up steps smoothly, down them falling
            float y = was.y;
            if (moved.y > y) { y = Mathf.Min(moved.y, y + Mathf.Max(1.6f, (moved.y - y) * 9f) * dt); fall = 0f; }
            else if (moved.y < y) { fall += 14f * dt; y = Mathf.Max(moved.y, y - fall * dt); if (y <= moved.y) { if (fall > 3.2f) { Said = Cue.Landing; Director.Shake.Add(0.45f); } fall = 0f; } }
            moved.y = y;
            Hero.Feet = moved; Hero.Velocity = dt > 0f ? new Vector3((moved.x - was.x) / dt, 0f, (moved.z - was.z) / dt) : flat;
            if (wish.sqrMagnitude > 0.01f) Hero.Yaw = Mathf.MoveTowardsAngle(Hero.Yaw, Mathq.Yaw(wish), 420f * dt);

            // The others turn to whoever they talk to
            bool talk = Cinematic || Director.Live != null && Director.Live.Id == Cam.Group;
            Friend.Yaw = Mathf.MoveTowardsAngle(Friend.Yaw, Mathq.Yaw((Cinematic ? Cook.Feet : Hero.Feet) - Friend.Feet), 150f * dt);
            Cook.Yaw = Mathf.MoveTowardsAngle(Cook.Yaw, talk ? Mathq.Yaw(Friend.Feet - Cook.Feet) : 180f, 150f * dt);
            var toHero = Hero.Feet - Rival.Feet; if (toHero.sqrMagnitude < 25f && toHero.sqrMagnitude > 0.1f) Rival.Yaw = Mathf.MoveTowardsAngle(Rival.Yaw, Mathq.Yaw(toHero), 200f * dt);
            Tell();

            // The rival's challenge: a dolly zoom the first time, a cracker now and then
            bool locked = Director.Live != null && Director.Live.Id == Cam.Lock;
            if (locked && !challenged) { challenged = true; Director.Dolly(); Said = Cue.Challenge; }
            if (!locked && toHero.sqrMagnitude > 36f) challenged = false;
            if (locked) { rivalTurn += dt; if (rivalTurn > 3.6f) { rivalTurn = 0f; Said = Cue.Cracker; Director.Shake.Add(0.7f); } } else rivalTurn = 1.5f;

            Scene.LookX = pad.LookX; Scene.LookY = pad.LookY;
            if (Cinematic) Director.Forced = Cam.Cine; else if (Director.Forced == Cam.Cine) Director.Forced = null;
            Director.Step(dt, Running);
        }
    }
}
