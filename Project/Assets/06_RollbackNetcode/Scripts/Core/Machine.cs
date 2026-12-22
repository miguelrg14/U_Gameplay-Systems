// Miguel Rodríguez Gallego
using System;
using UnityEngine;

namespace Gameplay.RollbackNetcode
{
    /// <summary> What a machine does about the inputs of the other player, which always arrive late </summary>
    public enum Strategy
    {
        /// <summary> Lockstep: no tick is played until both inputs are in </summary>
        Wait,

        /// <summary> Play on with a guess and never look back </summary>
        GuessOnly,

        /// <summary> Play on with a guess, and when it was wrong go back and play those ticks again </summary>
        Rollback,
    }

    /// <summary> How the other player's input for a tick was found out </summary>
    public enum Fate : byte
    {
        Empty,
        KnownInTime,
        Guessed,
        GuessedRight,
        GuessedWrong,
    }

    /// <summary>
    ///     One player's computer: its own copy of the game, its own clock, and what it knows about the other's inputs.
    ///     The two only ever talk through <see cref="Wire"/>.
    /// </summary>
    public sealed class Machine
    {
        /// <summary> Ticks remembered. Far more than are ever played again. </summary>
        public const int Memory = 256;

        const int CheckEvery = 20;

        public readonly int Player;
        public Strategy Strategy = Strategy.Rollback;

        /// <summary> Ticks between pressing a button and its effect: hides that much latency from the other player </summary>
        public int InputDelay = 2;

        /// <summary> Most ticks it plays on guesses before it stops to wait </summary>
        public int MaxGuess = 12;

        /// <summary> Slows down when it is ahead of the other machine, so that both share the guessing </summary>
        public bool KeepInStep = true;

        public GameState State { get; private set; }

        /// <summary> The state one tick earlier, to draw in between </summary>
        public GameState Previous => State.Tick > 0 ? saved[(State.Tick - 1) % Memory] : State;

        /// <summary> Last tick of the other's inputs known without gaps </summary>
        public int Known { get; private set; } = -1;

        /// <summary> States up to this tick will not change any more </summary>
        public int Confirmed => Math.Min(State.Tick, Known + 1);

        // What happened, for the panel
        public int Rollbacks { get; private set; }
        public int TicksReplayed { get; private set; }
        public int DeepestRollback { get; private set; }
        public int LastRollback { get; private set; }
        public int Stalls { get; private set; }
        public int StepWaits { get; private set; }
        public int GuessesRight { get; private set; }
        public int GuessesWrong { get; private set; }
        public double Ping { get; private set; }

        /// <summary> Ticks it thinks it is ahead of the other machine </summary>
        public float Lead { get; private set; }

        /// <summary> First tick at which the two games were found to differ, or -1 </summary>
        public int DesyncAt { get; private set; } = -1;
        public int ChecksPassed { get; private set; }

        /// <summary> How far each body jumped in the last correction (A, B, ball); whoever draws takes them and smooths them out </summary>
        public readonly Vector2[] Jumps = new Vector2[3];

        readonly GameState[] saved = new GameState[Memory];
        readonly Buttons[] mine = new Buttons[Memory], theirs = new Buttons[Memory], used = new Buttons[Memory];
        readonly Fate[] fates = new Fate[Memory];

        int lastMine = -1, acked = -1, firstWrong = int.MaxValue, theirTick, sinceStepWait;
        float theirLead;
        double theirTickAt, lastHeard = -1, lastHeardAt;
        int checkTick = -1;
        uint checkSum;

        public Machine(int player)
        {
            Player = player;
            State = DiscGame.Start();
        }

        public Fate FateOf(int tick) => tick < 0 || tick >= State.Tick || tick < State.Tick - Memory + 1 ? Fate.Empty : fates[tick % Memory];
        public Buttons MineAt(int tick) => mine[tick % Memory];
        public Buttons TheirsAt(int tick) => used[tick % Memory];
        public GameState StateAt(int tick) => tick == State.Tick ? State : saved[tick % Memory];

        // ------------------------------------------------------------------ network

        public void Hear(Packet packet, double now)
        {
            acked = Math.Max(acked, packet.Ack);
            if (packet.SentAt > lastHeard)
            {
                lastHeard = packet.SentAt;
                lastHeardAt = now;
                theirTick = packet.SenderTick;
                theirTickAt = now;
                theirLead = packet.SenderLead;
            }
            if (packet.Echo >= 0)
            {
                double sample = now - packet.Echo;
                Ping = Ping <= 0 ? sample : Ping + (sample - Ping) * 0.05;
            }
            for (int i = 0; i < packet.Inputs.Length; i++)
            {
                int tick = packet.FirstTick + i;
                if (tick != Known + 1) continue; // already known; a gap can't happen, since it repeats all that is unacknowledged
                Known = tick;
                theirs[tick % Memory] = packet.Inputs[i];
                if (tick >= State.Tick) continue;
                bool right = used[tick % Memory] == packet.Inputs[i];
                fates[tick % Memory] = right ? Fate.GuessedRight : Fate.GuessedWrong;
                if (right) GuessesRight++;
                else
                {
                    GuessesWrong++;
                    firstWrong = Math.Min(firstWrong, tick);
                }
            }
            if (packet.CheckTick > checkTick)
            {
                checkTick = packet.CheckTick;
                checkSum = packet.Checksum;
            }
        }

