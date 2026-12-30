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
        /// <summary>Gold for the Claimant who gets the kill of another (<see cref="Scoring.MatchScore"/> says who).</summary>
        public int KillGold;
        /// <summary>Gold shared equally by everyone who gets an assist on that kill, each share rounded down.</summary>
        public int AssistGold;
        /// <summary>Experience a fallen Claimant is worth per level it had, shared as any other kill's.</summary>
        public float KillExperiencePerLevel;
        /// <summary>How long a recall must channel, unhurt and free to act, before the Claimant is sent home.</summary>
        public float RecallSeconds;
        /// <summary>How long one stands at the door of a passage before it takes one through (<see cref="PassageSystem"/>).</summary>
        public float PassageSeconds;
        /// <summary>Share of max health and resource a Claimant in its own fountain regains each second.</summary>
        public float FountainRestorePerSecond;
        /// <summary>Share of its max health an enemy who stands in it loses each second.</summary>
        public float FountainBurnPerSecond;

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
                KillGold = r.OptionalInt("killGold", 0),
                AssistGold = r.OptionalInt("assistGold", 0),
                KillExperiencePerLevel = r.OptionalFloat("killExperiencePerLevel", 0f),
                RecallSeconds = r.RequireFloat("recallSeconds"),
                PassageSeconds = r.OptionalFloat("passageSeconds", 1.5f),
                FountainRestorePerSecond = r.RequireFloat("fountainRestorePerSecond"),
                FountainBurnPerSecond = r.OptionalFloat("fountainBurnPerSecond", 0f),
            };
            if (rules.StartingGold < 0 || rules.PassiveGoldPerSecond < 0 || !(rules.PassiveGoldFromSeconds >= 0f))
                r.Error("gold values must not be negative");
            if (rules.KillGold < 0 || rules.AssistGold < 0 || !(rules.KillExperiencePerLevel >= 0f))
                r.Error("kill rewards must not be negative");
            if (!(rules.RecallSeconds > 0f)) r.Error("recallSeconds must be positive");
            if (!(rules.PassageSeconds > 0f)) r.Error("passageSeconds must be positive");
            if (!(rules.FountainRestorePerSecond > 0f) || rules.FountainRestorePerSecond > 1f)
                r.Error("fountainRestorePerSecond must be above 0 and at most 1");
            if (!(rules.FountainBurnPerSecond >= 0f) || rules.FountainBurnPerSecond > 1f) r.Error("fountainBurnPerSecond must be 0 to 1");
            r.ReportUnknownProperties();
            if (errors.Count > 0) throw new ContentException(errors);
            return rules;
        }
    }
}
