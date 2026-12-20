namespace HollowCrown.Sim.Abilities
{
    /// <summary>Which ability an effect was written in, read from its content path ("vesper.umbral_lance.effects[0]").</summary>
    public static class EffectOwner
    {
        /// <summary>The ability id at the front of <paramref name="path"/>, or "" if the path is not inside an ability's effects.</summary>
        public static string AbilityOf(string path)
        {
            int end = path.IndexOf(".effects[", System.StringComparison.Ordinal);
            return end > 0 ? path.Substring(0, end) : "";
        }
    }
}
