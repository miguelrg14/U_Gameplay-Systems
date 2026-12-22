// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;

namespace Gameplay.Abilities
{
    /// <summary>
    ///     A label with a family: whoever is State.Stunned is also State. Rules ask for tags instead of for each effect
    ///     by name, so a new effect works with the old rules without touching them
    /// </summary>
    public readonly struct Tag : IEquatable<Tag>
    {
        static readonly List<string> names = new List<string> { "" };
        static readonly List<int> parents = new List<int> { 0 };
        static readonly Dictionary<string, int> ids = new Dictionary<string, int>();

        public readonly int Id;

        Tag(int id) => Id = id;

        public static Tag Of(string name)
        {
            lock (names)
            {
                if (ids.TryGetValue(name, out int id)) return new Tag(id);
                int dot = name.LastIndexOf('.');
                int parent = dot < 0 ? 0 : Of(name.Substring(0, dot)).Id;
                names.Add(name);
                parents.Add(parent);
                ids[name] = names.Count - 1;
                return new Tag(names.Count - 1);
            }
        }

        public Tag Parent => new Tag(parents[Id]);
        public bool Exists => Id != 0;

        /// <summary> The same tag or one of its family </summary>
        public bool Is(Tag family)
        {
            for (var t = this; t.Exists; t = t.Parent)
                if (t.Id == family.Id) return true;
            return false;
        }

        public bool Equals(Tag other) => Id == other.Id;
        public override bool Equals(object other) => other is Tag t && Equals(t);
        public override int GetHashCode() => Id;
        public override string ToString() => names[Id];
    }

    /// <summary> How many times each tag is held: two stuns at once, and the first to end does not free anyone </summary>
    public sealed class TagCounts
    {
        readonly Dictionary<int, int> counts = new Dictionary<int, int>();
        public readonly List<Tag> Held = new List<Tag>();

        public bool Has(Tag tag) => counts.TryGetValue(tag.Id, out int n) && n > 0;

        public bool HasAny(Tag[] tags)
        {
            foreach (var tag in tags)
                if (Has(tag)) return true;
            return false;
        }

        public void Change(Tag[] tags, int by)
        {
            foreach (var tag in tags)
            {
                bool had = Has(tag);
                // Its whole family is counted too: asking for the family is then a single look
                for (var t = tag; t.Exists; t = t.Parent)
                {
                    counts.TryGetValue(t.Id, out int n);
                    counts[t.Id] = n + by;
                }
                if (!had && Has(tag)) Held.Add(tag);
                if (had && !Has(tag)) Held.Remove(tag);
            }
        }
    }
}
