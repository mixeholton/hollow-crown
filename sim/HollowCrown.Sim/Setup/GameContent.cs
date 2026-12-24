using System;
using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Devices;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Jungle;
using HollowCrown.Sim.Levies;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Spells;
using HollowCrown.Sim.Structures;

namespace HollowCrown.Sim.Setup
{
    /// <summary>
    /// Every content file a match needs, loaded and checked once. The sim reads no files itself: the caller passes a
    /// reader for paths relative to the content folder (tests and tools use the disk; Unity its own assets).
    /// </summary>
    public sealed class GameContent
    {
        public const string MapPath = "maps/hollow_court.json";

        public MapDefinition Map { get; private set; } = null!;
        public StructureCatalogue Structures { get; private set; } = null!;
        public LevyRoster Levies { get; private set; } = null!;
        public MonsterCatalogue Monsters { get; private set; } = null!;
        public CrownRules Crown { get; private set; } = null!;
        public RegaliaCatalogue Regalia { get; private set; } = null!;
        public EconomyRules Economy { get; private set; } = null!;
        public EffectRegistry Effects { get; private set; } = null!;
        public AbilityLibrary Abilities { get; private set; } = null!;
        public DeviceCatalogue Devices { get; private set; } = null!;
        public Spells.SpellCatalogue Spells { get; private set; } = null!;
        public ClaimantCatalogue Claimants { get; private set; } = null!;

        private GameContent() { }

        /// <summary>
        /// Loads all content. Every file's errors are gathered, each prefixed with its path, into one
        /// <see cref="ContentException"/>; claimants are checked only once their abilities have loaded.
        /// </summary>
        /// <summary>
        /// 64-bit FNV-1a over every file this content was loaded from (its path, then its text, in load order). Replays
        /// carry it, so a replay played against other numbers says so instead of just diverging.
        /// </summary>
        public ulong Fingerprint { get; private set; } = Fingerprints.Empty;

        public static GameContent Load(Func<string, string> read)
        {
            if (read == null) throw new ArgumentNullException(nameof(read));
            var errors = new List<string>();
            var c = new GameContent { Effects = new EffectRegistry() };
            Func<string, string> inner = read;
            read = path =>
            {
                string text = inner(path);
                c.Fingerprint = Fingerprints.Add(Fingerprints.Add(c.Fingerprint, path), text);
                return text;
            };
            StandardEffects.Register(c.Effects);

            c.Map = Read(errors, read, MapPath, MapLoader.Load)!;
            c.Structures = Read(errors, read, "structures/structures.json", StructureCatalogue.Load)!;
            c.Levies = Read(errors, read, "levies/levies.json", LevyRoster.Load)!;
            c.Monsters = Read(errors, read, "monsters/camps.json", MonsterCatalogue.Load)!;
            c.Crown = Read(errors, read, "objectives/crown.json", CrownRules.Load)!;
            c.Regalia = Read(errors, read, "regalia/regalia.json", RegaliaCatalogue.Load)!;
            c.Economy = Read(errors, read, "economy/economy.json", EconomyRules.Load)!;
            c.Abilities = Read(errors, read, "abilities/claimants.json", json => AbilityLibrary.Load(json, c.Effects))!;
            c.Devices = Read(errors, read, "devices/devices.json", json => DeviceCatalogue.Load(json, c.Effects))!;
            if (c.Devices != null && c.Regalia != null) c.Regalia.Know(c.Devices, errors, "regalia/regalia.json: ");
            c.Spells = Read(errors, read, "spells/spells.json", json => SpellCatalogue.Load(json, c.Effects))!;
            if (c.Abilities != null)
                c.Claimants = Read(errors, read, "claimants/claimants.json", json => ClaimantCatalogue.Load(json, c.Abilities))!;
            if (errors.Count > 0) throw new ContentException(errors);
            for (int i = 0; i < c.Devices!.Count; i++) c.Abilities!.Add(c.Devices[i].Ability);
            for (int i = 0; i < c.Spells!.Count; i++) c.Abilities!.Add(c.Spells[i]);
            return c;
        }

        private static T? Read<T>(List<string> errors, Func<string, string> read, string path, Func<string, T> load) where T : class
        {
            try
            {
                return load(read(path));
            }
            catch (ContentException e)
            {
                for (int i = 0; i < e.Errors.Count; i++) errors.Add($"{path}: {e.Errors[i]}");
                return null;
            }
        }
    }
}
