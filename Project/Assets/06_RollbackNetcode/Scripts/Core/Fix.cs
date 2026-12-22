// Miguel Rodríguez Gallego
using System;

namespace Gameplay.RollbackNetcode
{
    /// <summary>
    ///     A number with 16 bits of fraction kept in an integer. Floating point may round differently on another
    ///     processor or compiler, and one different bit is enough for two machines to end up in different games;
    ///     integers give the same answer everywhere.
    /// </summary>
    public readonly struct Fix : IEquatable<Fix>, IComparable<Fix>
    {
        public const int Bits = 16;
        public readonly long Raw;

        Fix(long raw) => Raw = raw;

        public static Fix FromRaw(long raw) => new Fix(raw);

        /// <summary> A constant written as a fraction, so that no float takes part even when loading it </summary>
        public static Fix Ratio(int a, int b) => new Fix(((long)a << Bits) / b);

        public static readonly Fix Zero = new Fix(0), One = new Fix(1L << Bits);

        public static implicit operator Fix(int value) => new Fix((long)value << Bits);

        /// <summary> For drawing only: nothing of the simulation may come back from a float </summary>
        public float ToFloat() => Raw / 65536f;

        public static Fix operator +(Fix a, Fix b) => new Fix(a.Raw + b.Raw);
        public static Fix operator -(Fix a, Fix b) => new Fix(a.Raw - b.Raw);
        public static Fix operator -(Fix a) => new Fix(-a.Raw);
        public static Fix operator *(Fix a, Fix b) => new Fix((a.Raw * b.Raw) >> Bits);
        public static Fix operator /(Fix a, Fix b) => new Fix((a.Raw << Bits) / b.Raw);
        public static bool operator <(Fix a, Fix b) => a.Raw < b.Raw;
        public static bool operator >(Fix a, Fix b) => a.Raw > b.Raw;
        public static bool operator <=(Fix a, Fix b) => a.Raw <= b.Raw;
        public static bool operator >=(Fix a, Fix b) => a.Raw >= b.Raw;
        public static bool operator ==(Fix a, Fix b) => a.Raw == b.Raw;
        public static bool operator !=(Fix a, Fix b) => a.Raw != b.Raw;

        public static Fix Abs(Fix a) => a.Raw < 0 ? new Fix(-a.Raw) : a;

        /// <summary> Square root, digit by digit in base 4: exact to the last bit, rounded down </summary>
        public static Fix Sqrt(Fix a)
        {
            if (a.Raw <= 0) return Zero;
            ulong n = (ulong)a.Raw << Bits, root = 0, bit = 1UL << 62;
            while (bit > n) bit >>= 2;
            while (bit != 0)
            {
                if (n >= root + bit)
                {
                    n -= root + bit;
                    root = (root >> 1) + bit;
                }
                else root >>= 1;
                bit >>= 2;
            }
            return new Fix((long)root);
        }

        public bool Equals(Fix other) => Raw == other.Raw;
        public override bool Equals(object obj) => obj is Fix other && Raw == other.Raw;
        public override int GetHashCode() => Raw.GetHashCode();
        public int CompareTo(Fix other) => Raw.CompareTo(other.Raw);
        public override string ToString() => ToFloat().ToString("0.####");
    }

    public struct Fix2
    {
        public Fix X, Y;

        public Fix2(Fix x, Fix y)
        {
            X = x;
            Y = y;
        }

        public static Fix2 operator +(Fix2 a, Fix2 b) => new Fix2(a.X + b.X, a.Y + b.Y);
        public static Fix2 operator -(Fix2 a, Fix2 b) => new Fix2(a.X - b.X, a.Y - b.Y);
        public static Fix2 operator *(Fix2 a, Fix k) => new Fix2(a.X * k, a.Y * k);
        public static Fix Dot(Fix2 a, Fix2 b) => a.X * b.X + a.Y * b.Y;
        public Fix Length => Fix.Sqrt(Dot(this, this));
        public UnityEngine.Vector2 ToVector2() => new UnityEngine.Vector2(X.ToFloat(), Y.ToFloat());
    }
}
