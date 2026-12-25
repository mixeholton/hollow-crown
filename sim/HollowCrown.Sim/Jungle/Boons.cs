using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Jungle
{
    /// <summary>
    /// What either team has of the great monsters (docs/BLUEPRINT.md §13). A King's Hound follows whoever put it down for
    /// the rest of the match, and each kind of Hound gives every Claimant of the team, living or dead, something else; a
    /// Gaoler's boon runs out. Five Hounds are a pack, which gives more on top; from the third Gaoler on, a team gets what
    /// every Gaoler gives at once. Gifts of one kind add up and do not multiply. Hashed.
    /// </summary>
    public sealed class Boons
    {
        /// <summary>The most kinds of one great monster.</summary>
        public const int MostKinds = 5;
        /// <summary>The most of one kind of Hound, and the most Gaolers, a team is told it has.</summary>
        public const int MostCounted = 7;

        private readonly int[] _hounds = new int[3 * MostKinds], _gaolers = new int[3];
        private readonly long[] _until = new long[3 * MostKinds];
        private readonly float[] _flat = new float[Stats], _percent = new float[Stats];
        private static readonly int Stats = Enum.GetValues(typeof(StatId)).Length;

        internal Boons(PitRules hound, PitRules gaoler, ModifierSource source)
        {
            Hound = hound;
            Gaoler = gaoler;
            Source = source;
        }

        public ModifierSource Source { get; }
        public PitRules Hound { get; }
        public PitRules Gaoler { get; }

        /// <summary>How many Hounds of this kind follow <paramref name="team"/>; an elder counts for more than one.</summary>
        public int Hounds(TeamId team, int kind) => _hounds[At(team, kind)];

        /// <summary>How many of every kind follow it.</summary>
        public int Hounds(TeamId team)
        {
            int all = 0;
            for (int k = 0; k < MostKinds; k++) all += _hounds[At(team, k)];
            return all;
        }

        /// <summary>How many Gaolers <paramref name="team"/> has felled.</summary>
        public int Gaolers(TeamId team) => _gaolers[(int)team];

        /// <summary>The last tick of what this kind of Gaoler gave <paramref name="team"/>; 0 if it never did or it is over.</summary>
        public long Until(TeamId team, int kind) => _until[At(team, kind)];

        private static int At(TeamId team, int kind) => (int)team * MostKinds + kind;

        /// <summary>A great monster fell by the hand of <paramref name="team"/>.</summary>
        internal void Give(World world, CampState pit, TeamId team)
        {
            if (team != TeamId.Team1 && team != TeamId.Team2) return;
            if (pit.Great == GreatMonster.Hound)
            {
                int at = At(team, pit.Kind);
                _hounds[at] = Math.Min(MostCounted, _hounds[at] + (pit.IsElder ? Hound.ElderGifts : 1));
            }
            else
            {
                _gaolers[(int)team] = Math.Min(MostCounted, _gaolers[(int)team] + 1);
                bool all = Gaoler.ManyFrom > 0 && _gaolers[(int)team] >= Gaoler.ManyFrom;
                long lasts = SimInfo.SecondsToTicks(pit.IsElder ? Gaoler.ElderLastsSeconds : Gaoler.LastsSeconds);
                for (int k = 0; k < Gaoler.Boons.Length; k++)
                {
                    if (!all && k != pit.Kind) continue;
                    _until[At(team, k)] = Math.Max(_until[At(team, k)], world.Tick + lasts);
                    if (Gaoler.Boons[k].Siege) world.GrantSiege(team, lasts);
                }
            }
            Apply(world, team);
        }

        /// <summary>Ends what has run out. Runs in Cleanup, so a boon works through the whole of its last tick.</summary>
        internal void Tick(World world)
        {
            for (int t = 1; t <= 2; t++)
            {
                bool ended = false;
                for (int k = 0; k < MostKinds; k++)
                {
                    int at = At((TeamId)t, k);
                    if (_until[at] == 0 || world.Tick < _until[at]) continue;
                    _until[at] = 0;
                    ended = true;
                }
                if (ended) Apply(world, (TeamId)t);
            }
        }

        private void Apply(World world, TeamId team)
        {
            Array.Clear(_flat, 0, Stats);
            Array.Clear(_percent, 0, Stats);
            for (int k = 0; k < Hound.Boons.Length; k++) Add(Hound.Boons[k], Hounds(team, k));
            if (Hound.Many != null && Hounds(team) >= Hound.ManyFrom) Add(Hound.Many, 1);
            for (int k = 0; k < Gaoler.Boons.Length; k++) Add(Gaoler.Boons[k], Until(team, k) > 0 ? 1 : 0);
            foreach (Unit u in world.Units)
                if (u.Team == team && u.Role == UnitRole.Claimant) Give(u);
        }

        private void Add(BoonDefinition boon, int times)
        {
            for (int i = 0; i < boon.FlatStats.Length; i++) _flat[(int)boon.FlatStats[i]] += times * boon.FlatValues[i];
            for (int i = 0; i < boon.PercentStats.Length; i++) _percent[(int)boon.PercentStats[i]] += times * boon.PercentValues[i];
        }

        private void Give(Unit u)
        {
            float old = u.Stats.Get(StatId.MaxHealth);
            u.Stats.RemoveSource(Source);
            for (int s = 0; s < Stats; s++)
            {
                if (_flat[s] != 0f) u.Stats.AddModifier(new StatModifier((StatId)s, ModifierKind.Flat, _flat[s], Source));
                if (_percent[s] != 0f) u.Stats.AddModifier(new StatModifier((StatId)s, ModifierKind.PercentAdd, _percent[s], Source));
            }
            // What it gains is full, as at a level-up; what it loses is cut off.
            float now = u.Stats.Get(StatId.MaxHealth);
            if (!u.IsDead) u.Health = Math.Min(now, u.Health + Math.Max(0f, now - old));
        }
    }
}
