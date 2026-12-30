using System;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Jungle;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Structures;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>What comes back to a place.</summary>
    public enum ReturnKind : byte { Camp, Hound, Gaoler, Crown, Knight }

    public enum ReturnState : byte
    {
        /// <summary>It is there now.</summary>
        There,
        /// <summary>It comes in <see cref="ReturnMark.Seconds"/>.</summary>
        Waiting,
        /// <summary>A camp of the enemy's half that nobody of the team knows about: there or not.</summary>
        Unsure,
    }

    /// <summary>One place something comes back to.</summary>
    public struct ReturnMark
    {
        public ReturnKind Kind;
        /// <summary>On the ground, in metres.</summary>
        public Vec2 Position;
        public ReturnState State;
        /// <summary>Whole seconds until it comes, rounded up; 0 unless it is waited for.</summary>
        public int Seconds;
        /// <summary>Whose knight it is; neutral for everything else.</summary>
        public BarSide Side;

        /// <summary>It comes within <see cref="ReturnsClock.SoonSeconds"/>.</summary>
        public bool IsSoon => State == ReturnState.Waiting && Seconds <= ReturnsClock.SoonSeconds;
    }

    /// <summary>
    /// When the camps, the King's Hound, the Gaoler, the Hollow Crown and a fallen knight come back, by their places (asked
    /// for by the owner 2026-12-29). The own half's camps, the pits, the Crown and the knights are in the public news. Of the
    /// enemy's half a team is told nothing, so this counts as a player would: every camp's first time is on the map, and one
    /// whose every creature the team saw fall comes back its own time after the last. Of any other it says that it does not
    /// know. The marks are the same ones, in the same order, all through a match; updating allocates nothing.
    /// </summary>
    public sealed class ReturnsClock
    {
        public const int SoonSeconds = 15;

        /// <summary>A camp of the enemy's half, as the team has seen it.</summary>
        private struct Watched
        {
            /// <summary>When it comes back; past, it may be there or not.</summary>
            public long BackAt;
            public long LastFall;
            public int Fallen;
            public int Members;
            public long RespawnTicks;
            public bool Seen;
        }

        private readonly MapDefinition _map;
        private readonly ReturnMark[] _marks;
        private readonly Watched[] _watched;
        private readonly Vec2[] _knights = new Vec2[3];
        private readonly bool[] _hasKnight = new bool[3];
        // Per unit slot: the creature of a camp last seen there, and which camp's it is.
        private readonly UnitId[] _creature = new UnitId[Snapshot.MaxUnits];
        private readonly int[] _campOf = new int[Snapshot.MaxUnits];

        public ReturnsClock(GameContent content)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            _map = content.Map;
            _watched = new Watched[_map.Camps.Count];
            for (int i = 0; i < _watched.Length; i++)
            {
                _watched[i].Members = content.Monsters.TryGetCamp(_map.Camps[i].Monster, out CampDefinition? camp) ? camp!.Members.Length : 0;
                _watched[i].BackAt = SimInfo.SecondsToTicks(_map.Camps[i].FirstSpawnSeconds);
                _watched[i].RespawnTicks = SimInfo.SecondsToTicks(_map.Camps[i].RespawnSeconds);
            }
            if (content.Structures.TryGet(KnightSystem.Id, out _))
                foreach (StructurePlacement s in _map.Structures)
                    if (s.Kind == StructureKind.Throne) _hasKnight[(int)s.Team] = KnightSystem.TryHome(_map, s, out _knights[(int)s.Team]);
            _marks = new ReturnMark[_watched.Length + MatchNews.MaxPits + 1 + 2];
        }

        public int Count { get; private set; }
        public ref readonly ReturnMark this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _marks[index];
            }
        }

        /// <param name="snapshot">The newest one.</param>
        /// <param name="view">The match as of it.</param>
        public void Update(Snapshot snapshot, ClientMatchView view)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (view == null) throw new ArgumentNullException(nameof(view));
            CountTheFallen(snapshot);
            LookAround(view);
            MatchNews news = view.News;
            Count = 0;
            for (int i = 0; i < news.CampCount; i++)
            {
                JungleCamp camp = news.Camp(i);
                if (camp.Side == view.Team) Add(ReturnKind.Camp, camp.Position, camp.NextSpawnTick, view.Tick);
                else if (_watched[i].Seen || _watched[i].BackAt > view.Tick) Add(ReturnKind.Camp, camp.Position, _watched[i].BackAt, view.Tick);
                else _marks[Count++] = new ReturnMark { Kind = ReturnKind.Camp, Position = camp.Position, State = ReturnState.Unsure, Side = BarSide.Neutral };
            }
            for (int i = 0; i < news.PitCount; i++)
            {
                MonsterPit pit = news.Pit(i);
                Add(pit.Kind == GreatMonster.Hound ? ReturnKind.Hound : ReturnKind.Gaoler, pit.Position, pit.NextSpawnTick, view.Tick);
            }
            if (news.HasCrown) Add(ReturnKind.Crown, news.CrownPosition, news.CrownSpawnTick, view.Tick);
            for (int t = 1; t <= 2; t++)
            {
                if (!_hasKnight[t]) continue;
                Add(ReturnKind.Knight, _knights[t], news.KnightBackAt((TeamId)t), view.Tick);
                _marks[Count - 1].Side = (TeamId)t == view.Team ? BarSide.Ally : BarSide.Enemy;
            }
        }

        /// <summary>
        /// One seen before and named among the fallen is counted once. Those of two spawns are never taken for one: from the
        /// first that falls to the next spawn is at least the camp's whole time.
        /// </summary>
        private void CountTheFallen(Snapshot snapshot)
        {
            for (int i = 0; i < snapshot.FallenCount; i++)
            {
                FallenView fell = snapshot.Fallen(i);
                int slot = fell.Id.Index;
                if (_creature[slot] != fell.Id) continue;
                _creature[slot] = UnitId.None;
                ref Watched camp = ref _watched[_campOf[slot]];
                if (fell.Tick - camp.LastFall >= camp.RespawnTicks) camp.Fallen = 0;
                camp.LastFall = fell.Tick;
                if (++camp.Fallen == camp.Members) camp.BackAt = fell.Tick + camp.RespawnTicks;
            }
        }

        /// <summary>Which creatures of the camps the team sees now, and whose they are: the nearest camp's, since none strays further than its leash.</summary>
        private void LookAround(ClientMatchView view)
        {
            for (int i = 0; i < _watched.Length; i++) _watched[i].Seen = false;
            for (int i = 0; i < view.Count; i++)
            {
                ref readonly KnownUnit k = ref view[i];
                if (k.View.Team != TeamId.Neutral) continue;
                int camp = CampAt(k.View.Position);
                if (camp < 0) continue; // one of the great ones, in its pit
                _watched[camp].Seen = true;
                _creature[k.View.Id.Index] = k.View.Id;
                _campOf[k.View.Id.Index] = camp;
            }
        }

        private int CampAt(Vec2 place)
        {
            int nearest = -1;
            float reach = MonsterSystem.Reach;
            for (int i = 0; i < _map.Camps.Count; i++)
            {
                float away = Vec2.Distance(place, _map.Camps[i].Position);
                if (away >= reach) continue;
                (nearest, reach) = (i, away);
            }
            return nearest;
        }

        /// <param name="at">When it comes; past, or 0, it is there.</param>
        private void Add(ReturnKind kind, Vec2 position, long at, long tick)
        {
            int seconds = EventsHud.Left(at, tick);
            _marks[Count++] = new ReturnMark
            {
                Kind = kind, Position = position, State = seconds > 0 ? ReturnState.Waiting : ReturnState.There, Seconds = seconds, Side = BarSide.Neutral,
            };
        }
    }
}
