using System;
using HollowCrown.Sim;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Spells;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// Why the key just pressed did nothing, in a few words, for a moment (M10): from what the player asked for
    /// (<see cref="PlayerControls.Asked"/>) and what the own panel knows, by the rules the server goes by. Silent when
    /// the server will do it after all: it holds a cast that comes a little early (<see cref="HeldCast"/>), and one out of
    /// reach walks there. What may be over before that wait is, as a stun or a dash, is said only at its end; and what
    /// looked well is looked at once more then, for the panel is a moment behind the server: of two quick casts the first
    /// may have taken the mana. What was said goes as soon as the ability does. Time is the match's. Nothing is allocated without a press.
    /// </summary>
    public sealed class WhyNot
    {
        /// <summary>How long it stands.</summary>
        public const double Seconds = 1.6;
        /// <summary>As long as the server holds a cast, and the way there and back.</summary>
        public const double HeldSeconds = 0.3;

        private PlayerControls? _from;
        private Asked _press;
        private string _answer = "";
        private double _saysAt;
        private float _left;
        private bool _waits;

        /// <summary>Empty for nothing.</summary>
        public string Text { get; private set; } = "";
        /// <summary>The ability it is about; −1 for none.</summary>
        public int Slot { get; private set; } = -1;
        /// <summary>How often something was said: another number, another press.</summary>
        public int Count { get; private set; }

        /// <summary>One frame, after the presses.</summary>
        public void Hear(PlayerControls controls, OwnHud hud)
        {
            if (controls == null) throw new ArgumentNullException(nameof(controls));
            if (hud == null) throw new ArgumentNullException(nameof(hud));
            if (!hud.IsShown) return;
            double now = hud.MatchSeconds;
            if (controls != _from) (_from, _press) = (controls, default);
            if (controls.Asked.Serial != _press.Serial)
            {
                Clear();
                Take(_press = controls.Asked, hud, now);
            }
            if (!_waits && Text.Length == 0) return;
            if (now >= _saysAt + Seconds || IsCast(_press) && HasGone(in hud.Ability(_press.Slot))) Clear();
            else if (_waits && now >= _saysAt) Say(hud);
        }

        private void Say(OwnHud hud)
        {
            _waits = false;
            if (_answer.Length == 0 && (_press.What == AskedFor.Cast || _press.What == AskedFor.CastAtSelf)) _answer = OfCast(in hud.Ability(_press.Slot), _press, hud);
            if (_answer.Length == 0) return;
            (Text, Slot) = (_answer, _press.Slot);
            Count++;
        }

        private static bool IsCast(Asked press) => press.What == AskedFor.Aim || press.What == AskedFor.Cast || press.What == AskedFor.CastAtSelf || press.What == AskedFor.CastAtNothing;

        public void Clear() => (Text, Slot, _waits) = ("", -1, false);

        private void Take(Asked asked, OwnHud hud, double now)
        {
            _answer = asked.What switch
            {
                AskedFor.Rank => OfRank(in hud.Ability(asked.Slot), asked.Slot, hud),
                AskedFor.Recall => Of(hud.Barred),
                AskedFor.Nothing => "",
                _ => OfCast(in hud.Ability(asked.Slot), asked, hud),
            };
            _waits = true;
            _left = asked.Slot < 0 ? 0f : hud.Ability(asked.Slot).CooldownSeconds;
            bool held = (asked.What == AskedFor.Cast || asked.What == AskedFor.CastAtSelf) && (_answer.Length == 0 || hud.Ability(asked.Slot).State == AbilityState.Blocked && hud.Barred != HudBar.Dead);
            _saysAt = held ? now + HeldSeconds : now;
        }

        /// <summary>It goes off, or has: a cooldown only ever counts down otherwise.</summary>
        private bool HasGone(in HudAbility ability) => ability.Casting || ability.CooldownSeconds > _left;

        private static string OfCast(in HudAbility ability, Asked asked, OwnHud hud)
        {
            switch (ability.State)
            {
                case AbilityState.Empty: return SpellCatalogue.IsSlot(asked.Slot) ? "No spell here yet: choose one in the shop, at your fountain" : "";
                case AbilityState.Unlearned when AbilitySlots.IsPair(asked.Slot): return "Both of the two must be learned first";
                case AbilityState.Unlearned: return ability.CanLevel ? "Not learned yet: click the + over it" : NotYet("Not learned yet", in ability, asked.Slot, hud);
                case AbilityState.NoneCarried: return "You carry none: buy one in the shop";
                case AbilityState.Cooling:
                    if (ability.CooldownSeconds * SimInfo.TicksPerSecond > HeldCast.WaitTicks + 0.5f) return "Still on cooldown";
                    break; // it will be ready while the server holds it
                case AbilityState.Blocked: return asked.What == AskedFor.Aim && hud.Barred != HudBar.Dead ? "" : Of(ability.Barred); // over, maybe, before the click
                case AbilityState.NoResource: return ability.CostsHealth ? "Not enough health" : "Not enough mana";
            }
            if (asked.What == AskedFor.CastAtSelf && ability.Alone) return "Nobody near to bind to you";
            return asked.What == AskedFor.CastAtNothing && ability.Definition != null ? At(ability.Definition.Targeting) : "";
        }

        private static string OfRank(in HudAbility ability, int slot, OwnHud hud)
        {
            if (ability.Definition == null || ability.CanLevel) return "";
            if (ability.Definition.IsCarried || ability.Definition.IsSpell) return "This one takes no points";
            if (ability.Rank >= ability.Definition.MaxRank) return "It is at its highest rank";
            return hud.SkillPoints == 0 ? "No points to spend: you get one with each level" : NotYet("Not yet", in ability, slot, hud);
        }

        /// <summary>With the level that opens its next rank, if that is what is missing.</summary>
        private static string NotYet(string what, in HudAbility ability, int slot, OwnHud hud)
        {
            int level = hud.Level;
            while (level < Progression.MaxLevel && Progression.MaxRankAt(slot, level) <= ability.Rank) level++;
            return level > hud.Level ? FormattableString.Invariant($"{what}: from level {level}") : what;
        }

        private static string Of(HudBar bar) => bar switch
        {
            HudBar.Dead => "You are dead",
            HudBar.Stun => "You are stunned",
            HudBar.KnockUp => "You are knocked into the air",
            HudBar.Silence => "You are silenced: no abilities",
            HudBar.Moved => "Not in the middle of a dash or a push",
            HudBar.Root => "You are rooted: nothing that moves you",
            HudBar.Ballista => "Not until your ballista is packed up",
            HudBar.Grave => "No grave within reach to come up from",
            HudBar.Likeness => "No likeness of yours is there to be",
            _ => "",
        };

        private static string At(Targeting targeting) => targeting.Type != TargetingType.Unit ? "Point at the ground" : targeting.Filter switch
        {
            TargetFilter.Enemy => "Point at an enemy",
            TargetFilter.Ally => "Point at an ally",
            TargetFilter.Rival => "Point at an enemy Claimant",
            TargetFilter.Beast => "Point at a monster or an enemy Levy",
            TargetFilter.OwnLevy => "Point at a Levy of your own",
            TargetFilter.Companion => "Point at another ally",
            _ => "Point at somebody",
        };
    }
}
