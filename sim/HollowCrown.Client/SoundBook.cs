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
        SwingBulwark, Step,
        DangerAimed, DangerHeart, DangerSpell,
        FallLevy, FallMonster, FallClaimant, FallBulwark, FallLikeness,
        Gold, Level, Learn, Ready, Buy, Sell, Drink, Recall, Home, Return, Claim,
        KillMine, KillOurs, KillTheirs, Death, Event, EventOurs, EventTheirs, Ping, PingDanger,
        /// <summary>Florian's own, to dance to.</summary>
        Beat,
        /// <summary>A piece of Regalia heals somebody who was nearly down.</summary>
        Rally,
        /// <summary>Somebody is about to come out here.</summary>
        Knock,
    }

    /// <summary>What a Claimant's throat does by itself: they have no words (docs/THEME.md §6).</summary>
    public enum VoiceKind : byte { Effort, Hurt, Fall, Proud }

    /// <summary>
    /// Every sound of the game by number: the <see cref="Cue"/>s, one for each ability as it goes off, two for
    /// each Claimant: as it winds up, and its own attack as the blow falls or the shot leaves; and four of its voice. A sound's name is its file's (art/sound makes them), an ability's its own id. Read once.
    /// </summary>
    public sealed class SoundBook
    {
        /// <summary>By <see cref="Cue"/>: the file, the seconds before the same may sound again, and how far its pitch strays.</summary>
        private static readonly (string Name, float Gap, float Stray)[] Cues =
        {
            ("hit.levy", 0.08f, 0.08f), ("hit.claimant", 0.06f, 0.05f), ("hit.stone", 0.08f, 0.06f), ("hit.monster", 0.08f, 0.06f), ("hit.big", 0.1f, 0.04f), ("hurt.me", 0.1f, 0.05f),
            ("swing.bulwark", 0.1f, 0.04f), ("step", 0.05f, 0.08f),
            ("danger.aimed", 1f, 0f), ("danger.heart", 0.4f, 0f), ("danger.spell", 0.25f, 0.03f),
            ("fall.levy", 0.07f, 0.08f), ("fall.monster", 0.07f, 0.06f), ("fall.claimant", 0.1f, 0.03f), ("fall.bulwark", 0.3f, 0.02f), ("fall.likeness", 0.1f, 0.04f),
            ("gold", 0.04f, 0.04f), ("level", 0.2f, 0f), ("learn", 0.1f, 0.02f), ("ready", 0.2f, 0f), ("buy", 0.1f, 0.03f), ("sell", 0.1f, 0.02f), ("drink", 0.2f, 0.02f),
            ("recall", 0.3f, 0f), ("home", 0.3f, 0f), ("return", 0.3f, 0f), ("claim", 0.3f, 0f),
            ("kill.mine", 0.1f, 0f), ("kill.ours", 0.1f, 0f), ("kill.theirs", 0.1f, 0f), ("death", 0.3f, 0f), ("event", 0.3f, 0f), ("event.ours", 0.3f, 0f), ("event.theirs", 0.3f, 0f),
            ("ping", 0.1f, 0f), ("ping.danger", 0.1f, 0f),
            ("beat", 0.3f, 0f), ("rally", 0.2f, 0.02f), ("knock", 0.3f, 0.02f),
        };

        private const float AbilityGap = 0.05f, AbilityStray = 0.02f, AttackGap = 0.06f, AttackStray = 0.05f, VoiceGap = 0.4f, VoiceStray = 0.04f;
        private readonly string[] _names;
        /// <summary>By archetype: the sound of its winding up, or −1.</summary>
        private readonly int[] _windups;
        /// <summary>By archetype: the sound of its own attack, or −1.</summary>
        private readonly int[] _attacks;
        /// <summary>By archetype: the first of its voice's sounds, or −1.</summary>
        private readonly int[] _voices;
        private readonly int _abilities, _firstAttack, _firstVoice;
        private static readonly string[] Kinds = { ".effort", ".hurt", ".fall", ".proud" };

        public SoundBook(GameContent content, WireContent wire)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (wire == null) throw new ArgumentNullException(nameof(wire));
            var names = new List<string>();
            foreach ((string name, _, _) in Cues) names.Add(name);
            for (int i = 1; i < wire.AbilityCount; i++) names.Add(wire.Ability(i));
            _windups = new int[wire.ArchetypeCount];
            Array.Fill(_windups, -1);
            _attacks = new int[wire.ArchetypeCount];
            Array.Fill(_attacks, -1);
            _abilities = wire.AbilityCount;
            for (int i = 0; i < content.Claimants.Count; i++)
            {
                _windups[wire.ArchetypeIndex(content.Claimants[i].Id)] = names.Count;
                names.Add("cast." + Short(content.Claimants[i]));
            }
            _firstAttack = names.Count;
            for (int i = 0; i < content.Claimants.Count; i++)
            {
                _attacks[wire.ArchetypeIndex(content.Claimants[i].Id)] = names.Count;
                names.Add("attack." + Short(content.Claimants[i]));
            }
            _firstVoice = names.Count;
            _voices = new int[wire.ArchetypeCount];
            Array.Fill(_voices, -1);
            for (int i = 0; i < content.Claimants.Count; i++)
            {
                _voices[wire.ArchetypeIndex(content.Claimants[i].Id)] = names.Count;
                foreach (string kind in Kinds) names.Add("voice." + Short(content.Claimants[i]) + kind);
            }
            for (int i = 1; i < wire.ArchetypeCount; i++) // another body strikes, winds up and sounds as the first does
                if (wire.Body(i) > 0) (_windups[i], _attacks[i], _voices[i]) = (_windups[wire.FirstBody(i)], _attacks[wire.FirstBody(i)], _voices[wire.FirstBody(i)]);
            _names = names.ToArray();
        }

        private static string Short(ClaimantDefinition c) => c.Id.Substring(c.Id.IndexOf('.') + 1);

        public int Count => _names.Length;
        public string this[int sound] => _names[sound];
        /// <summary>The number of an ability's sound as it goes off (<see cref="WireContent.Ability"/>), or −1.</summary>
        public int OfAbility(int ability) => ability > 0 && ability < _abilities ? Cues.Length + ability - 1 : -1;
        /// <summary>The number of what a Claimant's casts sound like as they begin, or −1.</summary>
        public int OfWindup(int archetype) => (uint)archetype < (uint)_windups.Length ? _windups[archetype] : -1;
        /// <summary>The number of a Claimant's own attack, or −1.</summary>
        public int OfAttack(int archetype) => (uint)archetype < (uint)_attacks.Length ? _attacks[archetype] : -1;
        /// <summary>The number of a Claimant's voice as it does that, or −1.</summary>
        public int OfVoice(int archetype, VoiceKind kind) => (uint)archetype < (uint)_voices.Length && _voices[archetype] >= 0 ? _voices[archetype] + (int)kind : -1;
        public float Gap(int sound) => sound < Cues.Length ? Cues[sound].Gap : sound < _firstAttack ? AbilityGap : sound < _firstVoice ? AttackGap : VoiceGap;
        public float Stray(int sound) => sound < Cues.Length ? Cues[sound].Stray : sound < _firstAttack ? AbilityStray : sound < _firstVoice ? AttackStray : VoiceStray;
    }
}
