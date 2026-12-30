using System;
using System.Collections.Generic;
using HollowCrown.Net;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Structures;

namespace HollowCrown.Client
{
    /// <summary>
    /// Whom a match will show sooner or later: its ten Claimants, known from the first snapshot's score, both sides' Levies
    /// and devices, and the beasts. A view that makes a body when it is first seen gets them from here one at a time while
    /// everybody still stands at home, or three strangers coming out of the dark at once make one long frame.
    /// </summary>
    public sealed class FirstSights
    {
        private readonly UnitLooks _looks;
        private readonly List<(string Id, TeamId Team)> _all = new List<(string, TeamId)>();
        private int _next;

        public FirstSights(UnitLooks looks) => _looks = looks ?? throw new ArgumentNullException(nameof(looks));

        /// <summary>The next to be made ready; false when there is none, or no match yet to know them from.</summary>
        public bool Next(Snapshot? newest, out string id, out TeamId team)
        {
            if (_all.Count == 0 && newest != null && newest.Score.SeatCount > 0) Gather(newest);
            bool any = _next < _all.Count;
            (id, team) = any ? _all[_next++] : ("", TeamId.Neutral);
            return any;
        }

        private void Gather(Snapshot newest)
        {
            for (int seat = 0; seat < newest.Score.SeatCount; seat++)
            {
                ref readonly SeatView s = ref newest.Score.Seat(seat);
                for (int i = 0; i < _looks.Count; i++) if (_looks.Wire.FirstBody(i) == s.Archetype) _all.Add((_looks[i].Id, s.Team)); // it, and its other bodies
            }
            for (int i = 0; i < _looks.Count; i++)
            {
                UnitKind kind = _looks[i].Kind;
                bool knight = _looks[i].Id == KnightSystem.Id;
                if (kind == UnitKind.Monster && !knight) _all.Add((_looks[i].Id, TeamId.Neutral));
                if (kind != UnitKind.Levy && kind != UnitKind.Device && !knight) continue;
                _all.Add((_looks[i].Id, TeamId.Team1));
                _all.Add((_looks[i].Id, TeamId.Team2));
            }
        }
    }
}
