using HollowCrown.Net;
using HollowCrown.Sim.Items;

namespace HollowCrown.Client
{
    /// <summary>The scoreboard of a snapshot as the <see cref="BuildAdvisor"/> reads it, for the player's shop and for bots in a client.</summary>
    internal static class MusterReader
    {
        public static void Read(PublicScore score, WireContent wire, RegaliaCatalogue catalogue, Muster into)
        {
            into.Clear();
            for (int i = 0; i < score.SeatCount; i++)
            {
                ref readonly SeatView v = ref score.Seat(i);
                int seat = into.Add(v.Unit, v.Team, v.Archetype == 0 ? "" : wire.Archetype(v.Archetype), v.Kills, v.Deaths, v.Assists);
                for (int s = 0; s < Inventory.Slots; s++)
                {
                    int piece = score.Regalia(i, s);
                    if (piece > 0) into.Hold(seat, s, catalogue[piece - 1]);
                }
            }
        }
    }
}
