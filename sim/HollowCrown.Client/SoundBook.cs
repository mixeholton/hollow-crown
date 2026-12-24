using System;
using System.Collections.Generic;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Devices;
using HollowCrown.Sim.Setup;

namespace HollowCrown.Client
{
    /// <summary>What must be heard, last to first (docs/THEME.md §6): the lower ones make room for the higher.</summary>
    public enum SoundRank : byte
    {
        Ambience,
        Levy,
        Ally,
        EnemyUltimate,
        Mine,
        Danger,
    }

    /// <summary>The sounds that belong to no ability; <see cref="SoundBook"/> has their names.</summary>
    public enum Cue : byte
    {
        HitLevy, HitClaimant, HitStone, HitMonster, HitBig, HurtMe,
        SwingBlade, SwingShot, SwingBulwark, Step,
        DangerAimed, DangerHeart, DangerSpell,
        FallLevy, FallMonster, FallClaimant, FallBulwark,
        Gold, Level, Learn, Ready, Buy, Sell, Drink, Recall, Home, Return, Claim,
        KillMine, KillOurs, KillTheirs, Death, Event, EventOurs, EventTheirs,
    }

    /// <summary>
    /// Every sound of the game by number: the <see cref="Cue"/>s, one for each ability as it goes off, one for each
    /// Claimant as it winds up. A sound's name is its file's (art/sound makes them), an ability's its own id. Read once.
    /// </summary>
    public sealed class SoundBook
    {
        /// <summary>By <see cref="Cue"/>: the file, the seconds before the same may sound again, and how far its pitch strays.</summary>
        private static readonly (string Name, float Gap, float Stray)[] Cues =
        {
            ("hit.levy", 0.08f, 0.08f), ("hit.claimant", 0.06f, 0.05f), ("hit.stone", 0.08f, 0.06f), ("hit.monster", 0.08f, 0.06f), ("hit.big", 0.1f, 0.04f), ("hurt.me", 0.1f, 0.05f),
            ("swing.blade", 0.06f, 0.08f), ("swing.shot", 0.06f, 0.06f), ("swing.bulwark", 0.1f, 0.04f), ("step", 0.05f, 0.08f),
            ("danger.aimed", 1f, 0f), ("danger.heart", 0.4f, 0f), ("danger.spell", 0.25f, 0.03f),
            ("fall.levy", 0.07f, 0.08f), ("fall.monster", 0.07f, 0.06f), ("fall.claimant", 0.1f, 0.03f), ("fall.bulwark", 0.3f, 0.02f),
            ("gold", 0.04f, 0.04f), ("level", 0.2f, 0f), ("learn", 0.1f, 0.02f), ("ready", 0.2f, 0f), ("buy", 0.1f, 0.03f), ("sell", 0.1f, 0.02f), ("drink", 0.2f, 0.02f),
            ("recall", 0.3f, 0f), ("home", 0.3f, 0f), ("return", 0.3f, 0f), ("claim", 0.3f, 0f),
            ("kill.mine", 0.1f, 0f), ("kill.ours", 0.1f, 0f), ("kill.theirs", 0.1f, 0f), ("death", 0.3f, 0f), ("event", 0.3f, 0f), ("event.ours", 0.3f, 0f), ("event.theirs", 0.3f, 0f),
        };

        private const float AbilityGap = 0.05f, AbilityStray = 0.02f;
        private readonly string[] _names;
        /// <summary>By archetype: the sound of its winding up, or −1.</summary>
        private readonly int[] _windups;
        private readonly bool[] _shoots, _ultimate;

        public SoundBook(GameContent content, WireContent wire)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (wire == null) throw new ArgumentNullException(nameof(wire));
            var names = new List<string>();
            foreach ((string name, _, _) in Cues) names.Add(name);
            for (int i = 1; i < wire.AbilityCount; i++) names.Add(wire.Ability(i));
            _windups = new int[wire.ArchetypeCount];
            Array.Fill(_windups, -1);
            _shoots = new bool[wire.ArchetypeCount];
            _ultimate = new bool[wire.AbilityCount];
            for (int i = 0; i < content.Claimants.Count; i++)
            {
                ClaimantDefinition c = content.Claimants[i];
                int archetype = wire.ArchetypeIndex(c.Id);
                _windups[archetype] = names.Count;
                _shoots[archetype] = c.ProjectileSpeed > 0f;
                names.Add("cast." + c.Id.Substring(c.Id.IndexOf('.') + 1));
                AbilityDefinition[] kit = c.Abilities;
                if (kit.Length == ClaimantCatalogue.MaxAbilities) _ultimate[wire.AbilityIndex(kit[kit.Length - 1].Id)] = true;
            }
            _names = names.ToArray();
        }

        public int Count => _names.Length;
        public string this[int sound] => _names[sound];
        /// <summary>The number of an ability's sound as it goes off (<see cref="WireContent.Ability"/>), or −1.</summary>
        public int OfAbility(int ability) => ability > 0 && ability < _ultimate.Length ? Cues.Length + ability - 1 : -1;
        /// <summary>The number of what a Claimant's casts sound like as they begin, or −1.</summary>
        public int OfWindup(int archetype) => (uint)archetype < (uint)_windups.Length ? _windups[archetype] : -1;
        public bool IsUltimate(int ability) => (uint)ability < (uint)_ultimate.Length && _ultimate[ability];
        /// <summary>Its basic attack flies.</summary>
        public bool Shoots(int archetype) => (uint)archetype < (uint)_shoots.Length && _shoots[archetype];
        public float Gap(int sound) => sound < Cues.Length ? Cues[sound].Gap : AbilityGap;
        public float Stray(int sound) => sound < Cues.Length ? Cues[sound].Stray : AbilityStray;
    }
}
