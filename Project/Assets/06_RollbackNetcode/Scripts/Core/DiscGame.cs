// Miguel Rodríguez Gallego
using System;

namespace Gameplay.RollbackNetcode
{
    /// <summary> What a player presses in one tick. It is the only thing that ever crosses the network. </summary>
    [Flags]
    public enum Buttons : byte
    {
        None = 0,
        Left = 1,
        Right = 2,
        Down = 4,
        Up = 8,
        Dash = 16,
    }

    public struct Body
    {
        public Fix2 Position, Velocity;
    }

    /// <summary> The whole game. A plain value: saving it is copying it, and there is nothing else to restore. </summary>
    public struct GameState
    {
        public int Tick;
        public Body A, B, Ball;
        public int CooldownA, CooldownB, ScoreA, ScoreB;

        /// <summary> Ticks left before the ball is in play again after a goal </summary>
        public int Pause;

        public uint Checksum()
        {
            ulong h = 14695981039346656037UL;
            Mix(ref h, Tick);
            Mix(ref h, A);
            Mix(ref h, B);
            Mix(ref h, Ball);
            Mix(ref h, CooldownA);
            Mix(ref h, CooldownB);
            Mix(ref h, ScoreA);
            Mix(ref h, ScoreB);
            Mix(ref h, Pause);
            return (uint)(h ^ (h >> 32));
        }

        static void Mix(ref ulong h, in Body body)
        {
            Mix(ref h, body.Position.X.Raw);
            Mix(ref h, body.Position.Y.Raw);
            Mix(ref h, body.Velocity.X.Raw);
            Mix(ref h, body.Velocity.Y.Raw);
        }

        static void Mix(ref ulong h, long value) => h = unchecked((h ^ (ulong)value) * 1099511628211UL);
    }

    /// <summary>
    ///     A small game for two: each pushes a disc about and tries to knock the ball into the other's goal. It is
    ///     one function of the state and the two inputs, with no clock, no random numbers and no floats.
    /// </summary>
    public static class DiscGame
    {
        public const int TicksPerSecond = 60, DashCooldown = 50, PauseAfterGoal = 50;

        public static readonly Fix HalfWidth = 8, HalfHeight = 4, HalfGoal = Fix.Ratio(3, 2);
        public static readonly Fix PlayerRadius = Fix.Ratio(3, 5), BallRadius = Fix.Ratio(2, 5);

        static readonly Fix Push = Fix.Ratio(11, 1000), DashPush = Fix.Ratio(26, 100), Diagonal = Fix.Ratio(7071, 10000);
        static readonly Fix PlayerDrag = Fix.Ratio(94, 100), BallDrag = Fix.Ratio(992, 1000), Bounce = Fix.Ratio(85, 100);
        static readonly Fix PlayerLightness = 1, BallLightness = 3;

        public static GameState Start()
        {
            var s = new GameState { Pause = PauseAfterGoal };
            Place(ref s);
            return s;
        }

        static void Place(ref GameState s)
        {
            s.A = new Body { Position = new Fix2(-5, 0) };
            s.B = new Body { Position = new Fix2(5, 0) };
            s.Ball = new Body { Position = new Fix2(0, 0) };
        }

        public static void Step(ref GameState s, Buttons a, Buttons b)
        {
            s.Tick++;
            if (s.Pause > 0 && --s.Pause == 0) Place(ref s);
            Drive(ref s.A, ref s.CooldownA, a);
            Drive(ref s.B, ref s.CooldownB, b);
            s.Ball.Velocity *= BallDrag;
            s.Ball.Position += s.Ball.Velocity;

            Collide(ref s.A, PlayerRadius, PlayerLightness, ref s.B, PlayerRadius, PlayerLightness);
            Collide(ref s.A, PlayerRadius, PlayerLightness, ref s.Ball, BallRadius, BallLightness);
            Collide(ref s.B, PlayerRadius, PlayerLightness, ref s.Ball, BallRadius, BallLightness);

            KeepInside(ref s.A, PlayerRadius, false);
            KeepInside(ref s.B, PlayerRadius, false);
            KeepInside(ref s.Ball, BallRadius, true);

            if (s.Pause == 0 && Fix.Abs(s.Ball.Position.X) > HalfWidth + BallRadius)
            {
                if (s.Ball.Position.X > Fix.Zero) s.ScoreA++;
                else s.ScoreB++;
                s.Pause = PauseAfterGoal;
            }
        }

        static void Drive(ref Body body, ref int cooldown, Buttons buttons)
        {
            int x = ((buttons & Buttons.Right) != 0 ? 1 : 0) - ((buttons & Buttons.Left) != 0 ? 1 : 0);
            int y = ((buttons & Buttons.Up) != 0 ? 1 : 0) - ((buttons & Buttons.Down) != 0 ? 1 : 0);
            var direction = new Fix2(x, y);
            if (x != 0 && y != 0) direction *= Diagonal;
            body.Velocity += direction * Push;
            if (cooldown > 0) cooldown--;
            else if ((buttons & Buttons.Dash) != 0 && (x != 0 || y != 0))
            {
                body.Velocity += direction * DashPush;
                cooldown = DashCooldown;
            }
            body.Velocity *= PlayerDrag;
            body.Position += body.Velocity;
        }

        static void Collide(ref Body a, Fix radiusA, Fix lightnessA, ref Body b, Fix radiusB, Fix lightnessB)
        {
            var between = b.Position - a.Position;
            var distance = between.Length;
            var overlap = radiusA + radiusB - distance;
            if (overlap <= Fix.Zero) return;
            var normal = distance.Raw > 16 ? new Fix2(between.X / distance, between.Y / distance) : new Fix2(1, 0);
            var total = lightnessA + lightnessB;
            a.Position -= normal * (overlap * lightnessA / total);
            b.Position += normal * (overlap * lightnessB / total);
            var closing = Fix2.Dot(b.Velocity - a.Velocity, normal);
            if (closing >= Fix.Zero) return;
            var impulse = -(Fix.One + Bounce) * closing / total;
            a.Velocity -= normal * (impulse * lightnessA);
            b.Velocity += normal * (impulse * lightnessB);
        }

        static void KeepInside(ref Body body, Fix radius, bool goals)
        {
            var top = HalfHeight - radius;
            bool inMouth = goals && Fix.Abs(body.Position.X) > HalfWidth - radius && Fix.Abs(body.Position.Y) < HalfGoal;
            if (inMouth)
            {
                // Between the posts there is no end wall, but the net closes 1.2 m behind the line
                top = HalfGoal - Fix.Ratio(1, 100);
                Limit(ref body.Position.X, ref body.Velocity.X, HalfWidth + Fix.Ratio(12, 10) - radius);
            }
            else Limit(ref body.Position.X, ref body.Velocity.X, HalfWidth - radius);
            Limit(ref body.Position.Y, ref body.Velocity.Y, top);
        }

        static void Limit(ref Fix position, ref Fix velocity, Fix limit)
        {
            if (position > limit)
            {
                position = limit;
                if (velocity > Fix.Zero) velocity = -velocity * Bounce;
            }
            else if (position < -limit)
            {
                position = -limit;
                if (velocity < Fix.Zero) velocity = -velocity * Bounce;
            }
        }
    }
}
