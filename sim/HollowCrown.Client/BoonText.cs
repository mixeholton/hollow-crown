using System;
using System.Globalization;
using System.Text;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Jungle;
using HollowCrown.Sim.Setup;

namespace HollowCrown.Client
{
    /// <summary>What the player is told of the kinds of Hound and Gaoler, and of what each gives (docs/BLUEPRINT.md §13).</summary>
    public sealed class BoonText
    {
        private readonly PitRules _hound, _gaoler;
        private readonly string[] _hounds, _gaolers;

        public BoonText(GameContent content)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            _hound = content.Monsters.Hound;
            _gaoler = content.Monsters.Gaoler;
            _hounds = Names(content.Monsters, _hound);
            _gaolers = Names(content.Monsters, _gaoler);
        }

        /// <summary>The kinds' names, and after them the elders'.</summary>
        private static string[] Names(MonsterCatalogue monsters, PitRules pit)
        {
            int n = pit.Camps.Length;
            var names = new string[2 * n];
            for (int i = 0; i < n; i++)
            {
                names[i] = monsters.TryGetCamp(pit.Camps[i], out CampDefinition? camp) ? HudText.Name(camp!.Members[0].Monster.Id) : "";
                names[n + i] = "Old " + names[i];
            }
            return names;
        }

        /// <summary>"Ember Hound", "Old Gaoler of Rams"; the plain word for a kind there is none of, "Crown" for no monster. No allocation.</summary>
        public string Name(GreatMonster monster, int which, bool elder)
        {
            if (monster == GreatMonster.None) return "Crown";
            string[] names = monster == GreatMonster.Hound ? _hounds : _gaolers;
            int n = names.Length / 2;
            return (uint)which < (uint)n ? names[elder ? n + which : which] : monster == GreatMonster.Hound ? "Hound" : "Gaoler";
        }

        /// <summary>What one of this kind gives: "+8% attack damage and +8% ability power".</summary>
        public string Gain(GreatMonster monster, int which)
        {
            PitRules pit = monster == GreatMonster.Hound ? _hound : _gaoler;
            return (uint)which < (uint)pit.Boons.Length ? Gain(pit.Boons[which]) : "";
        }

        /// <summary>What is said of one that is there: what it gives whoever puts it down.</summary>
        public string Offer(GreatMonster monster, int which, bool elder)
        {
            string gain = Gain(monster, which);
            if (monster == GreatMonster.Hound)
                return "Put it down and it follows your team for good: " + gain + (elder && _hound.ElderGifts > 1 ? Say(". An old one counts for {0}", _hound.ElderGifts) : "");
            return Say("Kill him, and for {0:0.#} minutes: ", Minutes(elder)) + gain;
        }

        /// <summary>What the taker's team has by it: it was the <paramref name="count"/>th.</summary>
        public string Taken(GreatMonster monster, int which, bool elder, int count)
        {
            if (monster == GreatMonster.Hound)
            {
                string gain = (elder && _hound.ElderGifts > 1 ? Say("{0} times ", _hound.ElderGifts) : "") + Gain(monster, which) + " for the rest of the match";
                return _hound.ManyFrom > count ? gain + Say(". {0} of {1} for the pack", count, _hound.ManyFrom) : gain;
            }
            if (_gaoler.ManyFrom > 0 && count >= _gaoler.ManyFrom)
                return Say("The cells stand empty: what every Gaoler gives, all at once, for {0:0.#} minutes", Minutes(elder));
            return Say("For {0:0.#} minutes: ", Minutes(elder)) + Gain(monster, which) + (_gaoler.ManyFrom > 0 ? Say(". {0} of {1} for all at once", count, _gaoler.ManyFrom) : "");
        }

        /// <summary>Whether this Hound made the pack: it had <paramref name="before"/> and has <paramref name="now"/>.</summary>
        public bool MakesPack(int before, int now) => _hound.Many != null && before < _hound.ManyFrom && now >= _hound.ManyFrom;

        /// <summary>What the pack gives on top.</summary>
        public string Pack => _hound.Many == null ? "" : Say("{0} Hounds: ", _hound.ManyFrom) + Gain(_hound.Many) + " on top, for the rest of the match";

        private float Minutes(bool elder) => (elder ? _gaoler.ElderLastsSeconds : _gaoler.LastsSeconds) / 60f;

        private static string Gain(BoonDefinition boon)
        {
            var text = new StringBuilder();
            int left = boon.PercentStats.Length + boon.FlatStats.Length + (boon.Siege ? 1 : 0);
            for (int i = 0; i < boon.PercentStats.Length; i++) Add(Say("+{0:0.#}% ", 100f * boon.PercentValues[i]) + HudText.Stat(boon.PercentStats[i]));
            for (int i = 0; i < boon.FlatStats.Length; i++) Add(Say("+{0:0.##} ", boon.FlatValues[i]) + HudText.Stat(boon.FlatStats[i]));
            if (boon.Siege) Add(Say("Levies deal {0} times the damage to Bulwarks", CombatService.SiegeStructureMultiplier));
            return text.ToString();

            void Add(string what)
            {
                left--;
                if (text.Length > 0) text.Append(left == 0 ? " and " : ", ");
                text.Append(what);
            }
        }

        private static string Say(string text, params object[] values) => string.Format(CultureInfo.InvariantCulture, text, values);
    }
}
