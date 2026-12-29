using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>One of a bot's own abilities as it knows it.</summary>
    public struct BotAbility
    {
        public AbilityDefinition? Definition;
        public int Rank;
        public long ReadyAtTick;

        public bool IsLearned => Definition != null && Rank > 0;
        public bool IsReady(long tick) => tick >= ReadyAtTick;
    }

    /// <summary>One more body of a bot's own Claimant: where it is, and what the bot itself told it last.</summary>
    public struct BotBody
    {
        public UnitId Id;
        public Vec2 Position;
        /// <summary>Neither in a cast nor kept from one.</summary>
        public bool HasHands;
        public UnitOrder Told;
        public long ToldAtTick;
    }

    /// <summary>
    /// A bot's own Claimant as the bot knows it: a copy, never the unit. On the server it is copied from the live
    /// unit each think; a bot in a client fills it from its snapshots (docs/BLUEPRINT.md §3, Client match view row),
    /// so the same bot plays either way. Everything a player sees of their own Claimant on screen, and the order it
    /// last gave. Fixed arrays: filling it allocates nothing.
    /// </summary>
    public sealed class BotSelf
    {
        private readonly BotAbility[] _abilities = new BotAbility[AbilitySlots.Count];
        private readonly RegaliaDefinition?[] _regalia = new RegaliaDefinition?[Inventory.Slots];

        public UnitId Id;
        public TeamId Team;
        public UnitRole Role;
        /// <summary>The role it plays now, as taken at the shop.</summary>
        public Claimants.ClaimantRole Calling;
        public Vec2 Position;
        public float Health, MaxHealth, Resource;
        public bool IsDead;
        public int Level, SkillPoints, Gold;
        /// <summary>The tick something last hit it; 0 if nothing has since it last spawned.</summary>
        public long LastAttackedAtTick;
        /// <summary>The order it is carrying out.</summary>
        public UnitOrder Order;
        /// <summary>Mid-cast (winding up or channelling an ability).</summary>
        public bool Casting;
        /// <summary>Free to start a cast: not stunned, silenced or knocked up.</summary>
        public bool CanCast;
        /// <summary>Not rooted either, nor behind its ballista: free to walk and to dash.</summary>
        public bool CanMove;
        /// <summary>How far it can attack now.</summary>
        public float Reach;

        /// <summary>How long the draught it is under still works; 0 for none.</summary>
        public long DraughtTicks;

        /// <summary>Health still to drip out of its cask, and how many notes stand in its organ.</summary>
        public float Cask;
        public int Notes;
        /// <summary>What the worst of Ambrose's debtors owes him, as a share of the most he lends.</summary>
        public float LentOut;
        /// <summary>The one Tibb has been to last, while another blow on it is no delivery; none for the others.</summary>
        public UnitId Visited;
        /// <summary>Whether Alard's tide is in.</summary>
        public bool IsFlood;
        /// <summary>Florian's beat, null for the others, and whether everything is on it now.</summary>
        public Measure? Beat;
        public bool HasMusic;
        /// <summary>What Fitch has left in his tubes.</summary>
        public int Shots;
        /// <summary>Whether Mags's magpie sits somewhere, and where.</summary>
        public bool HasBird;
        public Vec2 BirdAt;

        /// <summary>Its other bodies, the second first.</summary>
        public BotBody[] Others { get; } = new BotBody[Unit.MaxBodies - 1];
        public int OtherCount;

        /// <summary>Whether a likeness of its own is there, and of the most whole of them the place and the share of health.</summary>
        public bool HasLikeness;
        public Vec2 LikenessAt;
        public float LikenessShare;

        /// <summary>One more likeness that is there.</summary>
        public void Knows(Vec2 at, float health, float most)
        {
            float share = most > 0f ? health / most : 0f;
            if (HasLikeness && share <= LikenessShare) return;
            (HasLikeness, LikenessAt, LikenessShare) = (true, at, share);
        }

        /// <summary>Whether that is itself, in whichever body.</summary>
        public bool Is(UnitId id)
        {
            for (int i = 0; i < OtherCount; i++) if (Others[i].Id == id) return true;
            return id == Id;
        }

        public Vec2 PlaceOf(int body) => body == 0 || body > OtherCount ? Position : Others[body - 1].Position;

        /// <summary>Whether that body could cast now; the first has said so by <see cref="Casting"/> and <see cref="CanCast"/>.</summary>
        public bool HasHands(int body) => body == 0 || (body <= OtherCount && Others[body - 1].HasHands);

        public BotAbility[] Abilities => _abilities;
        /// <summary>Its Regalia by inventory slot; null for an empty slot.</summary>
        public RegaliaDefinition?[] Regalia => _regalia;

        /// <summary>Whether the ability in this slot could start now, if there is somebody to cast it at.</summary>
        public bool IsAble(int slot, long tick)
        {
            BotAbility a = _abilities[slot];
            return CanCast && a.IsLearned && a.IsReady(tick) && a.Definition!.CanPay(a.Rank, Resource, Health) && (CanMove || !a.Definition.NeedsFeet);
        }

        /// <summary>One more body's health: whichever falls, all fall, so it is only as whole as the worst of them.</summary>
        public void Feel(float health, float most)
        {
            if (health * MaxHealth < Health * most) Health = health / most * MaxHealth;
        }

        /// <summary>Becomes a copy of <paramref name="unit"/> at <paramref name="tick"/>.</summary>
        public void CopyFrom(Unit unit, long tick)
        {
            if (unit == null) throw new ArgumentNullException(nameof(unit));
            Id = unit.Id;
            Team = unit.Team;
            Role = unit.Role;
            Calling = unit.Calling;
            Position = unit.Position;
            Health = unit.Health;
            MaxHealth = unit.MaxHealth;
            Resource = unit.Resource;
            IsDead = unit.IsDead;
            Level = unit.Stats.Level;
            SkillPoints = unit.SkillPoints;
            Gold = unit.Gold;
            LastAttackedAtTick = unit.LastAttackedAtTick;
            Order = unit.OrderAsTold;
            Casting = unit.Casting.IsActive;
            CanCast = unit.CanCast(tick);
            CanMove = unit.CanMove(tick);
            Reach = unit.Stats.Get(StatId.AttackRange);
            DraughtTicks = unit.Regalia.DraughtTicks(tick);
            Cask = unit.Cask.Pool;
            Notes = unit.Chord.Count;
            LentOut = unit.Usury.IsAny ? unit.LentOut / unit.Usury.Limit(unit.Stats.Level) : 0f;
            Visited = tick >= unit.Round.ExpressUntil && tick < unit.Round.ForgottenAt ? unit.Round.Last : UnitId.None;
            IsFlood = unit.Tide.IsFlood;
            Beat = unit.Beat.Rule;
            HasMusic = tick < unit.Beat.MusicUntil;
            Shots = unit.Load.Left;
            HasBird = unit.TryMagpie(out BirdAt);
            for (int slot = 0; slot < AbilitySlots.Count; slot++)
            {
                AbilitySlot a = unit.Abilities[slot];
                _abilities[slot] = new BotAbility { Definition = a.Definition, Rank = a.Rank, ReadyAtTick = a.ReadyAtTick };
            }
            for (int s = 0; s < Inventory.Slots; s++) _regalia[s] = unit.Regalia[s];
            OtherCount = unit.HasLikenesses ? 0 : unit.BodyCount - 1;
            HasLikeness = false;
            for (int b = 1; unit.HasLikenesses && b < unit.BodyCount; b++)
                if (unit.BodyAt(b) is { IsAway: false } likeness) Knows(likeness.Position, likeness.Health, likeness.MaxHealth);
            for (int b = 1; b <= OtherCount; b++)
            {
                Unit other = unit.BodyAt(b)!;
                Feel(other.Health, other.MaxHealth);
                Others[b - 1].Id = other.Id;
                Others[b - 1].Position = other.Position;
                Others[b - 1].HasHands = !other.IsAway && other.CanCast(tick) && !other.Casting.IsActive && !(other.Act.Kind == UnitActKind.Cast && tick < other.Act.BeganAtTick + other.Act.WindupTicks); // drawing the saw with the other is work too
            }
        }
    }
}
