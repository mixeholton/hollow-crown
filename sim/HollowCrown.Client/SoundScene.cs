using System;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>One sound that begins this frame.</summary>
    public struct SceneSound
    {
        /// <summary>For <see cref="SoundBook"/>.</summary>
        public int Sound;
        public SoundRank Rank;
        /// <summary>0 to 1.</summary>
        public float Gain;
        /// <summary>−1 left to 1 right.</summary>
        public float Pan;
        /// <summary>1 as made; a little beside it, so that the same never sounds the same twice.</summary>
        public float Pitch;
        /// <summary>Any number from 0 up, to choose among a sound's variants.</summary>
        public int Variant;
    }

    /// <summary>
    /// What is heard (docs/THEME.md §6), read each frame from what is drawn: a blow sounds as it is seen to land, a spell as
    /// it is seen to go off. Things on the map are heard from where the camera looks: whole within
    /// <see cref="WholeMetres"/>, fainter to <see cref="FarthestMetres"/>, so beyond the edge of the screen as well, and from their side. What concerns
    /// the player alone is not of any place. No sound of what was before the first frame. No allocation after construction.
    /// </summary>
    public sealed partial class SoundScene
    {
        public const int MaxSounds = 24;
        public const float WholeMetres = 10f, FarthestMetres = 28f;
        /// <summary>This far to the side it comes from that side, as far as anything does.</summary>
        public const float SideMetres = 16f, MostPan = 0.75f;
        /// <summary>A Claimant takes a step so often.</summary>
        public const float StepMetres = 1.25f;
        private const float Faintest = 0.04f;
        /// <summary>A longer pause than this is not made up for.</summary>
        private const double LongestTicks = 1.5 * SimInfo.TicksPerSecond;

        private struct Known
        {
            public UnitId Id;
            public int Health;
            public Vec2 Position;
            public UnitKind Kind;
            public TeamId Team;
            public bool Dead;
            public float Walked;
            public double BlowAt;
            public bool Struck;
            /// <summary>When its voice was last heard, and when it will be pleased; both in ticks.</summary>
            public double SpokeAt, PleasedAt;
            /// <summary>Of the last rally heard (<see cref="MarkKind.Rally"/>), when it ends.</summary>
            public long RallyUntil;
        }

        private readonly SoundBook _book;
        private readonly EffectLooks _looks;
        private readonly Known[] _known = new Known[Snapshot.MaxUnits];
        private readonly SceneSound[] _sounds = new SceneSound[MaxSounds];
        private readonly double[] _last;
        private readonly SoundRank[] _lastRank;
        private double _now = double.NegativeInfinity;
        private Vec2 _ear;
        private uint _chance = 1;

        public SoundScene(SoundBook book, EffectLooks looks)
        {
            _book = book ?? throw new ArgumentNullException(nameof(book));
            _looks = looks ?? throw new ArgumentNullException(nameof(looks));
            _last = new double[book.Count];
            _lastRank = new SoundRank[book.Count];
            Array.Fill(_last, double.NegativeInfinity);
        }

        public SoundBook Book => _book;
        public int Count { get; private set; }
        public ref readonly SceneSound this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _sounds[index];
            }
        }

        /// <summary>1 while the player fights a Claimant or a structure, falling to 0 over <see cref="FightSeconds"/>.</summary>
        public float Fight { get; private set; }
        public const float FightSeconds = 6f;
        private double _foughtAt = double.NegativeInfinity;
        /// <summary>The player lost health this frame.</summary>
        private bool _hurt;

        /// <param name="interpolator">The moment drawn.</param>
        /// <param name="units">The units of the same frame.</param>
        /// <param name="newest">The newest snapshot; null before there is one.</param>
        /// <param name="hits">What the player hit, of the same frame.</param>
        /// <param name="ear">Where the camera looks.</param>
        /// <param name="pings">What the team points out, as of the newest snapshot.</param>
        /// <param name="journeys">Who is about to be elsewhere, of the same frame.</param>
        public void Update(SnapshotInterpolator interpolator, UnitScene units, Snapshot? newest, HitScene hits, OwnHud hud, EventsHud events, Vec2 ear, PingsHud? pings = null, BeatPulse? beat = null, JourneyScene? journeys = null)
        {
            if (interpolator == null) throw new ArgumentNullException(nameof(interpolator));
            if (units == null) throw new ArgumentNullException(nameof(units));
            if (hits == null) throw new ArgumentNullException(nameof(hits));
            if (hud == null) throw new ArgumentNullException(nameof(hud));
            if (events == null) throw new ArgumentNullException(nameof(events));
            Count = 0;
            Snapshot? from = interpolator.From;
            if (from == null || newest == null) return;
            double before = _now;
            _now = interpolator.RenderTick;
            _ear = ear;
            bool quiet = _now < before || _now - before > LongestTicks;
            if (quiet)
            {
                Array.Fill(_last, double.NegativeInfinity);
                _foughtAt = double.NegativeInfinity;
            }
            for (int i = 0; i < units.GoneCount; i++) Gone(units.Gone(i), units.GoneFell(i), quiet);
            _hurt = false;
            for (int i = 0; i < units.Count; i++) Look(in units[i], from[interpolator[i].Index].Health, hud.Id, quiet);
            if (_hurt && FoeIsNear(units, units.Find(hud.Id))) _foughtAt = _now;
            if (!quiet)
            {
                Casts(units, newest, before, hud.Id);
                Rallies(units, newest, hud.Id);
                if (_now > before) Hits(hits); // a frame in which no time passes shows the same blows again
            }
            News(newest, hud, events, quiet);
            if (journeys != null) Journeys(journeys, newest, quiet);
            if (pings != null) Pointed(pings, quiet);
            if (beat != null) Beat(beat, !quiet && !hud.IsDead && FoeIsNear(units, units.Find(hud.Id)));
            Fight = (float)Math.Clamp(1 - (_now - _foughtAt) * SimInfo.SecondsPerTick / FightSeconds, 0, 1);
        }

        private void Gone(UnitId id, bool fell, bool quiet)
        {
            ref Known k = ref _known[id.Index];
            if (k.Id != id) return;
            // A Claimant who falls lies there: one that is gone was a likeness.
            if (fell && !quiet && k.Kind == UnitKind.Claimant) At(Cue.FallLikeness, SoundRank.Ally, k.Position);
            else if (fell && !quiet) At(k.Kind == UnitKind.Monster ? Cue.FallMonster : Cue.FallLevy, SoundRank.Levy, k.Position);
            k = default;
        }

        private void Look(in SceneUnit u, int health, UnitId own, bool quiet)
        {
            ref Known k = ref _known[u.Id.Index];
            bool mine = u.IsOf(own);
            if (k.Id != u.Id || quiet)
                k = new Known { Id = u.Id, Health = health, Dead = u.Dead, Position = u.Position, BlowAt = BlowAt(in u), SpokeAt = double.NegativeInfinity, PleasedAt = double.PositiveInfinity, Struck = u.Act != ActKind.Attack || u.ActAge >= u.ActWindup };
            else
            {
                if (u.Dead && !k.Dead) Falls(in u, ref k, mine);
                else if (health < k.Health && !u.Dead) Hurt(in u, ref k, mine, (k.Health - health) / Math.Max(1f, k.Health));
                Strike(in u, ref k, mine);
                Walk(in u, ref k, mine);
                Pleased(in u, ref k, mine);
            }
            k.Kind = u.Kind;
            k.Team = u.Team;
            k.Health = health;
            k.Dead = u.Dead;
            k.Position = u.Position;
        }

        private void Falls(in SceneUnit u, ref Known k, bool mine)
        {
            Speak(in u, ref k, VoiceKind.Fall, mine, 0f);
            if (mine) Flat(Cue.Death, SoundRank.Danger);
            else if (u.Kind == UnitKind.Structure) At(Cue.FallBulwark, SoundRank.EnemyUltimate, u.Position);
            else if (u.Kind == UnitKind.Claimant) At(Cue.FallClaimant, SoundRank.EnemyUltimate, u.Position);
        }

        private void Hurt(in SceneUnit u, ref Known k, bool mine, float share)
        {
            if (share >= HurtShare) Speak(in u, ref k, VoiceKind.Hurt, mine, HurtSeconds);
            _hurt |= mine;
            if (mine) Flat(Cue.HurtMe, SoundRank.Danger, 0.45f + Math.Min(0.55f, 4f * share));
            else if (u.Kind == UnitKind.Claimant) At(Cue.HitClaimant, SoundRank.Ally, u.Position, 0.7f);
            else if (u.Kind == UnitKind.Structure) At(Cue.HitStone, SoundRank.Ally, u.Position, 0.7f);
            else At(u.Kind == UnitKind.Monster ? Cue.HitMonster : Cue.HitLevy, SoundRank.Levy, u.Position, 0.6f);
        }

        private static bool FoeIsNear(UnitScene units, int me)
        {
            for (int i = 0; me >= 0 && i < units.Count; i++)
                if (units[i].Kind == UnitKind.Claimant && units[i].Team != units[me].Team && !units[i].Dead && (units[i].Position - units[me].Position).Length < WholeMetres) return true;
            return false;
        }

        private double BlowAt(in SceneUnit u) => _now + (u.ActWindup - u.ActAge) * SimInfo.TicksPerSecond;

        /// <summary>A Claimant's or a Bulwark's basic attack, as the blow leaves the hand.</summary>
        private void Strike(in SceneUnit u, ref Known k, bool mine)
        {
            if (u.Act != ActKind.Attack)
            {
                k.Struck = true;
                return;
            }
            double blow = BlowAt(in u);
            if (Math.Abs(blow - k.BlowAt) > 2)
            {
                k.BlowAt = blow;
                k.Struck = _now - blow > 6; // one so old was before it came into sight
            }
            if (k.Struck || u.ActAge < u.ActWindup) return;
            k.Struck = true;
            if (u.Kind == UnitKind.Structure) At(Cue.SwingBulwark, SoundRank.Ally, u.Position);
            else if (u.Kind == UnitKind.Claimant) At(_book.OfAttack(u.Archetype), mine ? SoundRank.Mine : SoundRank.Ally, u.Position, mine ? 1f : 0.7f);
            Speak(in u, ref k, VoiceKind.Effort, mine, EffortSeconds);
        }

        private void Walk(in SceneUnit u, ref Known k, bool mine)
        {
            if (u.Kind != UnitKind.Claimant || u.Dead || u.Snapped) return;
            float metres = (u.Position - k.Position).Length;
            if (metres > 2f) return; // home again, or thrown there in no time
            k.Walked += metres;
            if (k.Walked < StepMetres) return;
            k.Walked -= StepMetres;
            At(Cue.Step, SoundRank.Ambience, u.Position, mine ? 1f : 0.6f);
        }

        private void Casts(UnitScene units, Snapshot newest, double before, UnitId own)
        {
            int me = units.Find(own);
            for (int i = 0; i < newest.CastCount; i++)
            {
                ref readonly CastView c = ref newest.Cast(i);
                int by = units.Find(c.Source);
                bool mine = !c.Source.IsNone && (c.Source == own || (by >= 0 && units[by].IsOf(own))), foe = c.Team != newest.Team;
                bool atMe = foe && me >= 0 && !units[me].Dead && AimsAtAny(in c, units, own);
                if (c.Windup > 0 && c.Tick > before && c.Tick <= _now)
                {
                    if (by >= 0) At(_book.OfWindup(units[by].Archetype), mine ? SoundRank.Mine : SoundRank.Ally, units[by].Position, mine ? 1f : 0.8f);
                    if (atMe) Flat(Cue.DangerSpell, SoundRank.Danger);
                }
                long off = c.Tick + c.Windup;
                if (off <= before || off > _now) continue;
                SoundRank rank = mine ? SoundRank.Mine : atMe ? SoundRank.Danger : foe && _looks[c.Ability].IsUltimate ? SoundRank.EnemyUltimate : SoundRank.Ally;
                At(_book.OfAbility(c.Ability), rank, mine && me >= 0 && _looks[c.Ability].OnSelf ? units[me].Position : c.At, rank == SoundRank.Ally ? 0.75f : 1f);
                if (by >= 0 && _looks[c.Ability].IsUltimate) Speak(in units[by], ref _known[c.Source.Index], VoiceKind.Effort, mine, 0f);
                if (atMe) _foughtAt = _now;
            }
        }

        /// <summary>Somebody who was nearly down is healed by what it holds: whoever fights it should know.</summary>
        private void Rallies(UnitScene units, Snapshot newest, UnitId own)
        {
            for (int i = 0; i < newest.MarkCount; i++)
            {
                ref readonly MarkView m = ref newest.Mark(i);
                int at = m.Kind == MarkKind.Rally ? units.Find(m.Unit) : -1;
                if (at < 0 || _known[m.Unit.Index].RallyUntil == m.Until) continue;
                _known[m.Unit.Index].RallyUntil = m.Until;
                if (m.Until - newest.Tick > Sim.Items.Healing.RallyTicks / 2) At(Cue.Rally, m.Unit == own ? SoundRank.Mine : SoundRank.EnemyUltimate, units[at].Position); // not one that comes into sight late
            }
        }

        private bool AimsAtAny(in CastView c, UnitScene units, UnitId own)
        {
            for (int i = 0; i < units.Count; i++) if (units[i].IsOf(own) && AimsAt(in c, in units[i])) return true;
            return false;
        }

        /// <summary>It is cast on the player, or on ground the player stands on.</summary>
        private bool AimsAt(in CastView c, in SceneUnit me)
        {
            if (c.Target == me.Id) return true;
            float radius = _looks[c.Ability].RadiusAt(c.Rank);
            return radius > 0f && !_looks[c.Ability].Helps && (c.At - me.Position).Length <= radius + me.Radius;
        }

        /// <summary>What the player hit: its own blows are heard over all others'.</summary>
        private void Hits(HitScene hits)
        {
            for (int i = 0; i < hits.PopCount; i++)
            {
                ref readonly ScenePop p = ref hits.Pop(i);
                if (p.Age > 0f) continue;
                UnitKind kind = _known[p.Target.Index].Id == p.Target ? _known[p.Target.Index].Kind : UnitKind.Levy;
                if (kind == UnitKind.Claimant || kind == UnitKind.Structure) _foughtAt = _now;
                if (p.Big) At(Cue.HitBig, SoundRank.Mine, p.Position);
                else At(kind == UnitKind.Claimant ? Cue.HitClaimant : kind == UnitKind.Structure ? Cue.HitStone : kind == UnitKind.Monster ? Cue.HitMonster : Cue.HitLevy, SoundRank.Mine, p.Position);
                if (p.Gold > 0) Flat(Cue.Gold, SoundRank.Mine);
            }
        }

        // ---------------------------------------------------------------- how loud, from where

        private void Flat(Cue cue, SoundRank rank, float gain = 1f) => Put((int)cue, rank, gain, 0f);

        private void At(Cue cue, SoundRank rank, Vec2 place, float gain = 1f) => At((int)cue, rank, place, gain);

        private void At(int sound, SoundRank rank, Vec2 place, float gain = 1f)
        {
            float far = (place - _ear).Length;
            float near = Math.Clamp((FarthestMetres - far) / (FarthestMetres - WholeMetres), 0f, 1f);
            Put(sound, rank, gain * near * near, Math.Clamp((place.X - _ear.X) / SideMetres, -1f, 1f) * MostPan);
        }

        private void Put(int sound, SoundRank rank, float gain, float pan)
        {
            if (sound < 0 || gain < Faintest) return;
            for (int i = 0; i < Count; i++)
                if (_sounds[i].Sound == sound)
                {
                    // Several at once are one, the most important of them.
                    if (rank > _sounds[i].Rank || rank == _sounds[i].Rank && gain > _sounds[i].Gain)
                        (_sounds[i].Rank, _sounds[i].Gain, _sounds[i].Pan) = (rank, gain, pan);
                    return;
                }
            // The same again too soon is left out, unless it matters more now.
            if ((_now - _last[sound]) * SimInfo.SecondsPerTick < _book.Gap(sound) && rank <= _lastRank[sound]) return;
            if (Count == MaxSounds) return;
            _last[sound] = _now;
            _lastRank[sound] = rank;
            _chance = _chance * 1664525 + 1013904223;
            uint dice = _chance >> 8;
            _sounds[Count++] = new SceneSound
            {
                Sound = sound, Rank = rank, Gain = gain, Pan = pan, Variant = (int)(dice & 0xFFF),
                Pitch = 1f + _book.Stray(sound) * ((dice >> 12) / 2048f - 1f),
            };
        }
    }
}
