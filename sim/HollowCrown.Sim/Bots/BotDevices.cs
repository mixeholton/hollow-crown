using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Devices;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>
    /// What bots do with candles and traps: buy them with what is left once nothing they are saving for can be had, set
    /// one down in a bush they come by that has none of theirs, and drop a trap at their feet when chased.
    /// </summary>
    public static class BotDevices
    {
        /// <summary>How near another of its kind makes one more a waste, and how near a chaser is before a trap is dropped.</summary>
        public const float Apart = 10f, ChasedWithin = 6f;

        /// <summary>The middle of every bush.</summary>
        public static Vec2[] Hideouts(MapDefinition map)
        {
            var spots = new Vec2[map.Brush.Count];
            for (int i = 0; i < spots.Length; i++)
            {
                Vec2 sum = Vec2.Zero;
                foreach (Vec2 corner in map.Brush[i]) sum += corner;
                spots[i] = sum * (1f / map.Brush[i].Length);
            }
            return spots;
        }

        /// <summary>
        /// A candle, if it carries none, and for whoever supports a trap too; −1 for none. When they all filled up at every
        /// visit, a Claimant spent 740 to 1,020 gold on them in twelve minutes, two fifths of all it had.
        /// </summary>
        public static int ToBuy(RegaliaCatalogue catalogue, BotSelf me)
        {
            for (int i = 0; i < catalogue.Count; i++)
            {
                RegaliaDefinition piece = catalogue[i];
                if (piece.Device == null || me.Abilities[piece.Device.Slot].Definition == null || me.Gold < piece.Cost) continue;
                if (piece.Device.IsTrap && me.Calling != Claimants.ClaimantRole.Support) continue;
                if (me.Abilities[piece.Device.Slot].Rank == 0) return piece.Index;
            }
            return -1;
        }

        /// <param name="chased">It is running for its life.</param>
        /// <returns>True if it has just given the order.</returns>
        public static bool TrySetDown(BotContext context, LaneSeat seat, bool chased)
        {
            BotSelf me = context.Me;
            if (me.Casting || !me.CanCast || me.Order.Type == OrderType.Cast) return false;
            for (int slot = DeviceCatalogue.FirstSlot; slot < DeviceCatalogue.FirstSlot + DeviceCatalogue.MostDevices; slot++)
            {
                BotAbility carried = me.Abilities[slot];
                if (!carried.IsLearned || !carried.IsReady(context.Tick)) continue;
                DeviceDefinition device = ((SetDownEffect)carried.Definition!.Effects[0]).Device;
                if (!Spot(context, seat, device, chased, carried.Definition.Targeting.Range, out Vec2 at)) continue;
                context.Commands.Enqueue(Command.Cast(me.Id, slot, at, UnitId.None));
                return true;
            }
            return false;
        }

        private static bool Spot(BotContext context, LaneSeat seat, DeviceDefinition device, bool chased, float reach, out Vec2 at)
        {
            BotSelf me = context.Me;
            at = me.Position;
            bool foe = BotSkills.NearestEnemyClaimant(context.Perception, me.Team, me.Position, ChasedWithin) >= 0;
            if (foe) return chased && device.IsTrap && !Stands(context, device, at, Apart * 0.5f);
            for (int i = 0; i < seat.Hideouts.Count; i++)
            {
                at = seat.Hideouts[i];
                if (Vec2.DistanceSquared(me.Position, at) <= reach * reach && !Stands(context, device, at, Apart)) return true;
            }
            return false;
        }

        /// <summary>One of its side's stands within <paramref name="near"/> of there.</summary>
        private static bool Stands(BotContext context, DeviceDefinition device, Vec2 at, float near)
        {
            TeamPerception seen = context.Perception;
            for (int i = 0; i < seen.Count; i++)
                if (seen[i].Device == device && seen[i].Team == context.Me.Team && Vec2.DistanceSquared(seen[i].Position, at) <= near * near) return true;
            return false;
        }
    }
}
