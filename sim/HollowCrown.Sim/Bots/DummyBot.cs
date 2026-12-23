using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>
    /// Something that plays one Claimant by enqueuing commands, exactly as a player does. Called before each tick
    /// with a <see cref="BotContext"/>: its own Claimant and its team's perception, never the world.
    /// </summary>
    public interface IBot
    {
        UnitId Unit { get; }
        /// <summary>How many ticks old the perception it is given is: its reaction time (docs/BLUEPRINT.md §6.2).</summary>
        int ReactionTicks { get; }
        void Think(BotContext context);
    }

    /// <summary>
    /// The simplest bot that plays a whole match (docs/BLUEPRINT.md §6): it holds a lane, fights what it can see,
    /// casts whatever is ready, shops, and goes home to heal. No objectives, no teamwork, no memory. It exists so a
    /// full match can be played headless to a winner; the utility-AI bots of M4 replace it.
    /// Thinks five times a second, staggered so a team's bots do not all think on the same tick.
    /// </summary>
    public sealed class DummyBot : IBot
    {
        public const int ThinkEveryTicks = 6;
        /// <summary>How far it looks for a fight.</summary>
        public const float AggroRange = 8f;
        /// <summary>Health share below which it goes home.</summary>
        public const float RetreatBelow = 0.3f;
        /// <summary>Health share it waits for in the fountain.</summary>
        public const float HealedAt = 0.95f;

        private readonly LaneSeat _seat;
        private readonly Items.BuildAdvice _advice = new Items.BuildAdvice();
        private readonly int _phase;

        public UnitId Unit { get; }
        /// <summary>None: the Dummy sees the present.</summary>
        public int ReactionTicks => 0;

        public DummyBot(Unit me, LaneSeat seat, int phase)
        {
            Unit = me.Id;
            _seat = seat;
            _phase = phase % ThinkEveryTicks;
        }

        public void Think(BotContext context)
        {
            if (context.Tick % ThinkEveryTicks != _phase) return;
            BotSelf me = context.Me;
            CommandQueue commands = context.Commands;
            TeamPerception seen = context.Perception;

            BotSkills.SpendSkillPoint(commands, me);
            BotShopping.Shop(context, _seat, _advice);
            if (me.IsDead) return;

            float health = BotSkills.HealthShare(me);
            bool home = _seat.AtFountain(me);
            if (home && health < HealedAt)
            {
                if (me.Order.Type != OrderType.None) commands.Enqueue(Command.Stop(me.Id));
                return;
            }
            if (me.Order.Type == OrderType.Recall) return; // channelling: any new order would break it
            int target = ChooseTarget(seen, me);
            if (health < RetreatBelow)
            {
                if (target < 0 || seen[target].Role != UnitRole.Claimant) commands.Enqueue(Command.Recall(me.Id));
                else commands.Enqueue(Command.Move(me.Id, _seat.Fountain));
                return;
            }

            if (target >= 0) BotSkills.Engage(context, me, seen[target]);
            else BotSkills.MoveTo(commands, me, _seat.Rally(seen, me));
        }

        /// <summary>
        /// The index in the perception of the best enemy in sight within <see cref="AggroRange"/> (−1: none):
        /// Claimants first, then Levies, then structures, nearest first; never neutral monsters, and never anything
        /// an enemy Bulwark covers unless an allied Levy stands in that Bulwark's reach to take its shots.
        /// </summary>
        private static int ChooseTarget(TeamPerception seen, BotSelf me)
        {
            int best = -1;
            float bestScore = float.MaxValue;
            for (int i = 0; i < seen.Count; i++)
            {
                Sighting u = seen[i];
                if (!BotSkills.IsFoe(u, me.Team)) continue;
                float distance = Vec2.Distance(me.Position, u.Position);
                if (distance > AggroRange + u.Radius) continue;
                if (BotSkills.Covered(seen, me.Team, u.Position)) continue;
                float score = distance + (u.Role == UnitRole.Claimant ? 0f : u.Role == UnitRole.Expendable ? 100f : 200f);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }
            return best;
        }
    }
}
