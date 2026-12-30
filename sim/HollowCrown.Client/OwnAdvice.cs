using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// What is best for the player to buy in this match, from the snapshots alone and by the same
    /// <see cref="BuildAdvisor"/> and the same steps (<see cref="BotShopping"/>) as the bots. Part of <see cref="OwnHud"/>.
    /// No Unity, no allocation per update.
    /// </summary>
    public sealed class OwnAdvice
    {
        private readonly BuildAdvisor _advisor;
        private readonly RegaliaCatalogue _catalogue;
        private readonly ClaimantCatalogue _claimants;
        private readonly WireContent _wire;
        private long _shown;

        internal OwnAdvice(GameContent content, WireContent wire)
        {
            _advisor = new BuildAdvisor(content.Regalia, content.Claimants);
            Choices = new ChoiceAdvisor(content.Regalia);
            _catalogue = content.Regalia;
            _claimants = content.Claimants;
            _wire = wire;
        }

        /// <summary>What to have in the end, in the order to buy it, and why.</summary>
        public BuildAdvice Build { get; } = new BuildAdvice();
        /// <summary>The other ways to go on, beside the best.</summary>
        public ChoiceAdvisor Choices { get; }
        public Muster Muster { get; } = new Muster();

        /// <summary>The place in <see cref="Build"/> of the piece to work towards now; −1 for none.</summary>
        public int Goal { get; private set; } = -1;
        /// <summary>What to buy towards it with the gold there is, by its place in the catalogue; −1: save up.</summary>
        public int Next { get; private set; } = -1;
        /// <summary>Another number whenever there is something else to say.</summary>
        public int Version { get; private set; }

        /// <summary>The short name of the Claimant in this seat.</summary>
        public string NameOf(int seat) => HudText.ShortName(_claimants.Get(Muster.Claimant(seat)).Name);

        internal void Clear()
        {
            Build.Reset();
            Choices.Clear();
            Muster.Clear();
            Goal = Next = -1;
            Version++;
            _shown = 0;
        }

        internal void Update(Snapshot snapshot, ClaimantDefinition? me, ClaimantRole role, UnitId id, int level, RegaliaDefinition?[] held, int gold, int draughtTicks)
        {
            if (me == null) return;
            MusterReader.Read(snapshot.Score, _wire, _catalogue, Muster);
            _advisor.Advise(me.Id, role, id, snapshot.Team, level, held, Muster, Build);
            Goal = -1;
            for (int i = 0; i < Build.Count && Goal < 0; i++) if (System.Array.IndexOf(held, Build[i]) < 0) Goal = i;
            int seat = Muster.SeatOf(id);
            Choices.Choose(Build, Goal, level, seat < 0 ? 0 : Muster.Deaths(seat), held);
            Next = BotShopping.Next(_catalogue, held, gold, level, draughtTicks, Build);

            long shown = 17;
            for (int i = 0; i < Build.Count; i++) shown = shown * 31 + Build[i].Index * 16 + (int)Build.Reason(i);
            for (int s = 0; s < held.Length; s++) shown = shown * 31 + (held[s]?.Index ?? -1);
            shown = (shown * 31 + Next) * 31 + Percent;
            shown = ((shown * 31 + (int)Build.Toughness) * 31 + Build.Loudest) * 31 + Build.Toughest;
            shown = ((shown * 31 + (int)(Build.Mending * 100f)) * 31 + Build.Mender) * 31 + Build.SecondMender;
            for (int i = 0; i < Choices.Count; i++) shown = shown * 31 + Choices[i].Piece.Index * 8 + (int)Choices[i].Way;
            shown = (shown * 31 + Choices.Count) * 31 + gold;
            if (shown == _shown) return;
            _shown = shown;
            Version++;
        }

        /// <summary>Of what the enemies deal, how much is physical.</summary>
        public int Percent => (int)System.MathF.Round(Build.PhysicalShare * 100f);
    }
}
