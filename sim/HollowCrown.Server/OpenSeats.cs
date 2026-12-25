using System;
using HollowCrown.Net;
using HollowCrown.Sim.Units;

namespace HollowCrown.Server
{
    /// <summary>In a room nobody needs to know which seats are free: whoever comes gets one.</summary>
    internal static class OpenSeats
    {
        /// <summary>The seat <paramref name="hello"/> asks for if it is open, else the next on that side, else on the other. False if there is none.</summary>
        public static bool Find(Hello hello, int teamSize, Func<TeamId, int, bool> isOpen)
        {
            TeamId asked = hello.Team;
            int first = hello.Pick;
            for (int side = 0; side < 2; side++)
            {
                TeamId team = side == 0 ? asked : asked == TeamId.Team1 ? TeamId.Team2 : TeamId.Team1;
                for (int i = 0; i < teamSize; i++)
                {
                    int pick = (first + i) % teamSize;
                    if (!isOpen(team, pick)) continue;
                    (hello.Team, hello.Pick) = (team, pick);
                    return true;
                }
            }
            return false;
        }
    }
}
