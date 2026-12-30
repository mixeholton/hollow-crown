using System;
using System.Collections.Generic;
using System.Globalization;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Setup;

namespace HollowCrown.Client
{
    /// <summary>What one ability of one enemy did to the player, or its attacks.</summary>
    public struct RecapPart
    {
        /// <summary>The ability, whose picture stands with it; <see cref="RecapHud.Attack"/> for attacks; "" for what found no place of its own.</summary>
        public string Ability;
        public string Name;
        public int Amount;
        public int Hits;
        /// <summary>The killing blow was one of these.</summary>
        public bool Killed;
    }

    /// <summary>One who hurt the player, all kinds alike together: three bowmen are one.</summary>
    public struct RecapSource
    {
        public string Name;
        public int Amount;
        /// <summary>Of all the damage told, 0 to 1.</summary>
        public float Share;
        /// <summary>Its parts are these of <see cref="RecapHud.Part"/>, the most harmful first.</summary>
        public int First, Count;
    }

    /// <summary>
    /// The death recap as the player sees it (M10), from the server's <see cref="DeathRecap"/>: who did how much and with
    /// what, the most harmful first, how long it took, and what would have helped against most of it. It stands as long as the player
    /// is dead. All of it is put into words once, when it comes; a frame without news allocates nothing.
    /// </summary>
    public sealed class RecapHud
    {
        /// <summary>As many are named; the rest are one, <see cref="Others"/>.</summary>
        public const int MaxSources = 4, MaxParts = 5;
        /// <summary>What an attack has its picture under.</summary>
        public const string Attack = "attack";
        /// <summary>This much of the damage being of one type is worth telling.</summary>
        public const float Mostly = 0.65f;
        public const string Attacks = "Attacks", Others = "Others";

        private readonly string[] _names, _killers, _abilities;
        /// <summary>The first of all that have this one's name: Bulwarks of every tier are one.</summary>
        private readonly int[] _alike;
        private readonly WireContent _wire;
        private readonly RecapSource[] _sources = new RecapSource[MaxSources + 1];
        private readonly List<RecapPart> _parts = new List<RecapPart>();
        private DeathRecap? _told;
        private uint _livedAt;

        public RecapHud(GameContent content, WireContent wire)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            _wire = wire ?? throw new ArgumentNullException(nameof(wire));
            _names = new string[wire.ArchetypeCount];
            _killers = new string[wire.ArchetypeCount];
            for (int i = 0; i < _names.Length; i++)
            {
                string id = wire.Archetype(i);
                _names[i] = i == 0 ? Others : id.StartsWith("bulwark.", StringComparison.Ordinal) ? "Bulwark" : HudText.Name(id);
                _killers[i] = ("AEIOU".IndexOf(_names[i][0]) >= 0 ? "an " : "a ") + _names[i];
            }
            for (int i = 0; i < content.Claimants.Count; i++)
            {
                int at = wire.ArchetypeIndex(content.Claimants[i].Id);
                _names[at] = _killers[at] = HudText.ShortName(content.Claimants[i].Name);
            }
            _alike = new int[_names.Length];
            for (int i = 0; i < _names.Length; i++) _alike[i] = Array.IndexOf(_names, _names[i]);
            _abilities = new string[wire.AbilityCount];
            for (int i = 0; i < _abilities.Length; i++) _abilities[i] = i == 0 ? Attacks : HudText.Name(wire.Ability(i));
        }

        public bool Shown { get; private set; }
        /// <summary>Counts what has been told: a view that has shown this one need not look again.</summary>
        public int Version { get; private set; }
        /// <summary>"Killed by Kesh".</summary>
        public string Title { get; private set; } = "";
        /// <summary>"1170 damage in 4.2 seconds".</summary>
        public string Summary { get; private set; } = "";
        /// <summary>"Mostly magic damage: resist helps", or "".</summary>
        public string Advice { get; private set; } = "";
        public int Total { get; private set; }
        public int Physical { get; private set; }
        public int Magic { get; private set; }
        public int True { get; private set; }
        public int Count { get; private set; }
        public ref readonly RecapSource this[int source]
        {
            get
            {
                if ((uint)source >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(source));
                return ref _sources[source];
            }
        }

        public RecapPart Part(int part) => _parts[part];

        /// <param name="recap">The last the server has told; the one of an earlier death is known by its tick.</param>
        /// <param name="dead">The player's Claimant is, in this snapshot.</param>
        public void Update(DeathRecap? recap, uint tick, bool dead)
        {
            if (!dead) _livedAt = tick;
            Shown = dead && recap != null && recap.Tick > _livedAt && recap.Count > 0;
            if (!Shown || ReferenceEquals(recap, _told)) return;
            _told = recap;
            Version++;
            Tell(recap!);
        }

