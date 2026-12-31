using System;
using System.Collections.Generic;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Summons;

namespace HollowCrown.Client
{
    /// <summary>How what one ability launches or leaves on the ground is drawn: its colour, and the sim's own numbers for it.</summary>
    public sealed class EffectLook
    {
        internal EffectLook(string ability, int colour)
        {
            Ability = ability;
            Colour = colour;
            MatterLook.Of(ability, out Matter matter);
            Matter = matter;
        }

        /// <summary>The ability's id; "" for an auto-attack.</summary>
        public string Ability { get; }
        /// <summary>0xRRGGBB, its caster's own (docs/THEME.md §4): never blue or red, which say whose side it is on.</summary>
        public int Colour { get; }
        /// <summary>What it throws about.</summary>
        public Matter Matter { get; }
        /// <summary>Metres a second of what it launches, by rank; 0 if it launches nothing.</summary>
        internal RankedValue Speed;
        /// <summary>Full width in metres of what it launches, as it hits.</summary>
        internal RankedValue Width;
        internal RankedValue Duration, Delay;
        /// <summary>The circles it touches where it lands, the widest of which is drawn; none for one that touches only a unit.</summary>
        internal readonly List<RankedValue> Circles = new List<RankedValue>();
        /// <summary>It is cast on a unit, and lands wherever that one goes.</summary>
        public bool OnUnit { get; internal set; }
        /// <summary>It is cast on the caster itself, or away from it.</summary>
        public bool OnSelf { get; internal set; }
        /// <summary>Where it lands goes with its caster while it winds up (<see cref="CastRules.WalksOn"/>): round it, or straight out from it.</summary>
        public bool WithCaster { get; internal set; }
        /// <summary>It takes its caster far away: <see cref="JourneyScene"/> draws it, both ends of it.</summary>
        public bool IsJourney { get; internal set; }
        /// <summary>It lies there as a furrow, a row of circles to be drawn as one.</summary>
        public bool IsFurrow { get; internal set; }
        /// <summary>It does its own side good (a grove that heals), not the other harm.</summary>
        public bool Helps { get; internal set; }
        /// <summary>A Claimant's last and greatest.</summary>
        public bool IsUltimate { get; internal set; }
        /// <summary>It can hurt an enemy as it goes off: not one that only helps, waits or takes its time.</summary>
        public bool HurtsAtOnce { get; internal set; }

        private static int Rank(int rank) => Math.Max(1, rank);
        public float WidthAt(int rank) => Width.At(Rank(rank));
        public float SpeedAt(int rank) => Speed.At(Rank(rank));
        /// <summary>How far from where it lands it touches anyone, in metres; 0 for one that touches only a unit.</summary>
        public float RadiusAt(int rank)
        {
            float widest = 0f;
            for (int i = 0; i < Circles.Count; i++) widest = Math.Max(widest, Circles[i].At(Rank(rank)));
            return widest;
        }
        /// <summary>Seconds its area lies there, and of those the ones before it first does anything.</summary>
        public float DurationAt(int rank) => Duration.At(Rank(rank));
        public float DelayAt(int rank) => Delay.At(Rank(rank));
    }

    /// <summary>The look of every ability the wire numbers (<see cref="WireContent.Ability"/>), read once from content.</summary>
    public sealed partial class EffectLooks
    {
        /// <summary>An auto-attack's: candle white.</summary>
        public const int AttackColour = 0xFFF1D0;
        /// <summary>For an ability nobody chose a colour for; a test keeps the content free of it.</summary>
        public const int NoColour = 0xB0A898;

        /// <summary>0xRRGGBB for an ability's id; <see cref="NoColour"/> if nobody chose one.</summary>
        public static int ColourOf(string ability) => Colours.TryGetValue(ability, out int colour) ? colour : NoColour;

        private readonly EffectLook[] _looks;

        public EffectLooks(GameContent content, WireContent wire)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (wire == null) throw new ArgumentNullException(nameof(wire));
            _looks = new EffectLook[wire.AbilityCount];
            _looks[0] = new EffectLook("", AttackColour);
            for (int i = 1; i < _looks.Length; i++)
            {
                string id = wire.Ability(i);
                var look = new EffectLook(id, ColourOf(id));
                AbilityDefinition ability = content.Abilities.Get(id);
                look.OnUnit = ability.Targeting.Type == TargetingType.Unit;
                look.OnSelf = look.WithCaster = ability.Targeting.Type == TargetingType.Self || ability.Targeting.Type == TargetingType.Direction;
                look.IsJourney = ability.IsJourney;
                foreach (IEffect effect in ability.Effects)
                {
                    look.HurtsAtOnce |= Hurts(effect);
                    switch (effect)
                    {
                        case SpawnProjectileEffect e: (look.Speed, look.Width) = (e.Speed, e.Width); break;
                        case SpawnAreaEffect e:
                            (look.Duration, look.Delay, look.Helps) = (e.Duration, e.Delay, e.Affects == Affects.Allies);
                            if (!e.UnderCaster) look.Circles.Add(e.Radius); // what it leaves behind is not where it goes off
                            break;
                        case PloughEffect e: (look.Duration, look.IsFurrow) = (e.Duration, true); break;
                        case GlyphEffect e:
                            look.Duration = e.Duration;
                            look.Circles.Add(e.Radius);
                            break;
                        case SummonEffect e when SummonKinds.Stands(e.Kind) && e.Kind != SummonKind.Doll: look.Circles.Add(new RankedValue(SummonKinds.Radius(e.Kind))); break;
                        case RevealEffect e: look.Circles.Add(e.Radius); break;
                        case RiseEffect _: look.OnSelf = true; break; // where he comes up, not where he pointed
                        case IAreaEffect e when e.Area.Shape == AreaShape.Circle: look.Circles.Add(new RankedValue(e.Area.Radius)); break;
                    }
                }
                _looks[i] = look;
            }
            for (int i = 0; i < content.Claimants.Count; i++)
            {
                AbilityDefinition[] kit = content.Claimants[i].Abilities;
                if (kit.Length == ClaimantCatalogue.MaxAbilities) _looks[wire.AbilityIndex(kit[kit.Length - 1].Id)].IsUltimate = true;
            }
            Lantern = _looks[wire.AbilityIndex("vesper.lantern")];
            Hour = _looks[wire.AbilityIndex("lambert.mark_the_hour")];
        }

        private static bool Hurts(IEffect effect) => effect switch
        {
            DamageEffect e => e.Affects == Affects.Enemies,
            SpawnAreaEffect e => e.Affects == Affects.Enemies && e.Delay.At(1) <= 0f && Array.Exists(e.OnPulse, Hurts),
            ExecuteEffect _ => true,
            ShatterEffect _ => true,
            SpawnProjectileEffect _ => true,
            DashEffect _ => true,
            Sim.Summons.ArcEffect e => e.Between == Sim.Summons.ArcEnds.Bodies && Array.Exists(e.OnHit, Hurts), // rods have to be set first
            _ => false,
        };

        /// <summary>A lantern's: the wire has no ability for it, but only one hangs any.</summary>
        public EffectLook Lantern { get; }
        /// <summary>A marked hour's: told as a mark, not as an area.</summary>
        public EffectLook Hour { get; }
        public int Count => _looks.Length;

        /// <summary>The look of a wire ability number; an auto-attack's for one out of range.</summary>
        public EffectLook this[int ability] => _looks[(uint)ability < (uint)_looks.Length ? ability : 0];
    }
}
