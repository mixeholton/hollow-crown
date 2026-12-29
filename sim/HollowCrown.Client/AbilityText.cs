using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Text;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Devices;
using HollowCrown.Sim.Spells;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// What an ability does, in words, from its data alone: nobody writes a text by hand, so none goes out of date when a
    /// number is tuned, and a new Claimant's abilities have theirs at once. With the Claimant's stats the amounts are
    /// what it would deal now, before the target's armor or resist.
    /// </summary>
    public static class AbilityText
    {
        /// <summary>What casting takes, what it does at this rank (the first while not learned), what the next rank changes.</summary>
        public static string Of(AbilityDefinition ability, int rank, Func<StatId, float>? stats = null)
        {
            if (ability == null) throw new ArgumentNullException(nameof(ability));
            var words = new EffectWords(ability, rank, stats);
            string does = words.Whole();
            string text = HudText.Casting(ability, rank, stats?.Invoke(StatId.AbilityHaste) ?? 0f) + "\n\n" + does;
            string next = words.Next();
            if (next.Length == 0) return text;
            return text + (ability.IsSpell ? $"\n\nFrom level {SpellCatalogue.RankLevels[rank]}: " : "\n\nNext rank: ") + next;
        }

        /// <summary>What it does and nothing else: one blow of a rota (<see cref="Sim.Combat.BlowRota"/>).</summary>
        public static string Does(AbilityDefinition ability, int rank) => new EffectWords(ability, rank, null).Whole();

        /// <summary>What setting a device down does.</summary>
        public static string Set(DeviceDefinition device) => new EffectWords(device.Ability, 1, null).Whole();
    }

    /// <summary>Writes one ability's text. Units hit alike share a sentence: "The target takes 75 physical damage and is slowed by 30% for 1.5 s."</summary>
    internal sealed partial class EffectWords
    {
        /// <summary>Who an effect without a circle of its own lands on, and where circles are.</summary>
        private readonly struct Place
        {
            public readonly string Who, Around;
            public readonly bool Many;
            /// <summary>Beats of a circle counted together as "a second"; 0 when each is told by itself.</summary>
            public readonly float BeatsPerSecond;
            /// <summary>The radius of the circle one stands in: an effect as wide is on whoever is in it.</summary>
            public readonly float Circle;
            /// <summary>Where units of both sides meet it, " it hits" or " in it": each effect names the side it is for. "" for one side.</summary>
            public readonly string Both;

            public Place(string who, bool many, string around, float beats = 0f, float circle = 0f, string both = "")
            {
                Both = both;
                Who = who;
                Many = many;
                Around = around;
                BeatsPerSecond = beats;
                Circle = circle;
            }
        }

        /// <summary>A shot that may hit so many is said to hit all.</summary>
        private const int Unlimited = 12;

        /// <summary>Up to so many beats, this far apart, are counted out: "3 times 0.6 s apart".</summary>
        private const int CountedBeats = 4;
        private const float CountedInterval = 0.6f;

        private readonly AbilityDefinition _ability;
        private readonly int _rank;
        private readonly bool _hasNext;
        private readonly Func<StatId, float>? _stats;
        private readonly List<string> _next = new List<string>();

        public EffectWords(AbilityDefinition ability, int rank, Func<StatId, float>? stats)
        {
            _ability = ability;
            _rank = Math.Max(1, rank);
            _hasNext = !ability.IsCarried && rank >= 1 && rank < ability.MaxRank;
            _stats = stats;
        }

        public string Whole()
        {
            Targeting aim = _ability.Targeting;
            Place place = aim.Type switch
            {
                TargetingType.Self => new Place("you", true, ""),
                TargetingType.Unit => new Place(aim.Filter switch
                    {
                        TargetFilter.Ally or TargetFilter.Companion => "the ally",
                        TargetFilter.OwnLevy => "the Levy",
                        TargetFilter.Rival => "the enemy Claimant",
                        TargetFilter.Beast => "the monster or Levy",
                        _ => "the target",
                    }, false, aim.Filter == TargetFilter.Ally || aim.Filter == TargetFilter.Companion ? " of the ally" : " of the target"),
                _ => new Place("you", true, " of the spot"),
            };
            return Sentence((_ability.BodyName.Length == 0 ? "" : $"from where {_ability.BodyName} stands: ") + All(_ability.Effects, place));
        }

        /// <summary>What another rank changes: "damage 75 to 110, cooldown 5.5 to 5 s"; nothing at the last or before the first.</summary>
        public string Next()
        {
            if (!_hasNext) return "";
            float haste = _ability.IsSpell ? 0f : Math.Max(0f, _stats?.Invoke(StatId.AbilityHaste) ?? 0f);
            float sooner = 100f / (100f + haste);
            Note("cooldown", HudText.Number(_ability.Cooldown.At(_rank) * sooner, "0.#"), HudText.Number(_ability.Cooldown.At(_rank + 1) * sooner, "0.#"), " s");
            Changes("cost", _ability.Cost, "");
            return string.Join(", ", _next);
        }

        // ---------------------------------------------------------------- sentences

        private string All(IReadOnlyList<IEffect> effects, in Place place)
        {
            var sentences = new List<string>();
            var clauses = new List<string>();
            string who = "";
            for (int i = 0; i < effects.Count; i++)
            {
                if (Clause(effects[i], place, out string subject, out string clause))
                {
                    if (clauses.Count > 0 && subject != who) Close();
                    who = subject;
                    clauses.Add(clause);
                }
                else
                {
                    Close();
                    sentences.Add(Alone(effects[i], place));
                }
            }
            Close();
            for (int i = 1; i < sentences.Count; i++) sentences[i] = Capital(sentences[i]);
            return string.Join(". ", sentences);

            void Close()
            {
                if (clauses.Count == 0) return;
                sentences.Add(who + " " + And(clauses));
                clauses.Clear();
            }
        }

        /// <summary>An effect on units, as what happens to them; false for one that is a sentence of its own.</summary>
        private bool Clause(IEffect effect, in Place at, out string who, out string clause)
        {
            switch (effect)
            {
                case DamageEffect e:
                    who = Who(e.Area, e.Affects, at, out bool many);
                    clause = $"{(many ? "take" : "takes")} {Amount(e.Amount, e.Scaling, "damage", at)} {Kind(e.DamageType)} damage{Beat(at)}";
                    return true;
                case HealEffect e:
                    who = Who(e.Area, e.Affects, at, out many);
                    clause = $"{Are(many)} healed for {Amount(e.Amount, e.Scaling, "healing", at)}{Beat(at)}";
                    return true;
                case ShieldEffect e:
                    who = Who(e.Area, e.Affects, at, out many);
                    clause = $"{(many ? "gain" : "gains")} a shield of {Amount(e.Amount, e.Scaling, "shield", at)}{Lasting(e.Duration, at)}";
                    return true;
                case ModifyStatEffect e:
                    who = Who(e.Area, e.Affects, at, out many);
                    bool less = e.Value.At(_rank) < 0f;
                    clause = $"{(less ? many ? "lose" : "loses" : many ? "have" : "has")} {Change(e, at, less)}{Lasting(e.Duration, at)}";
                    return true;
                case KnockbackEffect e:
                    who = Who(e.Area, e.Affects, at, out many);
                    clause = e.Toward ? $"{Are(many)} drawn {Plain(e.Distance, "pull", " m")} in" : $"{Are(many)} pushed {Plain(e.Distance, "push", " m")} away" + (e.Turns ? " and turned round" : "");
                    return true;
                case ApplyStatusEffect e:
                    who = Who(e.Area, e.Affects, at, out many);
                    clause = Status(e, many, at) + Lasting(e.Duration, at);
                    return true;
                case CorrodeEffect e:
                    who = Who(e.Area, Affects.Enemies, at, out many);
                    clause = $"{(many ? "lose" : "loses")} {Share(e.Share, "acid")} of armor and resist each time, up to {e.Most} times over, until left alone for {Plain(e.Seconds, "lasts", " s")}";
                    return true;
                case SearEffect e:
                    who = Who(e.Area, Affects.Enemies, at, out many);
                    clause = $"{(many ? "take" : "takes")} {Amount(e.Amount, e.Scaling, "damage", at)} {Kind(e.DamageType)} damage{Beat(at)}, {Share(e.PerSplash, "burn")} more for each time {(many ? "their" : "its")} armor has been eaten at";
                    return true;
                case WoundEffect e:
                    who = Who(e.Area, Affects.Enemies, at, out many);
                    clause = $"{(many ? "bleed" : "bleeds")} {Amount(e.PerMetre, e.Scaling, "damage a metre", at)} physical damage for every metre {(many ? "they walk" : "it walks")}{Lasting(e.Duration, at)}";
                    return true;
                case ShatterEffect e:
                    who = Who(e.Area, Affects.Enemies, at, out many);
                    clause = $"{(many ? "take" : "takes")} {Amount(e.Amount, e.Scaling, "damage", at)} {Kind(e.DamageType)} damage and {Plain(e.PerPlate, "for each plate", "")} more for each plate of clay you wear, all of which burst";
                    return true;
                case WashEffect e:
                    who = Who(e.Area, Affects.Allies, at, out many);
                    clause = $"{Are(many)} washed clean of whatever ails {(many ? "them" : "it")}: slows, stuns and the like, poison, wounds and what takes from {(many ? "their" : "its")} stats (all of it goes into your tub, up to {TubState.Room} ills for {TubState.KeepsTicks / Sim.SimInfo.TicksPerSecond} s)";
                    return true;
                case SlopsEffect e:
                    who = Who(e.Area, Affects.Enemies, at, out many);
                    clause = $"{(many ? "get" : "gets")} every ill in your tub, for as long as was left of it but at most {Plain(e.Most, "lasts", " s")}, and the tub is empty";
                    return true;
                case TieEffect e:
                    who = Who(e.Area, Affects.Enemies, at, out many);
                    clause = (many ? "are tied in a ring, each to the next," : $"is tied to the nearest other enemy within {Plain(e.Reach, "reach", " m")} of it, a Claimant if there is one,") +
                             $" for {Plain(e.Duration, "lasts", " s")}: {Share(e.Share, "share")} of what hurts one hurts the other too, until they are over {Number(e.Snap)} m apart";
                    return true;
                case SwarmEffect e:
                    who = Who(e.Area, Affects.Allies, at, out many);
                    clause = $"{(many ? "have" : "has")} your bees about {(many ? "them" : "it")} for {Plain(e.Duration, "lasts", " s")}: at most every {Number(e.Every)} s, whoever hurts {(many ? "one of them" : "it")} from within {Number(e.Reach)} m {Tail(e.OnSting)}";
                    return true;
                case BroachEffect e:
                    who = Who(e.Area, Affects.Enemies, at, out many);
                    clause = $"{(many ? "take" : "takes")} {Amount(e.Amount, e.Scaling, "damage", at)} {Kind(e.DamageType)} damage and {Share(e.Share, "of the cask")} of what is in your cask besides, which is empty then";
                    return true;
                case ChainEffect e:
                    who = Who(e.Area, Affects.Enemies, at, out many);
                    clause = $"{(many ? "are" : "is")} chained to you for {Plain(e.Duration, "lasts", " s")}: at most every {Number(e.Every)} s, one who is over {Number(e.Length)} m away is jerked back to you and {Tail(e.OnJerk)}. A dash breaks the chain";
                    return true;
                case LendEffect e:
                    who = Who(e.Area, Affects.Enemies, at, out many);
                    clause = $"{(many ? "owe" : "owes")} you {Amount(e.Amount, e.Scaling, "loan", at)} more";
                    return true;
                case CollectEffect e:
                    who = Who(e.Area, Affects.Enemies, at, out many) + (many ? " who owe you anything" : ", if it owes you anything,");
                    clause = $"{(many ? "take" : "takes")} {Amount(e.Amount, e.Scaling, "damage", at)} {Kind(e.DamageType)} damage and {Share(e.Share, "of the debt")} of what {(many ? "they owe" : "it owes")}, and {(many ? "are" : "is")} quit of it";
                    return true;
                case TollEffect e:
                    who = Who(e.Area, Affects.Enemies, at, out many);
                    clause = $"{(many ? "take" : "takes")} {Share(e.Share, "bell")} of what your bell has stored as {Kind(e.DamageType)} damage" +
                             (e.OnFull.Length == 0 ? "" : ". If the bell was full, " + All(e.OnFull, at));
                    return true;
                default:
                    return ClauseOfTheEighth(effect, at, out who, out clause);
            }
        }

        private string Alone(IEffect effect, in Place at)
        {
            switch (effect)
            {
                case SpawnProjectileEffect e:
                    string hit = Side(e.Affects, e.MaxHits != 1);
                    return (e.Count > 1 ? $"{e.Count} fly side by side, and of each " : "") + All(e.OnHit, e.MaxHits == 1 ? new Place($"the first {hit} it hits", false, " of it") : new Place(e.MaxHits < Unlimited ? $"the first {e.MaxHits} {hit} it hits" : hit + " it hits", true, " of them", both: e.Affects == Affects.All ? " it hits" : "")) +
                           (e.Leap.At(_rank) > 0f ? $". Where it meets your looking glass it leaps on, up to {Plain(e.Leap, "leap", " m")}, at the nearest enemy" : "") +
                           (e.Returns ? ". Then it swings back to where you stand and may hit each of them once more" : "");
                case SpawnAreaEffect e: return Circle(e, at);
                case GlyphEffect e: return Glyph(e);
                case GreaseEffect e:
                    return $"for {Plain(e.Duration, "lasts", " s")} " + (e.Full ? "you roll as if from a full run, and no blow uses it up" : "neither a turn nor standing still costs you your run");
                case ShuffleEffect e:
                    return $"enemy Claimants within {Number(e.Area.Radius)} m{at.Around} change places, each to where the next stood; one alone changes places with you";
                case DashEffect e:
                    return $"you dash {(e.Mode == DashMode.Full ? "" : "up to ")}{Plain(e.Distance, "dash", " m")}{(_ability.Targeting.Type == TargetingType.Unit ? " to " + at.Who : "")}";
                case StepEffect e: return $"you are at once up to {Plain(e.Distance, "step", " m")} further, through walls and bodies";
                case ToBulwarkEffect _: return $"after {Number(_ability.CastTime)} s you come out beside the Bulwark of your side nearest to the spot, however far. Being stunned or silenced breaks it, and so does standing still on purpose (S). It costs you nothing then";
                case RaiseWallEffect e when e.Cloth:
                    return $"a curtain {Plain(e.Length, "curtain", " m")} long hangs across the way for {Plain(e.Duration, "lasts", " s")}. Anyone may walk through it, nobody sees through it, and it stops the enemy's shots, but not attacks";
                case AllBlowsEffect e:
                    return $"for {Plain(e.Duration, "lasts", " s")} each of your attacks carries all three heads at once";
                case MarkHourEffect e:
                    return $"marks where {at.Who} stands. {Plain(e.Seconds, "until", " s")} later it is thrown back there, {Plain(e.Most, "throw", " m")} at most, and {All(e.OnStrike, new Place("it", false, " of it"))}";
                case RaiseWallEffect e when e.Between:
                    return $"a felled trunk lies in the way from the one of your bodies to the other for {Plain(e.Duration, "lasts", " s")}";
                case LikenessEffect e:
                    return $"{(e.Count == 1 ? "a likeness of you steps" : e.Count + " likenesses of you step")} out for {Plain(e.Duration, "lasts", " s")}, as whole as you are, and your enemies cannot see which is you";
                case TradeEffect _: return "you are your likeness nearest to where you point, and it is you: you trade places, health and all you were doing. Your enemies see nothing of it";
                case ChangeEndsEffect _: return "your bodies change places, each at once to where the other stood";
                case RaiseWallEffect e:
                    return $"a wall {Plain(e.Length, "wall", " m")} long stands across the way for {Plain(e.Duration, "lasts", " s")}";
                case PlateEffect e: return $"you wear {Plain(e.Count, "plates", "")} more plate{(e.Count.At(_rank) > 1f ? "s" : "")} of clay, up to as many as you had";
                case RefreshEffect _: return "all your other abilities are ready again";
                case GrindEffect e:
                    return $"your blade is sharp{(e.Share.At(_rank) < 1f ? $" by {Share(e.Share, "edge")}" : "")} again" + (e.Holds.At(_rank) > 0f ? $", and nothing dulls it for {Plain(e.Holds, "stays sharp", " s")}" : "");
                case ArcEffect e when e.Between == Sim.Summons.ArcEnds.Bodies:
                    return $"every enemy between your bodies, within {Number(e.Width / 2f)} m of the line from the one to the other, is struck once: {All(e.OnHit, new Place("it", false, " of it"))}";
                case ArcEffect e:
                    return $"lightning runs between you and your rods, and from rod to rod, wherever two of them are within {Plain(e.Reach, "reach", " m")}. Every enemy on such a line is struck once: {All(e.OnHit, new Place("it", false, " of it"))}";
                case HeatEffect e: return e.Add.At(_rank) >= 5f ? "your iron is white hot at once" : $"your iron is hotter by {Plain(e.Add, "heat", "")}";
                case QuenchEffect e: return $"White hot, your iron is quenched in it: {All(e.On, at)}";
                case TightenEffect e:
                    return $"everyone you have tied is thrown together with the one at the other end of the thread, which is gone, and {Tail(e.OnMeet)}";
                case RiseEffect e:
                    return $"you go down and come up out of the one of your graves nearest to the spot, up to {Plain(e.Range, "reach", " m")} from you, and it is filled in. There, {All(e.OnRise, new Place("you", true, " of you"))}. Without a grave in reach, or while you cannot move, it is not cast";
                case BrimEffect e: return $"for {Plain(e.Duration, "lasts", " s")} {Share(e.Share, "into the cask")} of every enemy blow runs into your cask";
                case PloughEffect e: return Furrows(e);
                case BogEffect e: return $"whoever of them stands in a furrow of yours also {Tail(e.On)}";
                case NoteEffect e: return $"you play a {e.Note.ToString().ToLowerInvariant()} note";
                case ChordEffect e: return $"the last three notes you played sound with it, and are gone. {Notes("low", e.Low, at)}. {Notes("middle", e.Middle, at)}. {Notes("high", e.High, at)}";
                case DonEffect e:
                    return e.All ? $"you put on the skins of all four beasts at once, {DonEffect.Finer} ranks finer than this ability" : "you put on the skin of the last beast you killed";
                case NailsEffect e:
                    return $"for {Plain(e.Duration, "lasts", " s")} your nails spring on up to {e.Most} times, each time with {Share(e.Share, "a spring")} of the damage before";
                case RevealEffect e:
                    return $"your side sees everything within {Plain(e.Radius, "light", " m")}{at.Around} for {Plain(e.Duration, "lasts", " s")}, in bushes and behind walls too";
                case PutOutEffect e: return $"enemy candles and traps within {Plain(e.Radius, "light", " m")}{at.Around} are gone at once";
                case SetDownEffect e: return Device(e);
                case SummonEffect e: return Summoned(e);
                case OathEffect e:
                    var you = new Place("you", true, "");
                    return $"you swear to stay within {Plain(e.Range, "distance", " m")} of {at.Who} for {Plain(e.Duration, "lasts", " s")}. " +
                           $"Kept{(e.IfTargetDies == OathOutcome.Kept ? ", or if it dies" : "")}: {All(e.OnKept, you)}. " +
                           $"Broken{(e.IfTargetDies == OathOutcome.Broken ? ", or if it dies" : "")}: {All(e.OnBroken, you)}";
                case HideInLevyEffect e:
                    you = new Place("you", true, "");
                    return $"you hide in an allied Levy for up to {Plain(e.Duration, "lasts", " s")}, and no enemy sees or hurts you. When you come out, {All(e.OnBurst, you)}. " +
                           $"If the Levy dies first, {All(e.OnExposed, you)}";
                case ExecuteEffect e:
                    return $"if your Sentence on {at.Who} is above its health, it dies at once. Otherwise {All(e.Otherwise, at)}";
                case ForetellEffect e:
                    return $"you foretell that {at.Who} loses {Share(e.Share, "loss")} of its max health within {Plain(e.Duration, "lasts", " s")}. Come true: {All(e.OnTrue, at)}" +
                           (e.OnFalse.Length == 0 ? "" : $". If not: {All(e.OnFalse, at)}");
                case ReelEffect e:
                    return (e.Pull == ReelPull.Self ? $"with {e.Needs} threads on {at.Who} you leap {Plain(e.Distance, "leap", " m")} away from it"
                                                    : $"with {e.Needs} threads on {at.Who} it is hauled {Plain(e.Distance, "haul", " m")} toward you") +
                           ", and the threads are spent. " + "With fewer, " + All(e.Otherwise, at);
                case UnseenEffect e:
                    return $"if the enemy does not see you, or has for less than {Plain(e.Seconds, "lasts", " s")}, {All(e.OnUnseen, at)}. Otherwise {All(e.OnSeen, at)}";
                case VowEffect e:
                    return $"binds {at.Who} to the nearest allied Claimant within {Plain(e.BindRange, "reach", " m")}, or to you, for {Plain(e.Duration, "lasts", " s")}: " +
                           $"each takes {Share(e.Share, "share")} of the damage dealt to the other. It breaks if they are over {Plain(e.Range, "distance", " m")} apart. " +
                           $"If it holds, {All(e.OnKept, new Place("both", true, ""))}";
                case DeployEffect e:
                    return $"sets your ballista up in {Plain(e.SetupSeconds, "lasts", " s")}: +{Plain(e.Range, "reach", " m")} attack range and +{Share(e.Damage, "attack damage")} attack damage, but you cannot walk. " +
                           $"Cast again to pack it up in {Plain(e.PackSeconds, "lasts", " s")}";
                case IEffect e when OfTheNinth(e) is { Length: > 0 } words: return words;
                case IEffect e when OfTheTenth(e, at) is { Length: > 0 } words: return words;
                default: throw new NotSupportedException($"no words for {effect.GetType().Name} (AbilityText)");
            }
        }

        /// <summary>The same as of one who was named already: "takes 22 magic damage and is slowed".</summary>
        private string Tail(IReadOnlyList<IEffect> effects) => All(effects, new Place("", false, "")).Trim();

        private string Furrows(PloughEffect e)
        {
            string open = e.Count == 1 ? $"a furrow {Plain(e.Length, "length", " m")} long lies open" : $"{e.Count} furrows {Plain(e.Length, "length", " m")} long lie open side by side";
            return $"{open} for {Plain(e.Duration, "lasts", " s")}. Every {Number(e.Tread.Every)} s {All(e.Tread.OnTread, new Place("", true, "", both: " in it"))}";
        }

        /// <summary>What one, two and three such notes do, in one sentence: "takes 70/140/230 magic damage".</summary>
        private string Notes(string which, IReadOnlyList<IEffect> effects, in Place at)
        {
            string one = new EffectWords(_ability, 1, _stats).All(effects, at), two = new EffectWords(_ability, 2, _stats).All(effects, at), three = new EffectWords(_ability, 3, _stats).All(effects, at);
            MatchCollection second = Figure.Matches(two), third = Figure.Matches(three);
            int i = 0;
            return $"One, two or three {which} ones: " + Figure.Replace(one, m =>
            {
                string b = second[i].Value, c = third[i++].Value;
                return m.Value == b && b == c ? b : $"{m.Value}/{b}/{c}";
            });
        }

        private static readonly Regex Figure = new Regex(@"\d+(\.\d+)?", RegexOptions.CultureInvariant);

        private string Device(SetDownEffect e)
        {
            DeviceDefinition d = e.Device;
            float seconds = d.LastsTicks / (float)Sim.SimInfo.TicksPerSecond;
            string text = d.IsTrap
                ? $"you set down a trap. The first enemy Claimant who comes within {Number(d.TrapReach)} m springs it: {All(d.OnSprung, new Place("it", false, " of it"))}"
                : $"you set down a candle, and your side sees everything within {Number(d.Sight)} m of it";
            if (d.Lights) text += ". Its light shows enemy traps";
            if (d.HiddenBeyond > 0f) text += $". Enemies see it only from {Number(d.HiddenBeyond)} m or in a light of theirs";
            return text + $". It stands for {Number(seconds)} s or until struck {d.Blows} times. Of more than {e.Standing} the oldest goes";
        }

        private string Summoned(SummonEffect e)
        {
            string stays = Plain(e.Seconds, "lasts", " s");
            if (e.Kind == SummonKind.Glass) return $"you stand a looking glass there for {stays}, or until it is struck {Number(e.Health.At(_rank))} times";
            if (e.Kind == SummonKind.Rod)
                return (e.Count.At(_rank) > 1f ? $"{Plain(e.Count, "rods", "")} iron rods stand in a ring {Number(e.Across)} m from the middle" : "you stand an iron rod there") +
                       $" for {stays}, or until struck {Number(e.Health.At(_rank))} times. Of more than {e.Most} the oldest goes";
            if (e.Kind == SummonKind.Grave)
                return (e.Count.At(_rank) > 1f ? $"{Plain(e.Count, "graves", "")} graves lie open in a ring {Number(e.Across)} m from the middle" : "a grave lies open there") +
                       $" for {stays}, or until struck {Number(e.Health.At(_rank))} times. The first enemy Claimant to set foot in one falls in. Of more than {e.Most} the oldest is filled in";
            if (e.Kind == SummonKind.Hawk)
                return $"your hawk sits on it for {stays}, or until struck {Number(e.Health.At(_rank))} times: your side sees {Number(e.Sight)} m around it, and it strikes with each of your attacks";
            if (e.Kind == SummonKind.Doll)
                return $"a doll made after it stands beside you for {stays}: the enemy feels {Share(e.Felt, "felt")} of what your side does to the doll. " +
                       $"It breaks when an enemy Claimant treads on it, or when the one it is made after is over {Number(e.Snap)} m away";
            if (e.Kind == SummonKind.Snare)
                return (e.Count.At(_rank) > 1f ? $"you set {Plain(e.Count, "snares", "")} snares in a ring {Number(e.Across)} m from the middle" : "you set a snare there") +
                       $" for {stays}. After {Number(SnareSystem.SetTicks / (float)Sim.SimInfo.TicksPerSecond)} s a snare holds the first enemy Claimant or beast to tread in it. Enemies see it only from {Number(SnareSystem.HiddenBeyond)} m, and one blow breaks it. Of more than {e.Most} the oldest goes";
            if (e.Kind == SummonKind.Loaf)
                return (e.Count.At(_rank) > 1f ? $"{Plain(e.Count, "loaves", "")} fresh loaves lie in a ring {Number(e.Across)} m from you" : "a fresh loaf lies there") +
                       $" for {stays}. Once it has cooled for {Number(LoafSystem.CoolTicks / (float)Sim.SimInfo.TicksPerSecond)} s, the first hurt Claimant of your side to step on one eats it; an enemy who gets there first spoils it. Of more than {e.Most} the oldest goes";
            if (e.Kind == SummonKind.Magpie)
                return $"your magpie flies there and sits for {stays}, or until struck {Number(e.Health.At(_rank))} times: your side sees {Number(e.Sight)} m around it, and it says your abilities after you from there";
            string count = Plain(e.Count, "rats", ""), bite = Amount(e.Damage, e.Scaling, "bite", new Place("", true, ""));
            return $"{count} rats run at what you strike for {stays}, with {Plain(e.Health, "their health", "")} health and a bite of {bite} physical damage. Of more than {e.Most} the oldest go";
        }

        private string Circle(SpawnAreaEffect e, in Place at)
        {
            if (e.Dark && e.OnPulse.Length == 0) return Soot(e) + $" for {Plain(e.Duration, "lasts", " s")}: nobody outside sees into it";
            float delay = e.Delay.At(_rank), interval = e.Interval.At(_rank);
            int beats = Beats(e.Duration.At(_rank) - delay, interval);
            string after = delay > 0f ? $"after {Plain(e.Delay, "delay", " s")}, " : "";
            string who = Side(e.Affects, true) + " in it";
            if (e.Dark) return $"{Soot(e)} for {Number(e.Duration.At(_rank) - delay)} s: nobody outside sees into it, and " +
                   All(e.OnPulse, new Place(who, true, at.Around, beats: 1f / interval, circle: e.Radius.At(_rank)));
            string trampled = e.TrampleRadius.At(_rank) > 0f ? ". An enemy who steps on it before then destroys it" : "";
            if (beats == 1 || (beats <= CountedBeats && interval >= CountedInterval))
            {
                string inside = $"{Side(e.Affects, true)} within {Plain(e.Radius, "circle", " m")}{at.Around}";
                string times = beats == 1 ? "" : $"{beats} times {Plain(e.Interval, "between", " s")} apart, ";
                return after + times + All(e.OnPulse, new Place(inside, true, at.Around, circle: e.Radius.At(_rank))) + trampled;
            }
            return $"{after}a circle of {Plain(e.Radius, "circle", " m")}{(at.Around.Length == 0 ? " around you" : "")} lasts for {Number(e.Duration.At(_rank) - delay)} s: " +
                   All(e.OnPulse, new Place(who, true, at.Around, 1f / interval, e.Radius.At(_rank), e.Affects == Affects.All ? " in it" : "")) + trampled +
                   (e.Contested ? ". It works only while no more enemy Claimants than your own stand in it, and falls to enemies alone in it" : "");
        }

        private string Soot(SpawnAreaEffect e) =>
            $"darkness lies {Plain(e.Radius, "darkness", " m")} around {(e.UnderCaster || _ability.Targeting.Type == TargetingType.Self ? "you" : "the spot")}";

        private string Glyph(GlyphEffect e)
        {
            string text = $"a glyph of {Plain(e.Radius, "glyph", " m")} lasts for {Plain(e.Duration, "lasts", " s")}: " +
                          All(e.OnPulse, new Place(Side(e.Affects, true) + " in it", true, "", 1f / e.Interval.At(_rank), e.Radius.At(_rank)));
            for (int i = 0; i < e.ComboEffects.Length; i++)
                text += ". Written over your other glyph, both are gone and " + All(e.ComboEffects[i], new Place("you", true, " of the middle"));
            return text;
        }

        /// <summary>How many beats a circle has, as the server counts them, in ticks.</summary>
        private static int Beats(float seconds, float interval)
        {
            long lasts = Sim.SimInfo.SecondsToTicks(seconds), every = Math.Max(1, Sim.SimInfo.SecondsToTicks(interval));
            return (int)((lasts + every - 1) / every);
        }

        // ---------------------------------------------------------------- parts

        private string Who(in Area area, Affects affects, in Place at, out bool many)
        {
            many = at.Many;
            if (area.Shape == AreaShape.None || (area.Shape == AreaShape.Circle && area.Radius == at.Circle)) return at.Both.Length > 0 ? Side(affects, true) + at.Both : at.Who;
            many = true;
            string where = area.Shape == AreaShape.Circle ? $"within {Number(area.Radius)} m{at.Around}" : $"on a line of {Number(area.Length)} m";
            return (affects == Affects.Allies && at.Around.Length == 0 ? "you and " : "") + Side(affects, true) + " " + where;
        }

        private static string Side(Affects affects, bool many) => affects switch
        {
            Affects.Enemies => many ? "enemies" : "enemy",
            Affects.Allies => many ? "allies" : "ally",
            _ => many ? "units" : "unit",
        };

        private string Status(ApplyStatusEffect e, bool many, in Place at)
        {
            switch (e.Status)
            {
                case StatusKind.Stun: return Are(many) + " stunned";
                case StatusKind.Root: return "cannot walk";
                case StatusKind.Slow: return $"{Are(many)} slowed by {Share(e.Magnitude, "slow")}";
                case StatusKind.Silence: return "cannot use abilities";
                case StatusKind.KnockUp: return Are(many) + " thrown into the air";
                case StatusKind.Nearsight: return $"{(many ? "see" : "sees")} {Share(e.Magnitude, "darkness")} less far";
                case StatusKind.Blind: return $"{(many ? "are" : "is")} blinded, so that attacks miss,";
                case StatusKind.Tipsy: return $"{Are(many)} tipsy, so that what {(many ? "they aim" : "it aims")} goes {Sim.Abilities.Drink.Lean} degrees wide, left and right by turns,";
                case StatusKind.DamageOverTime:
                    return $"{(many ? "take" : "takes")} {Amount(e.Magnitude, e.Scaling, "damage", at)} {Kind(e.DamageType)} damage every {Plain(e.Interval, "between", " s")}";
                default: throw new NotSupportedException($"no words for {e.Status} (AbilityText)");
            }
        }

        /// <summary>"+20 armor", "+25% attack damage", "2 m more attack range".</summary>
        private string Change(ModifyStatEffect e, in Place at, bool less)
        {
            string stat = HudText.Stat(e.Stat), sign = less ? "" : "+";
            if (less && e.Kind == ModifierKind.Flat) return Plain(Less(e.Value), stat, "") + " " + stat;
            if (e.Kind != ModifierKind.Flat) return sign + Share(e.Value, stat) + " " + stat;
            if (e.Stat == StatId.AttackRange) return sign + Plain(e.Value, stat, " m") + " " + stat;
            return sign + Amount(e.Value, e.Scaling, stat, new Place(at.Who, at.Many, at.Around)) + " " + stat;
        }

        private static RankedValue Less(RankedValue value)
        {
            var values = new float[value.Length];
            for (int i = 0; i < values.Length; i++) values[i] = -value.At(i + 1);
            return new RankedValue(values);
        }

        /// <summary>For how long; what a circle renews beat by beat lasts as long as one stands in it, which "in it" says.</summary>
        private string Lasting(RankedValue seconds, in Place at) => at.BeatsPerSecond > 0f ? "" : " for " + Plain(seconds, "lasts", " s");

        private static string Beat(in Place at) => at.BeatsPerSecond > 0f ? " a second" : "";

        /// <summary>An amount as the Claimant's stats make it, and out of what: "137 (110 + 65% ability power)".</summary>
        private string Amount(RankedValue value, Scaling scaling, string label, in Place at)
        {
            float times = at.BeatsPerSecond > 0f ? at.BeatsPerSecond : 1f;
            float more = 0f;
            var parts = new StringBuilder();
            for (int i = 0; i < scaling.Count; i++)
            {
                if (_stats != null) more += _stats(scaling.Stat(i)) * scaling.Ratio(i) * times;
                parts.Append(" + ").Append(Number(scaling.Ratio(i) * times * 100f)).Append("% ").Append(HudText.Stat(scaling.Stat(i)));
            }
            float now = value.At(_rank) * times;
            Note(label, Whole(now + more), _hasNext ? Whole(value.At(_rank + 1) * times + more) : "", "");
            if (parts.Length == 0) return Whole(now);
            return $"{Whole(now + more)} ({Whole(now)}{parts})";
        }

        private string Plain(RankedValue value, string label, string unit)
        {
            Changes(label, value, unit);
            return Number(value.At(_rank)) + unit;
        }

        private string Share(RankedValue value, string label)
        {
            Changes(label, value, "%", 100f);
            return Number(value.At(_rank) * 100f) + "%";
        }

        private void Changes(string label, RankedValue value, string unit, float times = 1f)
        {
            if (_hasNext) Note(label, Number(value.At(_rank) * times), Number(value.At(_rank + 1) * times), unit);
        }

        private void Note(string label, string now, string next, string unit)
        {
            if (!_hasNext || now == next) return;
            string line = $"{label} {now} to {next}{unit}";
            if (!_next.Contains(line)) _next.Add(line);
        }

        private static string Are(bool many) => many ? "are" : "is";

        private static string Kind(Sim.Combat.DamageType type) => type.ToString().ToLowerInvariant();

        /// <summary>Damage and the like: whole numbers, tenths under ten.</summary>
        private static string Whole(float value) => HudText.Number(value, Math.Abs(value) < 9.95f ? "0.#" : "0");

        private static string Number(float value) => HudText.Number(value, "0.##");

        /// <summary>What happens to one subject in one breath: what lasts as long as the last is said once, and so is "have".</summary>
        private static string And(List<string> parts)
        {
            for (int i = 0; i < parts.Count - 1; i++)
            {
                int now = parts[i].LastIndexOf(" for ", StringComparison.Ordinal), last = parts[i + 1].LastIndexOf(" for ", StringComparison.Ordinal);
                if (now >= 0 && last >= 0 && parts[i].Substring(now) == parts[i + 1].Substring(last)) parts[i] = parts[i].Substring(0, now);
            }
            for (int i = parts.Count - 1; i > 0; i--)
                if (parts[i].StartsWith("have ", StringComparison.Ordinal) && parts[i - 1].StartsWith("have ", StringComparison.Ordinal)) parts[i] = parts[i].Substring(5);
            if (parts.Count == 1) return parts[0];
            return string.Join(", ", parts.GetRange(0, parts.Count - 1)) + " and " + parts[parts.Count - 1];
        }

        private static string Sentence(string text) => Capital(text) + ".";

        private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
    }
}
