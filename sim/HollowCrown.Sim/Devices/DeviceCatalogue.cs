using System;
using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Devices
{
    /// <summary>
    /// Every device and the rules they share: how far one is set down, how many a Claimant carries of each and has
    /// standing. At most as many as have an ability slot of their own. Strict loading, every error at once.
    /// </summary>
    public sealed class DeviceCatalogue
    {
        public const int SchemaVersion = 1;
        /// <summary>The first ability slot after a Claimant's own four.</summary>
        public const int FirstSlot = AbilitySlots.Ultimate + 1;
        public const int MostDevices = 2;

        private readonly DeviceDefinition[] _all;

        private DeviceCatalogue(DeviceDefinition[] all, int carry, int standing, int bounty)
        {
            _all = all;
            Carry = carry;
            Standing = standing;
            Bounty = bounty;
        }

        /// <summary>The most a Claimant carries of each.</summary>
        public int Carry { get; }
        /// <summary>The most of each a Claimant has standing: the oldest goes when one more is set down.</summary>
        public int Standing { get; }
        /// <summary>Gold for breaking one.</summary>
        public int Bounty { get; }
        public int Count => _all.Length;
        public DeviceDefinition this[int index] => _all[index];

        public DeviceDefinition? Find(string id) => Array.Find(_all, d => d.Id == id);

        /// <summary>Gives a Claimant the slots to carry them in, empty.</summary>
        public void Equip(Unit claimant)
        {
            for (int i = 0; i < _all.Length; i++) claimant.Abilities.Assign(_all[i].Slot, _all[i].Ability);
        }

        public static DeviceCatalogue Load(string json, EffectRegistry effects)
        {
            JsonValue root;
            try
            {
                root = JsonReader.Parse(json);
            }
            catch (JsonException e)
            {
                throw new ContentException(new[] { e.Message });
            }

            var errors = new List<string>();
            var r = new ObjectReader(root, "devices", errors);
            int schema = r.OptionalInt("schema", -1);
            if (schema != SchemaVersion) r.Error($"schema must be {SchemaVersion} (found {schema})");
            float reach = r.RequireFloat("reach"), cooldown = r.RequireFloat("cooldown");
            if (!(reach > 0f) || !(cooldown >= 0f)) r.Error("reach must be positive and cooldown not negative");
            int carry = r.OptionalInt("carry", 0), standing = r.OptionalInt("standing", 0), bounty = r.OptionalInt("bounty", 0);
            if (carry < 1 || carry > AbilityLibrary.MaxAllowedRank) r.Error($"carry must be from 1 to {AbilityLibrary.MaxAllowedRank}");
            if (standing < 1 || bounty < 0) r.Error("standing must be positive and bounty not negative");

            IReadOnlyList<JsonValue> list = r.RequireArray("devices");
            if (list.Count > MostDevices) r.Error($"no more than {MostDevices} devices: one for each ability slot of theirs");
            var all = new List<DeviceDefinition>();
            for (int i = 0; i < list.Count; i++)
            {
                DeviceDefinition d = ReadDevice(r.Child(list[i], $"devices[{i}]"), effects);
                if (all.Exists(other => other.Id == d.Id)) r.Error($"duplicate device id '{d.Id}'");
                d.Index = i;
                all.Add(d);
            }
            r.ReportUnknownProperties();
            foreach ((string path, int length) in r.RankedValuesRead)
                if (length != 1) r.Error($"{path} has {length} values, but a device has no ranks");
            if (errors.Count > 0) throw new ContentException(errors);

            var catalogue = new DeviceCatalogue(all.ToArray(), carry, standing, bounty);
            foreach (DeviceDefinition d in all)
                d.Ability = new AbilityDefinition(d.Id, new Targeting(TargetingType.Point, reach, TargetFilter.Enemy), 0f, carry,
                    RankedValue.Constant(cooldown), RankedValue.Constant(0f), new IEffect[] { new SetDownEffect(d, catalogue) }) { IsCarried = true };
            return catalogue;
        }

        private static DeviceDefinition ReadDevice(ObjectReader e, EffectRegistry effects)
        {
            var d = new DeviceDefinition
            {
                Id = e.RequireString("id"), Radius = e.RequireFloat("radius"), Blows = e.OptionalInt("blows", 0),
                LastsTicks = SimInfo.SecondsToTicks(e.RequireFloat("lastsSeconds")), Sight = e.OptionalFloat("sight", 0f),
                Lights = e.OptionalBool("lights", false), HiddenBeyond = e.OptionalFloat("hiddenBeyond", 0f),
            };
            if (!d.Id.StartsWith("device.", StringComparison.Ordinal)) e.Error("id must begin with \"device.\"");
            if (!(d.Radius > 0f) || d.Blows < 1 || d.LastsTicks < 1) e.Error("radius, blows and lastsSeconds must be positive");
            if (!(d.Sight >= 0f) || !(d.HiddenBeyond >= 0f)) e.Error("sight and hiddenBeyond cannot be negative");
            ObjectReader? trap = e.OptionalObject("trap");
            if (trap != null)
            {
                d.TrapReach = trap.RequireFloat("reach");
                d.ArmTicks = SimInfo.SecondsToTicks(trap.RequireFloat("armSeconds"));
                string at = trap.Path;
                if (d.Id.Length > 0) trap.Path = d.Id; // so that its effects know whose they are (EffectOwner)
                d.OnSprung = effects.ParseList(trap, "effects");
                trap.Path = at;
                if (!(d.TrapReach > 0f) || d.ArmTicks < 0) trap.Error("reach must be positive and armSeconds not negative");
                trap.ReportUnknownProperties();
            }
            e.ReportUnknownProperties();
            return d;
        }
    }
}
