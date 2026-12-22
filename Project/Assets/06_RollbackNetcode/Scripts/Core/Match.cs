// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace Gameplay.RollbackNetcode
{
    /// <summary> Two machines, each with its own clock, and the wire between them </summary>
    public sealed class Match
    {
        public readonly Machine[] Machines = { new Machine(0), new Machine(1) };
        public readonly Wire Wire;

        /// <summary> How much faster the second machine's clock runs (0.01 = 1 %) </summary>
        public float Drift = 0.002f;

        /// <summary> Who plays: given the machine, returns the buttons held now </summary>
        public readonly Func<Machine, Buttons>[] Players = new Func<Machine, Buttons>[2];

        /// <summary> Called after each beat: machine, and whether its game moved on </summary>
        public Action<Machine, bool> Beaten;

        readonly double[] owed = new double[2];
        readonly List<Packet> mail = new List<Packet>();

        const double TickLength = 1000.0 / DiscGame.TicksPerSecond, Slice = 1.0;

        /// <param name="startGap"> Milliseconds the second machine starts late </param>
        public Match(int seed, double startGap = 0)
        {
            Wire = new Wire(seed);
            owed[1] = -startGap;
        }

        /// <summary> How far each machine is into its next tick, 0 to 1, to draw in between </summary>
        public float Fraction(int machine) => (float)Math.Clamp(owed[machine] / TickLength, 0.0, 1.0);

        /// <summary> Lets time pass, in slices of a millisecond so that arrivals and beats happen in their order </summary>
        public void Advance(double milliseconds)
        {
            for (double left = milliseconds; left > 1e-9; left -= Slice)
            {
                double dt = Math.Min(Slice, left);
                Wire.Advance(dt);
                for (int i = 0; i < 2; i++)
                {
                    var machine = Machines[i];
                    owed[i] += dt * (i == 1 ? 1.0 + Drift : 1.0);
                    if (owed[i] < TickLength) continue;
                    owed[i] -= TickLength;
                    Wire.Receive(i, mail);
                    foreach (var packet in mail) machine.Hear(packet, Wire.Now);
                    bool moved = machine.Beat(Players[i] != null ? Players[i](machine) : Buttons.None, Wire.Now);
                    Wire.Send(machine.Speak(Wire.Now));
                    Beaten?.Invoke(machine, moved);
                }
            }
        }
    }

    /// <summary>
    ///     A simple player: gets behind the ball and drives it at the goal. It looks at the game on its own machine,
    ///     guesses included, and changes its mind a few times a second, like a person.
    /// </summary>
    public sealed class Bot
    {
        readonly Random random;
        Buttons held;
        int until, sameSince, backingUntil;
        float aim;
        UnityEngine.Vector2 seen;

        public Bot(int seed) => random = new Random(seed);

        public Buttons Think(Machine machine)
        {
            var s = machine.State;
            // The game may stand still while waiting for the other: count its ticks, not the calls
            if (s.Tick < until) return held & ~Buttons.Dash;
            until = s.Tick + 5 + random.Next(8);
            if (random.Next(6) == 0) aim = (float)random.NextDouble() * 2.4f - 1.2f;

            float side = machine.Player == 0 ? 1f : -1f;
            var me = (machine.Player == 0 ? s.A : s.B).Position.ToVector2();
            var ball = s.Ball.Position.ToVector2() + s.Ball.Velocity.ToVector2() * 8f;
            var goal = new UnityEngine.Vector2(8.4f * side, aim);
            var shot = (goal - ball).normalized;
            var behind = ball - shot * 1.15f;
            bool ready = UnityEngine.Vector2.Dot((ball - me).normalized, shot) > 0.8f;
            var target = ready ? ball + shot : behind;
            // Coming back from the wrong side it goes round the ball, not through it
            if (!ready && (me.x - ball.x) * side > -0.4f) target.y += me.y > ball.y ? 1.4f : -1.4f;
            if (s.Pause > 0) target = new UnityEngine.Vector2(-5f * side, 0f);

            // Both pushing the ball against each other goes on for ever: after a while, back off and come again
            var place = s.Ball.Position.ToVector2();
            if ((place - seen).magnitude > 0.8f || s.Pause > 0)
            {
                seen = place;
                sameSince = s.Tick;
            }
            else if (s.Tick - sameSince > 80)
            {
                sameSince = s.Tick;
                backingUntil = s.Tick + 20 + random.Next(40);
                aim = (float)random.NextDouble() * 6f - 3f;
            }
            if (s.Tick < backingUntil) target = new UnityEngine.Vector2(place.x - 3f * side, aim);

            var way = target - me;
            held = Buttons.None;
            if (way.x > 0.25f) held |= Buttons.Right;
            if (way.x < -0.25f) held |= Buttons.Left;
            if (way.y > 0.25f) held |= Buttons.Up;
            if (way.y < -0.25f) held |= Buttons.Down;
            bool dash = s.Pause == 0 && (ready && (ball - me).magnitude < 2.6f || way.magnitude > 5f) && random.Next(3) == 0;
            return dash ? held | Buttons.Dash : held;
        }
    }
}
