using System.Collections.Generic;
using HollowCrown.Sim.Data;

namespace HollowCrown.Sim.Objectives
{
    /// <summary>The Hollow Crown's numbers (content/objectives/crown.json, docs/BLUEPRINT.md §13). Strict loading.</summary>
    public sealed class CrownRules
    {
        public const int SchemaVersion = 1;

        /// <summary>Match time at which the crown appears on the dais.</summary>
        public float SpawnSeconds;
        /// <summary>How long a Claimant must channel, unhurt and free to act, to take the crown.</summary>
        public float ChannelSeconds;
        /// <summary>Greatest distance between the Claimant's centre and the crown while channelling.</summary>
        public float ClaimRange;
        /// <summary>Move speed change of the Crowned one, as an additive percentage (-0.1 = 10% slower).</summary>
        public float CarrierMoveSpeed;
        /// <summary>While the Crowned one lives: attack damage and ability power of every allied Claimant, additive percent.</summary>
        public float AuraClaimantPower;
        /// <summary>While the Crowned one lives: move speed of every allied Levy, additive percent.</summary>
        public float AuraLevyMoveSpeed;

        public static CrownRules Load(string json)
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
            var r = new ObjectReader(root, "crown", errors);
            int schema = r.OptionalInt("schema", -1);
            if (schema != SchemaVersion) r.Error($"schema must be {SchemaVersion} (found {schema})");
            var rules = new CrownRules
            {
                SpawnSeconds = r.RequireFloat("spawnSeconds"),
                ChannelSeconds = r.RequireFloat("channelSeconds"),
                ClaimRange = r.RequireFloat("claimRange"),
                CarrierMoveSpeed = r.OptionalFloat("carrierMoveSpeed", 0f),
                AuraClaimantPower = r.OptionalFloat("auraClaimantPower", 0f),
                AuraLevyMoveSpeed = r.OptionalFloat("auraLevyMoveSpeed", 0f),
            };
            if (!(rules.SpawnSeconds >= 0f)) r.Error("spawnSeconds must not be negative");
            if (!(rules.ChannelSeconds > 0f) || !(rules.ClaimRange > 0f)) r.Error("channelSeconds and claimRange must be positive");
            if (!(rules.CarrierMoveSpeed > -1f) || rules.CarrierMoveSpeed > 0f) r.Error("carrierMoveSpeed must be in (-1, 0]");
            if (!(rules.AuraClaimantPower >= 0f) || !(rules.AuraLevyMoveSpeed >= 0f)) r.Error("aura values must not be negative");
            r.ReportUnknownProperties();
            if (errors.Count > 0) throw new ContentException(errors);
            return rules;
        }
    }
}
