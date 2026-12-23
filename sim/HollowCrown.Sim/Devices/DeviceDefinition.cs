using System;
using HollowCrown.Sim.Abilities;

namespace HollowCrown.Sim.Devices
{
    /// <summary>
    /// A cheap thing a Claimant carries and sets down (docs/BLUEPRINT.md §13): a candle that keeps watch, a trap. From
    /// content/devices/devices.json. What sets it down is an ability of its own in one of the spare slots, whose rank is
    /// how many are carried.
    /// </summary>
    public sealed class DeviceDefinition
    {
        /// <summary>The unit's archetype, and its ability's id.</summary>
        public string Id = "";
        /// <summary>Its place in the catalogue; the ability slot it is carried in is <see cref="Slot"/>.</summary>
        public int Index;
        public float Radius;
        /// <summary>How many auto-attacks break it, however hard they are. Nothing else hurts it.</summary>
        public int Blows;
        public long LastsTicks;
        /// <summary>How far it sees for its side, in metres.</summary>
        public float Sight;
        /// <summary>Its light shows its side what enemies have hidden in it.</summary>
        public bool Lights;
        /// <summary>
        /// Enemies see it only from this near, with a Claimant of theirs, or in a light of theirs; 0: like any other unit.
        /// </summary>
        public float HiddenBeyond;

        /// <summary>What it does to the first enemy Claimant who comes within <see cref="TrapReach"/>; empty: no trap.</summary>
        public IEffect[] OnSprung = Array.Empty<IEffect>();
        public float TrapReach;
        /// <summary>How long after it is set down it can be sprung.</summary>
        public long ArmTicks;

        /// <summary>What sets it down.</summary>
        public AbilityDefinition Ability = null!;

        public bool IsTrap => OnSprung.Length > 0;
        public int Slot => DeviceCatalogue.FirstSlot + Index;
    }

    /// <summary>What makes a unit a device: which, whose and since when. Empty for every other unit.</summary>
    public sealed class DeviceState
    {
        public DeviceDefinition? Definition { get; private set; }
        /// <summary>The Claimant who set it down.</summary>
        public Units.UnitId Owner { get; private set; }
        public long SetAtTick { get; private set; }

        internal void Set(DeviceDefinition definition, Units.UnitId owner, long tick)
        {
            Definition = definition;
            Owner = owner;
            SetAtTick = tick;
        }

        internal void Clear()
        {
            Definition = null;
            Owner = Units.UnitId.None;
            SetAtTick = 0;
        }
    }
}
