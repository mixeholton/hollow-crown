namespace HollowCrown.Sim.Core
{
    /// <summary>32-bit FNV-1a of a string: a stable number for a content id, used in state hashes and replays.</summary>
    public static class Fnv1a
    {
        public static int Hash(string text)
        {
            unchecked
            {
                uint hash = 2166136261;
                for (int i = 0; i < text.Length; i++)
                {
                    hash ^= text[i];
                    hash *= 16777619;
                }
                return (int)hash;
            }
        }
    }
}
