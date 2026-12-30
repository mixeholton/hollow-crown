using System;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>One mark as the view draws it over a unit: a picture, and how much of it there is.</summary>
    public struct SceneMark
    {
        public UnitId Unit;
        public MarkKind Kind;
        /// <summary>The ability, or the piece of Regalia, whose picture and colour it has.</summary>
        public string Picture;
        public int Colour;
        /// <summary>What is counted: so many lit of so many. 0 of 0 for what is not.</summary>
        public int Lit, Pips;
        /// <summary>0 to 1 of what fills or runs out; below 0 for what is counted, and for what only is there.</summary>
        public float Share;
        /// <summary>It is about to matter: the row is full but for one, the sentence passes, the hour strikes.</summary>
        public bool Ripe;
        /// <summary>To whom a thread leads, if that one is seen; none for every other mark.</summary>
        public UnitId Other;
    }

    /// <summary>
    /// What has been left on the units and must be reckoned with (<see cref="MarkView"/>): the newest snapshot's marks,
    /// told as pictures with pips or a share. Nothing is allocated per frame.
    /// </summary>
    public sealed class MarksScene
    {
        /// <summary>Its last second is told apart.</summary>
        public const float RipeSeconds = 1f;
        private const int RallyColour = 0xF0923C, FesterColour = 0xA6BE4B;

        public static int ColourOf(MarkKind kind) => kind == MarkKind.Rally ? RallyColour : kind == MarkKind.Festering ? FesterColour : EffectLooks.ColourOf(PictureOf(kind));

        private readonly SceneMark[] _marks = new SceneMark[Snapshot.MaxMarks];

        public int Count { get; private set; }
        public ref readonly SceneMark this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _marks[index];
            }
        }

        /// <summary>The ability, or the piece, that leaves it, for its picture.</summary>
        public static string PictureOf(MarkKind kind) => kind switch
        {
            MarkKind.Prophecy => "ysolt.foretell",
            MarkKind.Hour => "lambert.mark_the_hour",
            MarkKind.Acid => "aldous.vitriol",
            MarkKind.Threads => "ilse.reel_in",
            MarkKind.Blows => "wat.third_blow",
            MarkKind.Sentence => "mordaunt.execution",
            MarkKind.Advance => "grael.oath_of_advance",
            MarkKind.Guard => "grael.oath_of_guard",
            MarkKind.Vow => "wren.vow",
            MarkKind.Bell => "tobias.toll",
            MarkKind.Plates => "hob.kiln",
            MarkKind.Wound => "rolf.cleaver",
            MarkKind.Edge => "rafe.whetstone",
            MarkKind.Tub => "joan.slops",
            MarkKind.Heat => "osric.the_forge",
            MarkKind.Tied => "isolde.thread",
            MarkKind.Bees => "agnes.guards",
            MarkKind.Cask => "cuthbert.stave_in",
            MarkKind.LowNotes => "cecily.deep_pipe",
            MarkKind.MiddleNotes => "cecily.middle_voice",
            MarkKind.HighNotes => "cecily.high_reed",
            MarkKind.Chained => "godwin.shackle",
            MarkKind.Likeness => "griselda.likeness",
            MarkKind.WolfPelt => "hedda.wolfskin",
            MarkKind.StonePelt => "hedda.stoneskin",
            MarkKind.RavenPelt => "hedda.feathers",
            MarkKind.BoarPelt => "hedda.boarhide",
            MarkKind.Debt => "ambrose.handful_of_coin",
            MarkKind.Ledger => "ambrose.call_it_in",
            MarkKind.LeansLeft => "gisela.leans_left",
            MarkKind.LeansRight => "gisela.leans_right",
            MarkKind.Roll => "hugh.spoke",
            MarkKind.Taper => "mabel.taper",
            MarkKind.WindproofTaper => "mabel.every_candle",
            MarkKind.Post => "ingram.stand_fast",
            MarkKind.Visited => "tibb.bad_news",
            MarkKind.Flood => "alard.spring_tide",
            MarkKind.Ebb => "alard.wade",
            MarkKind.Shots => "fitch.squib",
            MarkKind.Loading => "fitch.fresh_fuses",
            MarkKind.Fireworks => "fitch.grand_finale",
            MarkKind.Steps => "florian.in_step",
            MarkKind.Music => "florian.the_last_waltz",
            MarkKind.Scared => "mags.off_you_go",
            MarkKind.Burden => "capel.lay_it_on_me",
            MarkKind.Coat => "duke.the_whole_duke",
            MarkKind.Rally => "regalia.last_ember",
            MarkKind.Festering => "regalia.rusty_nail",
            _ => "linnet.stiletto",
        };

        /// <param name="tick">The moment the units' own state is drawn at: what is counted down is counted to there.</param>
        public void Update(Snapshot? newest, double tick)
        {
            Count = 0;
            if (newest == null) return;
            for (int i = 0; i < newest.MarkCount; i++)
            {
                ref readonly MarkView v = ref newest.Mark(i);
                ref SceneMark m = ref _marks[Count++];
                m = new SceneMark { Unit = v.Unit, Kind = v.Kind, Other = v.Other, Picture = PictureOf(v.Kind), Colour = ColourOf(v.Kind), Share = -1f };
                float left = v.Until == 0 ? float.MaxValue : (float)Math.Max(0, (v.Until - tick) * SimInfo.SecondsPerTick);
                switch (v.Kind)
                {
                    case MarkKind.Acid:
                    case MarkKind.Threads:
                    case MarkKind.Blows:
                    case MarkKind.Tub:
                    case MarkKind.Heat:
                    case MarkKind.Post:
                    case MarkKind.LowNotes:
                    case MarkKind.MiddleNotes:
                    case MarkKind.HighNotes:
                        (m.Lit, m.Pips) = (v.Amount, v.Of);
                        m.Ripe = v.Amount >= (v.Kind == MarkKind.Blows ? v.Of - 1 : v.Of);
                        break;
                    case MarkKind.Steps:
                        (m.Lit, m.Pips) = (v.Amount, v.Of);
                        m.Ripe = v.Amount == v.Of - 1; // the next is a flourish
                        break;
                    case MarkKind.Shots:
                        (m.Lit, m.Pips) = (v.Amount, v.Of);
                        m.Ripe = v.Amount == 1; // it bursts, and then he loads
                        break;
                    case MarkKind.Burden:
                        (m.Lit, m.Pips) = (v.Amount, v.Of);
                        m.Ripe = left <= RipeSeconds; // he drops it
                        break;
                    case MarkKind.Plates:
                        (m.Lit, m.Pips) = (v.Amount, v.Of);
                        m.Ripe = v.Amount == 0; // now is the time to use an ability on him
                        break;
                    case MarkKind.Edge:
                        m.Share = v.Of > 0 ? v.Amount / (float)v.Of : 0f;
                        break;
                    case MarkKind.Prophecy:
                    case MarkKind.Sentence:
                    case MarkKind.Bell:
                    case MarkKind.Cask:
                    case MarkKind.Debt:
                    case MarkKind.Ledger:
                    case MarkKind.Roll:
                        m.Share = v.Of > 0 ? v.Amount / (float)v.Of : 0f;
                        m.Ripe = v.Amount >= v.Of || (v.Kind == MarkKind.Prophecy && left <= RipeSeconds);
                        break;
                    case MarkKind.Unseen:
                    case MarkKind.WolfPelt:
                    case MarkKind.StonePelt:
                    case MarkKind.RavenPelt:
                    case MarkKind.BoarPelt:
                    case MarkKind.LeansLeft:
                    case MarkKind.LeansRight:
                        break;
                    default:
                        m.Share = v.Of > 0 ? Math.Min(1f, left / (float)(v.Of * SimInfo.SecondsPerTick)) : 0f;
                        m.Ripe = left <= RipeSeconds;
                        break;
                }
            }
        }
    }
}
