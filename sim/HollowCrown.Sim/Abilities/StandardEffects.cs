namespace HollowCrown.Sim.Abilities
{
    /// <summary>Registers every built-in effect type under the name used in ability JSON.</summary>
    public static class StandardEffects
    {
        public static void Register(EffectRegistry registry)
        {
            registry.Register("Damage", DamageEffect.Read);
            registry.Register("Heal", HealEffect.Read);
            registry.Register("Shield", ShieldEffect.Read);
            registry.Register("Dash", DashEffect.Read);
            registry.Register("Step", StepEffect.Read);
            registry.Register("ToBulwark", ToBulwarkEffect.Read);
            registry.Register("Knockback", KnockbackEffect.Read);
            registry.Register("ApplyStatus", ApplyStatusEffect.Read);
            registry.Register("ModifyStat", ModifyStatEffect.Read);
            registry.Register("RaiseWall", RaiseWallEffect.Read);
            registry.Register("Reveal", RevealEffect.Read);
            registry.Register("PutOut", PutOutEffect.Read);
            registry.Register("Corrode", CorrodeEffect.Read);
            registry.Register("Sear", SearEffect.Read);
            registry.Register("Summon", Summons.SummonEffect.Read);
            registry.Register("AllBlows", AllBlowsEffect.Read);
            registry.Register("Wound", WoundEffect.Read);
            registry.Register("Plate", PlateEffect.Read);
            registry.Register("Shatter", ShatterEffect.Read);
            registry.Register("Grind", GrindEffect.Read);
            registry.Register("Wash", WashEffect.Read);
            registry.Register("Slops", SlopsEffect.Read);
            registry.Register("Heat", HeatEffect.Read);
            registry.Register("Quench", r => QuenchEffect.Read(r, registry));
            registry.Register("Tie", TieEffect.Read);
            registry.Register("Tighten", r => TightenEffect.Read(r, registry));
            registry.Register("Swarm", r => SwarmEffect.Read(r, registry));
            registry.Register("Rise", r => RiseEffect.Read(r, registry));
            registry.Register("Broach", BroachEffect.Read);
            registry.Register("Brim", BrimEffect.Read);
            registry.Register("Plough", r => PloughEffect.Read(r, registry));
            registry.Register("Bog", r => BogEffect.Read(r, registry));
            registry.Register("Note", NoteEffect.Read);
            registry.Register("Chord", r => ChordEffect.Read(r, registry));
            registry.Register("Nails", NailsEffect.Read);
            registry.Register("Chain", r => ChainEffect.Read(r, registry));
            registry.Register("Don", DonEffect.Read);
            registry.Register("Lend", LendEffect.Read);
            registry.Register("Collect", CollectEffect.Read);
            registry.Register("Crash", r => CrashEffect.Read(r, registry));
            registry.Register("Grease", GreaseEffect.Read);
            registry.Register("TakePost", TakePostEffect.Read);
            registry.Register("Express", ExpressEffect.Read);
            registry.Register("TurnTide", TurnTideEffect.Read);
            registry.Register("Load", LoadEffect.Read);
            registry.Register("Fireworks", FireworksEffect.Read);
            registry.Register("Music", MusicEffect.Read);
            registry.Register("TakeOn", TakeOnEffect.Read);
            registry.Register("PassOn", PassOnEffect.Read);
            registry.Register("Surround", SurroundEffect.Read);
            registry.Register("Coat", CoatEffect.Read);
            registry.Register("EachBody", r => EachBodyEffect.Read(r, registry));
            registry.Register("Ferry", r => FerryEffect.Read(r, registry));
            registry.Register("Swap", SwapEffect.Read);
            registry.Register("ChangeEnds", ChangeEndsEffect.Read);
            registry.Register("Likeness", LikenessEffect.Read);
            registry.Register("Trade", TradeEffect.Read);
            registry.Register("Shuffle", ShuffleEffect.Read);
            registry.Register("Taper", TaperEffect.Read);
            registry.Register("Refresh", RefreshEffect.Read);
            // These carry nested effect lists, so they read with the registry itself.
            registry.Register("SpawnProjectile", r => SpawnProjectileEffect.Read(r, registry));
            registry.Register("SpawnArea", r => SpawnAreaEffect.Read(r, registry));
            registry.Register("Oath", r => OathEffect.Read(r, registry));
            registry.Register("HideInLevy", r => HideInLevyEffect.Read(r, registry));
            registry.Register("Execute", r => ExecuteEffect.Read(r, registry));
            registry.Register("Glyph", r => GlyphEffect.Read(r, registry));
            registry.Register("Reel", r => ReelEffect.Read(r, registry));
            registry.Register("Deploy", DeployEffect.Read);
            registry.Register("Vow", r => VowEffect.Read(r, registry));
            registry.Register("Toll", r => TollEffect.Read(r, registry));
            registry.Register("Unseen", r => UnseenEffect.Read(r, registry));
            registry.Register("Foretell", r => ForetellEffect.Read(r, registry));
            registry.Register("Arc", r => Summons.ArcEffect.Read(r, registry));
            registry.Register("MarkHour", r => MarkHourEffect.Read(r, registry));
        }
    }
}
