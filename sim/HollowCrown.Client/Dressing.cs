using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>What the palace grounds are strewn with (docs/THEME.md): nothing here is known to the sim.</summary>
    public enum DressingKind : byte
    {
        /// <summary>A tuft of dead grass off the roads.</summary>
        Grass,
        /// <summary>A clump of the tall grass that hides people: only where the sim has brush.</summary>
        TallGrass,
        /// <summary>A worn slab of the King's Road.</summary>
        Flagstone,
        /// <summary>A plank laid over the Moat's mud.</summary>
        Plank,
        /// <summary>A drift of petals from the dead queen's trees, in the Orchard.</summary>
        Petals,
        /// <summary>Small fallen stones, close to a wall.</summary>
        Rubble,
        /// <summary>Household candles burnt down at a wall's foot.</summary>
        Candles,
        /// <summary>A caged lamp on a wall.</summary>
        Lamp,
        /// <summary>A torn banner down a wall; its side's near a base, nobody's in the middle.</summary>
        Banner,
        /// <summary>A tooth of a wall's battlement; some have fallen.</summary>
        Merlon,
        /// <summary>A raven on a wall.</summary>
        Raven,
        /// <summary>A candle on the ground round the crown's dais.</summary>
        VigilCandle,
        /// <summary>A length of the Gaoler's chain on the ground round his pit.</summary>
        Chain,
        /// <summary>Gnawed bones round a camp.</summary>
        Bones,
        /// <summary>A bare tree of the queen's orchard, beyond the grounds.</summary>
        Tree,
        /// <summary>A broken arch of the palace, beyond the grounds.</summary>
        Arch,
    }

    /// <summary>One piece of <see cref="MapDressing"/>.</summary>
    public readonly struct Dressing
    {
        public readonly DressingKind Kind;
        public readonly Vec2 Position;
        /// <summary>How high its foot is over the ground, in metres.</summary>
        public readonly float Foot;
        /// <summary>Which way it looks; away from the wall, for what hangs on one. Of length one.</summary>
        public readonly Vec2 Facing;
        /// <summary>Its size against the usual one of its kind (<see cref="MapDressing.HeightOf"/>).</summary>
        public readonly float Scale;
        /// <summary>From 0 to 1, for what moves: no two neighbours sway or flicker together.</summary>
        public readonly float Phase;
        /// <summary>Whose colour it bears; Neutral for nobody's.</summary>
        public readonly TeamId Team;

        public Dressing(DressingKind kind, Vec2 position, float foot, Vec2 facing, float scale, float phase, TeamId team = TeamId.Neutral)
        {
            Kind = kind;
            Position = position;
            Foot = foot;
            Facing = facing;
            Scale = scale;
            Phase = phase;
            Team = team;
        }

        /// <summary>How high its top is over the ground.</summary>
        public float Top => Foot + MapDressing.HeightOf(Kind) * Scale;
    }
}
