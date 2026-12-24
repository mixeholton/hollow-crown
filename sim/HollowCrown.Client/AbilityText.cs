using System;
using System.Collections.Generic;
using System.Text;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Devices;
using HollowCrown.Sim.Spells;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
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

        /// <summary>What setting a device down does.</summary>
        public static string Set(DeviceDefinition device) => new EffectWords(device.Ability, 1, null).Whole();
    }

    /// <summary>Writes one ability's text. Units hit alike share a sentence: "The target takes 75 physical damage and is slowed by 30% for 1.5 s."</summary>
    internal sealed class EffectWords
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

            public Place(string who, bool many, string around, float beats = 0f, float circle = 0f)
            {
                Who = who;
                Many = many;
                Around = around;
                BeatsPerSecond = beats;
                Circle = circle;
            }
        }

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
                        TargetFilter.Ally => "the ally",
                        TargetFilter.Rival => "the enemy Claimant",
                        TargetFilter.Beast => "the monster or Levy",
                        _ => "the target",
                    }, false, aim.Filter == TargetFilter.Ally ? " of the ally" : " of the target"),
                _ => new Place("you", true, " of the spot"),
            };
            return Sentence(All(_ability.Effects, place));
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
                    clause = $"{(many ? "have" : "has")} {Change(e, at)}{Lasting(e.Duration, at)}";
                    return true;
                case KnockbackEffect e:
                    who = Who(e.Area, e.Affects, at, out many);
                    clause = $"{Are(many)} pushed {Plain(e.Distance, "push", " m")} away";
                    return true;
                case ApplyStatusEffect e:
                    who = Who(e.Area, e.Affects, at, out many);
                    clause = Status(e, many, at) + Lasting(e.Duration, at);
                    return true;
                case TollEffect e:
                    who = Who(e.Area, Affects.Enemies, at, out many);
                    clause = $"{(many ? "take" : "takes")} {Share(e.Share, "bell")} of what your bell has stored as {Kind(e.DamageType)} damage" +
                             (e.OnFull.Length == 0 ? "" : ". If the bell was full, " + All(e.OnFull, at));
                    return true;
                default:
                    who = clause = "";
                    return false;
            }
        }

        private string Alone(IEffect effect, in Place at)
        {
            switch (effect)
            {
                case SpawnProjectileEffect e:
                    string hit = Side(e.Affects, e.MaxHits != 1);
                    return All(e.OnHit, e.MaxHits == 1 ? new Place($"the first {hit} it hits", false, " of it") : new Place($"the first {e.MaxHits} {hit} it hits", true, " of them"));
                case SpawnAreaEffect e: return Circle(e, at);
                case GlyphEffect e: return Glyph(e);
                case DashEffect e:
                    return $"you dash {(e.Mode == DashMode.Full ? "" : "up to ")}{Plain(e.Distance, "dash", " m")}{(_ability.Targeting.Type == TargetingType.Unit ? " to " + at.Who : "")}";
                case StepEffect e: return $"you are at once up to {Plain(e.Distance, "step", " m")} further, through walls and bodies";
                case ToBulwarkEffect _: return $"after {Number(_ability.CastTime)} s you come out beside the Bulwark of your side nearest to the spot, however far. Being stunned or silenced breaks it, and so does standing still on purpose (S). It costs you nothing then";
                case RaiseWallEffect e:
                    return $"a wall {Plain(e.Length, "wall", " m")} long stands across the way for {Plain(e.Duration, "lasts", " s")}";
                case RevealEffect e:
                    return $"your side sees everything within {Plain(e.Radius, "light", " m")}{at.Around} for {Plain(e.Duration, "lasts", " s")}, in bushes and behind walls too";
                case PutOutEffect e: return $"enemy candles and traps within {Plain(e.Radius, "light", " m")}{at.Around} are gone at once";
                case SetDownEffect e: return Device(e);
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
                    return $"binds {at.Who} to the nearest allied Claimant within {Plain(e.BindRange, "reach", " m")}, you included, for {Plain(e.Duration, "lasts", " s")}: " +
                           $"each takes {Share(e.Share, "share")} of the damage dealt to the other. It breaks if they are over {Plain(e.Range, "distance", " m")} apart. " +
                           $"If it holds, {All(e.OnKept, new Place("both", true, ""))}";
                case DeployEffect e:
                    return $"sets your ballista up in {Plain(e.SetupSeconds, "lasts", " s")}: +{Plain(e.Range, "reach", " m")} attack range and +{Share(e.Damage, "attack damage")} attack damage, but you cannot walk. " +
                           $"Cast again to pack it up in {Plain(e.PackSeconds, "lasts", " s")}";
                default: throw new NotSupportedException($"no words for {effect.GetType().Name} (AbilityText)");
            }
        }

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

        private string Circle(SpawnAreaEffect e, in Place at)
        {
            float delay = e.Delay.At(_rank), interval = e.Interval.At(_rank);
            int beats = Beats(e.Duration.At(_rank) - delay, interval);
            string after = delay > 0f ? $"after {Plain(e.Delay, "delay", " s")}, " : "";
            string trampled = e.TrampleRadius.At(_rank) > 0f ? ". An enemy who steps on it before then destroys it" : "";
            if (beats == 1 || (beats <= CountedBeats && interval >= CountedInterval))
            {
                string inside = $"{Side(e.Affects, true)} within {Plain(e.Radius, "circle", " m")}{at.Around}";
                string times = beats == 1 ? "" : $"{beats} times {Plain(e.Interval, "between", " s")} apart, ";
                return after + times + All(e.OnPulse, new Place(inside, true, at.Around, circle: e.Radius.At(_rank))) + trampled;
            }
            string who = Side(e.Affects, true) + " in it";
            return $"{after}a circle of {Plain(e.Radius, "circle", " m")}{(at.Around.Length == 0 ? " around you" : "")} lasts for {Number(e.Duration.At(_rank) - delay)} s: " +
                   All(e.OnPulse, new Place(who, true, at.Around, 1f / interval, e.Radius.At(_rank))) + trampled +
                   (e.Contested ? ". It works only while no more enemy Claimants than your own stand in it, and falls to enemies alone in it" : "");
        }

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
            if (area.Shape == AreaShape.None || (area.Shape == AreaShape.Circle && area.Radius == at.Circle)) return at.Who;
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
                case StatusKind.DamageOverTime:
                    return $"{(many ? "take" : "takes")} {Amount(e.Magnitude, e.Scaling, "damage", at)} {Kind(e.DamageType)} damage every {Plain(e.Interval, "between", " s")}";
                default: throw new NotSupportedException($"no words for {e.Status} (AbilityText)");
            }
        }

        /// <summary>"+20 armor", "+25% attack damage", "2 m more attack range".</summary>
        private string Change(ModifyStatEffect e, in Place at)
        {
            string stat = HudText.Stat(e.Stat), sign = e.Value.At(_rank) < 0f ? "" : "+";
            if (e.Kind != ModifierKind.Flat) return sign + Share(e.Value, stat) + " " + stat;
            if (e.Stat == StatId.AttackRange) return sign + Plain(e.Value, stat, " m") + " " + stat;
            return sign + Amount(e.Value, e.Scaling, stat, new Place(at.Who, at.Many, at.Around)) + " " + stat;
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
