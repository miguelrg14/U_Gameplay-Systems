// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace Gameplay.RollbackNetcode
{
    /// <summary>
    ///     What one machine sends each tick. It repeats every input the other has not acknowledged, so a lost
    ///     packet costs nothing: the next one carries the same news.
    /// </summary>
    public sealed class Packet
    {
        public int From;
        public int FirstTick;
        public Buttons[] Inputs;

        /// <summary> Last tick of the receiver's inputs that the sender has </summary>
        public int Ack;

        /// <summary> Where the sender is, and how far ahead of the receiver it believes it is, to keep both in step </summary>
        public int SenderTick;
        public float SenderLead;

        /// <summary> When it was sent, and the latest time received from the other with how long it was held: gives the ping </summary>
        public double SentAt, Echo;

        /// <summary> Fingerprint of a tick that will never change again, to find out if the two games are still the same </summary>
        public int CheckTick;
        public uint Checksum;

        public double ArrivesAt;
        public bool Lost;

        /// <summary> Bytes it would take: 24 of numbers and one per input </summary>
        public int Bytes => 24 + Inputs.Length;
    }

    /// <summary> A pretend network between the two machines: it delays packets, shuffles them and loses some </summary>
    public sealed class Wire
    {
        /// <summary> Milliseconds each way, how much it varies up or down, and the share of packets that never arrive </summary>
        public float Latency = 60f, Jitter = 10f, Loss = 0.05f;

        public double Now { get; private set; }
        public int Sent { get; private set; }
        public int Lost { get; private set; }
        public long Bytes { get; private set; }

        readonly List<Packet> flying = new List<Packet>();
        readonly Random random;

        public Wire(int seed) => random = new Random(seed);

        /// <summary> Packets on their way, the ones that will be lost included (for drawing) </summary>
        public IReadOnlyList<Packet> Flying => flying;

        public void Send(Packet packet)
        {
            packet.SentAt = Now;
            packet.ArrivesAt = Now + Math.Max(0.0, Latency + (random.NextDouble() * 2.0 - 1.0) * Jitter);
            packet.Lost = random.NextDouble() < Loss;
            Sent++;
            Bytes += packet.Bytes;
            if (packet.Lost) Lost++;
            flying.Add(packet);
        }

        public void Advance(double milliseconds) => Now += milliseconds;

        /// <summary> Hands over what has arrived for a machine, in order of arrival, which may not be the order it was sent </summary>
        public void Receive(int machine, List<Packet> into)
        {
            into.Clear();
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                var packet = flying[i];
                if (packet.From == machine || packet.ArrivesAt > Now) continue;
                flying.RemoveAt(i);
                if (!packet.Lost) into.Add(packet);
            }
            into.Sort((a, b) => a.ArrivesAt.CompareTo(b.ArrivesAt));
        }
    }
}
