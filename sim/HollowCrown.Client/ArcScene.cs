using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;
using HollowCrown.Net;

namespace HollowCrown.Client
{
    /// <summary>One line lightning can run along, as the view draws it: where it would strike, and where it just did.</summary>
    public struct SceneArc
    {
        public TeamId Team;
        public Vec2 From, To;
        /// <summary>Metres, as wide as it strikes: a body is hit if any part of it is on it.</summary>
        public float Width;
        /// <summary>1 as the lightning runs along it, down to 0 in <see cref="CastScene.BurstSeconds"/>; 0 while it only waits.</summary>
        public float Strike;
        /// <summary>No lightning but Isolde's thread between two she has tied: at the height of a waist, and it strikes nobody.</summary>
        public bool IsThread;
        /// <summary>The long saw between two bodies of one Claimant: always there, and it strikes when they draw it.</summary>
        public bool IsSaw;
    }

    /// <summary>
    /// The threads between those Isolde has tied, and the lines between Emeric and his rods, and from rod to rod (<see cref="ArcEffect"/>), and the saw
    /// between the Sawyers, from the units drawn: both sides see where not to stand. The wire does not say whose a rod is: of two Emerics on one side each is drawn with
    /// both's. No allocation after construction.
    /// </summary>
    public sealed class ArcScene
    {
        public const int MaxArcs = 32;
        /// <summary>Metres: a thread is only looked at.</summary>
        public const float ThreadWidth = 0.07f;

        private readonly int _rod;
        /// <summary>By wire ability: the lightning, or null; and by wire archetype, whether that Claimant has any.</summary>
        private readonly ArcEffect?[] _arcs;
        private readonly bool[] _throws;
        private readonly ArcEffect? _arc;
        /// <summary>By the archetype of a first body: what runs between it and the others, of its first ability that has such; or null.</summary>
        private readonly ArcEffect?[] _saws;
        private readonly SceneArc[] _lines = new SceneArc[MaxArcs];
        private readonly Vec2[] _ends = new Vec2[ArcEffect.MostEnds];

        public ArcScene(GameContent content, WireContent wire)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (wire == null) throw new ArgumentNullException(nameof(wire));
            _arcs = new ArcEffect?[wire.AbilityCount];
            _throws = new bool[wire.ArchetypeCount];
            _saws = new ArcEffect?[wire.ArchetypeCount];
            for (int i = 1; i < _throws.Length; i++)
                if (wire.Archetype(i) == SummonKinds.Rod) _rod = i;
            for (int c = 0; c < content.Claimants.Count; c++)
            {
                ClaimantDefinition claimant = content.Claimants[c];
                for (int k = 0; k < claimant.KitCount; k++)
                    foreach (IEffect effect in claimant.Kit(k).Effects)
                        if (effect is ArcEffect arc)
                        {
                            _arcs[wire.AbilityIndex(claimant.Kit(k).Id)] = arc;
                            int who = wire.ArchetypeIndex(claimant.Id);
                            if (arc.Between == ArcEnds.Bodies) _saws[who] ??= arc;
                            else (_arc, _throws[who]) = (arc, true);
                        }
            }
        }

        public int Count { get; private set; }
        public ref readonly SceneArc this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _lines[index];
            }
        }

        /// <param name="units">The units of this frame.</param>
        /// <param name="casts">And the casts: what has gone off runs along the lines.</param>
        /// <param name="marks">And the marks: a thread is one on each of two.</param>
        public void Update(UnitScene units, CastScene casts, MarksScene marks)
        {
            if (units == null) throw new ArgumentNullException(nameof(units));
            if (casts == null) throw new ArgumentNullException(nameof(casts));
            if (marks == null) throw new ArgumentNullException(nameof(marks));
            Count = 0;
            Threads(units, marks);
            Saws(units, casts);
            if (_arc == null) return;
            for (TeamId team = TeamId.Team1; team <= TeamId.Team2; team++) Lines(units, team, StrikeOf(casts, team, ArcEnds.Rods, out _));
        }

        /// <summary>From every body to every other of the same Claimant.</summary>
        private void Saws(UnitScene units, CastScene casts)
        {
            for (int i = 0; i < units.Count; i++)
            {
                ref readonly SceneUnit u = ref units[i];
                if (u.Body == 0 || u.Whole.IsNone || u.Dead || u.Hidden) continue;
                ArcEffect? saw = _saws[units.Looks.Wire.FirstBody(u.Archetype)];
                if (saw == null) continue;
                float strike = StrikeOf(casts, u.Team, ArcEnds.Bodies, out ArcEffect? drawn);
                for (int k = 0; k < units.Count && Count < MaxArcs; k++)
                {
                    if (units[k].Body >= u.Body || units[k].Whole != u.Whole || units[k].Kind != UnitKind.Claimant) continue;
                    _lines[Count++] = new SceneArc { Team = u.Team, From = units[k].Position, To = u.Position, Width = (drawn ?? saw).Width, Strike = strike, IsSaw = true };
                }
            }
        }

        private void Threads(UnitScene units, MarksScene marks)
        {
            for (int i = 0; i < marks.Count && Count < MaxArcs; i++)
            {
                ref readonly SceneMark m = ref marks[i];
                if (!Snapshot.Leads(m.Kind) || Told(marks, i) || !Place(units, m.Unit, out Vec2 from, out TeamId team) || !Place(units, m.Other, out Vec2 to, out _)) continue;
                _lines[Count++] = new SceneArc { Team = team, From = from, To = to, Width = ThreadWidth, IsThread = true };
            }
        }

        /// <summary>Of two who are tied to each other the second says nothing new.</summary>
        private static bool Told(MarksScene marks, int index)
        {
            for (int i = 0; i < index; i++)
                if (marks[i].Kind == MarkKind.Tied && marks[i].Unit == marks[index].Other && marks[i].Other == marks[index].Unit) return true;
            return false;
        }

        private static bool Place(UnitScene units, UnitId id, out Vec2 place, out TeamId team)
        {
            for (int i = 0; i < units.Count; i++)
            {
                ref readonly SceneUnit u = ref units[i];
                if (u.Id != id || u.Dead || u.Hidden) continue;
                (place, team) = (u.Position, u.Team);
                return true;
            }
            (place, team) = (default, default);
            return false;
        }

        private float StrikeOf(CastScene casts, TeamId team, ArcEnds between, out ArcEffect? by)
        {
            float strike = 0f;
            by = null;
            for (int i = 0; i < casts.Count; i++)
            {
                ref readonly SceneCast c = ref casts[i];
                if (c.Team != team || c.Age < 0f || !(_arcs[c.Ability] is ArcEffect arc) || arc.Between != between || 1f - c.Age / CastScene.BurstSeconds <= strike) continue;
                strike = 1f - c.Age / CastScene.BurstSeconds;
                by = arc;
            }
            return strike;
        }

        private void Lines(UnitScene units, TeamId team, float strike)
        {
            int count = 0;
            for (int i = 0; i < units.Count && count < _ends.Length; i++)
            {
                ref readonly SceneUnit u = ref units[i];
                if (u.Team == team && !u.Dead && !u.Hidden && (u.Archetype == _rod || _throws[u.Archetype])) _ends[count++] = u.Position;
            }
            float reach = _arc!.Reach.At(1);
            for (int a = 0; a < count; a++)
                for (int b = a + 1; b < count; b++)
                    if (Count < MaxArcs && Vec2.DistanceSquared(_ends[a], _ends[b]) <= reach * reach)
                        _lines[Count++] = new SceneArc { Team = team, From = _ends[a], To = _ends[b], Width = _arc.Width, Strike = strike };
        }
    }
}