        private void Tell(DeathRecap recap)
        {
            Total = Physical = Magic = True = 0;
            int last = 0;
            bool burnt = false;
            for (int i = 0; i < recap.Count; i++)
            {
                ref readonly RecapLine l = ref recap[i];
                Total += l.Amount;
                if (l.Type == DamageType.Physical) Physical += l.Amount;
                else if (l.Type == DamageType.Magic) Magic += l.Amount;
                else True += l.Amount;
                if (l.Killed) (last, burnt) = (l.Source, l.Source == 0 && l.Type == DamageType.True); // nothing else has no source and heeds no armor
            }
            Sort(recap);
            int killer = recap.Killer != 0 ? recap.Killer : last;
            Title = killer == 0 ? burnt ? "Burnt in their fountain" : "You were killed" : "Killed by " + _killers[killer];
            string seconds = Math.Max(0.1, recap.Lasted / (double)SimInfo.TicksPerSecond).ToString("0.#", CultureInfo.InvariantCulture);
            Summary = string.Format(CultureInfo.InvariantCulture, "{0} damage in {1} seconds", Total, seconds);
            Advice = burnt ? "Only its own side can stand in a fountain" : Physical >= Mostly * Total ? "Mostly physical damage: armor helps" : Magic >= Mostly * Total ? "Mostly magic damage: resist helps" : "";
        }

        private void Sort(DeathRecap recap)
        {
            _parts.Clear();
            Count = 0;
            var amounts = new int[_wire.ArchetypeCount];
            var order = new List<int>();
            for (int i = 0; i < recap.Count; i++)
            {
                int source = _alike[recap[i].Source];
                if (!order.Contains(source)) order.Add(source);
                amounts[source] += recap[i].Amount;
            }
            // What nobody knows the source of comes last, with the rest.
            order.Sort((a, b) => a == 0 || b == 0 ? (a == 0).CompareTo(b == 0) : amounts[a] != amounts[b] ? amounts[b].CompareTo(amounts[a]) : a.CompareTo(b));
            int named = order.Count > MaxSources + 1 ? MaxSources : order.Count; // one left over has the last place to itself
            for (int i = 0; i < named; i++)
            {
                ref RecapSource source = ref _sources[Count++];
                source = new RecapSource { Name = _names[order[i]], Amount = amounts[order[i]], First = _parts.Count };
                if (order[i] != 0) Parts(recap, order[i], Room(i));
                source.Count = _parts.Count - source.First;
            }
            if (named < order.Count)
            {
                ref RecapSource rest = ref _sources[Count++];
                rest = new RecapSource { Name = Others, First = _parts.Count };
                for (int i = named; i < order.Count; i++) rest.Amount += amounts[order[i]];
            }
            for (int i = 0; i < Count; i++) _sources[i].Share = Total > 0 ? _sources[i].Amount / (float)Total : 0f;
        }

        /// <summary>How many parts the source in this place is told in: the most harmful in the most.</summary>
        public static int Room(int place) => Math.Max(2, MaxParts - place);

        /// <summary>One's abilities: a part each, whatever types of damage it did.</summary>
        private void Parts(DeathRecap recap, int source, int room)
        {
            int first = _parts.Count;
            for (int i = 0; i < recap.Count; i++)
            {
                RecapLine l = recap[i];
                if (_alike[l.Source] != source) continue;
                string ability = l.Ability == 0 ? Attack : _wire.Ability(l.Ability);
                int at = _parts.FindIndex(first, p => p.Ability == ability);
                RecapPart part = at < 0 ? new RecapPart { Ability = ability, Name = _abilities[l.Ability] } : _parts[at];
                part.Amount += l.Amount;
                part.Hits = Math.Max(part.Hits, l.Hits); // one cast that hurts in two ways has hit once
                part.Killed |= l.Killed;
                if (at < 0) _parts.Add(part);
                else _parts[at] = part;
            }
            _parts.Sort(first, _parts.Count - first, MostFirst);
            if (_parts.Count - first <= room) return;
            var rest = new RecapPart { Ability = "", Name = Others };
            for (int i = first + room - 1; i < _parts.Count; i++)
            {
                rest.Amount += _parts[i].Amount;
                rest.Hits += _parts[i].Hits;
                rest.Killed |= _parts[i].Killed;
            }
            _parts.RemoveRange(first + room - 1, _parts.Count - first - room + 1);
            _parts.Add(rest);
        }

        private static readonly IComparer<RecapPart> MostFirst = Comparer<RecapPart>.Create((a, b) =>
            a.Amount != b.Amount ? b.Amount.CompareTo(a.Amount) : string.CompareOrdinal(a.Ability, b.Ability));
    }
}