        public Packet Speak(double now)
        {
            int first = Math.Max(acked + 1, lastMine - Memory / 2);
            var inputs = new Buttons[Math.Max(0, lastMine - first + 1)];
            for (int i = 0; i < inputs.Length; i++) inputs[i] = mine[(first + i) % Memory];
            int check = Math.Max(0, Confirmed / CheckEvery * CheckEvery);
            return new Packet
            {
                From = Player,
                FirstTick = first,
                Inputs = inputs,
                Ack = Known,
                SenderTick = State.Tick,
                SenderLead = Lead,
                // Corrected by the time it was held here, so the ping is only the time on the wire
                Echo = lastHeard < 0 ? -1 : lastHeard + (now - lastHeardAt),
                CheckTick = check,
                Checksum = StateAt(check).Checksum(),
            };
        }

        // ------------------------------------------------------------------ simulation

        /// <summary> One beat of this machine's clock. True if the game moved on a tick, false if it had to wait. </summary>
        public bool Beat(Buttons pressed, double now)
        {
            if (firstWrong < State.Tick && Strategy == Strategy.Rollback) Replay();
            firstWrong = int.MaxValue;
            Compare();

            double tickLength = 1000.0 / DiscGame.TicksPerSecond;
            if (lastHeard >= 0)
            {
                // Smoothed: one packet that took longer than usual is no reason to slow down
                float lead = (float)(State.Tick - (theirTick + (now - theirTickAt + Ping / 2.0) / tickLength));
                Lead += (lead - Lead) * 0.05f;
            }
            sinceStepWait++;
            // Each sees the other as behind by the same latency error, so half the difference is what is really between them.
            // A small lead is corrected calmly; a big one, at most one tick in ten, so it isn't noticed
            float apart = (Lead - theirLead) / 2f;
            if (KeepInStep && apart > 1f && sinceStepWait > (apart > 2.5f ? 10 : 60))
            {
                sinceStepWait = 0;
                Lead -= 1f;
                StepWaits++;
                return false;
            }

            int guessing = State.Tick - Known - 1;
            if (guessing >= (Strategy == Strategy.Wait ? 0 : MaxGuess) && Known < State.Tick)
            {
                // Before the first inputs can have arrived, the delayed ones are known to be empty
                Press(pressed);
                Stalls++;
                return false;
            }
            Press(pressed);
            Play();
            return true;
        }

        void Press(Buttons pressed)
        {
            // A change of the delay leaves a gap to fill, or ticks already decided
            while (lastMine < State.Tick + InputDelay)
            {
                lastMine++;
                mine[lastMine % Memory] = pressed;
            }
        }

        void Play()
        {
            int tick = State.Tick, slot = tick % Memory;
            bool known = tick <= Known;
            // The best cheap guess: people hold buttons far longer than a tick, so the other is doing what it did
            var other = known ? theirs[slot] : Known >= 0 ? theirs[Known % Memory] & ~Buttons.Dash : Buttons.None;
            if (known)
            {
                if (fates[slot] == Fate.Empty || saved[slot].Tick != tick) fates[slot] = Fate.KnownInTime;
            }
            else fates[slot] = Fate.Guessed;
            used[slot] = other;
            var next = State;
            saved[slot] = next;
            DiscGame.Step(ref next, Player == 0 ? mine[slot] : other, Player == 0 ? other : mine[slot]);
            State = next;
        }

        void Replay()
        {
            var before = State;
            int depth = State.Tick - firstWrong;
            State = saved[firstWrong % Memory];
            while (State.Tick < before.Tick) Play();
            Rollbacks++;
            TicksReplayed += depth;
            LastRollback = depth;
            DeepestRollback = Math.Max(DeepestRollback, depth);
            if (before.Pause > 0 != State.Pause > 0) return; // a goal came or went: no jump to smooth
            Jumps[0] += (before.A.Position - State.A.Position).ToVector2();
            Jumps[1] += (before.B.Position - State.B.Position).ToVector2();
            Jumps[2] += (before.Ball.Position - State.Ball.Position).ToVector2();
        }

        /// <summary> Checks the other's fingerprint once this machine is sure of the same tick </summary>
        void Compare()
        {
            if (checkTick < 0 || checkTick > Confirmed || checkTick <= State.Tick - Memory + 1) return;
            if (StateAt(checkTick).Checksum() == checkSum) ChecksPassed++;
            else if (DesyncAt < 0) DesyncAt = checkTick;
            checkTick = -1;
        }
    }
}
