using System.Collections.Generic;
using HollowCrown.Sim.Data;

namespace HollowCrown.Sim.Economy
{
    /// <summary>Gold income and recall (content/economy/economy.json, docs/BLUEPRINT.md §13). Strict loading.</summary>
    public sealed class EconomyRules
    {
        public const int SchemaVersion = 1;

        /// <summary>Gold every Claimant holds on the first tick.</summary>
        public int StartingGold;
        /// <summary>Gold every Claimant gains each whole second from <see cref="PassiveGoldFromSeconds"/> on, alive or dead.</summary>
        public int PassiveGoldPerSecond;
        public float PassiveGoldFromSeconds;
        /// <summary>How long a recall must channel, unhurt and free to act, before the Claimant is sent home.</summary>
        public float RecallSeconds;
        /// <summary>Share of max health and resource a Claimant in its own fountain regains each second.</summary>
        public float FountainRestorePerSecond;

        public static EconomyRules Load(string json)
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
            var r = new ObjectReader(root, "economy", errors);
            int schema = r.OptionalInt("schema", -1);
            if (schema != SchemaVersion) r.Error($"schema must be {SchemaVersion} (found {schema})");
            var rules = new EconomyRules
            {
                StartingGold = r.OptionalInt("startingGold", 0),
                PassiveGoldPerSecond = r.OptionalInt("passiveGoldPerSecond", 0),
                PassiveGoldFromSeconds = r.OptionalFloat("passiveGoldFromSeconds", 0f),
                RecallSeconds = r.RequireFloat("recallSeconds"),
                FountainRestorePerSecond = r.RequireFloat("fountainRestorePerSecond"),
            };
            if (rules.StartingGold < 0 || rules.PassiveGoldPerSecond < 0 || !(rules.PassiveGoldFromSeconds >= 0f))
                r.Error("gold values must not be negative");
            if (!(rules.RecallSeconds > 0f)) r.Error("recallSeconds must be positive");
            if (!(rules.FountainRestorePerSecond > 0f) || rules.FountainRestorePerSecond > 1f)
                r.Error("fountainRestorePerSecond must be above 0 and at most 1");
            r.ReportUnknownProperties();
            if (errors.Count > 0) throw new ContentException(errors);
            return rules;
        }
    }
}
