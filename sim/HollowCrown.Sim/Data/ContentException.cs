using System;
using System.Collections.Generic;

namespace HollowCrown.Sim.Data
{
    /// <summary>Game content (abilities, characters, items, maps) failed validation. Lists every problem found.</summary>
    public sealed class ContentException : Exception
    {
        public ContentException(IReadOnlyList<string> errors)
            : base($"{errors.Count} content error(s):\n  " + string.Join("\n  ", errors))
        {
            Errors = errors;
        }

        public IReadOnlyList<string> Errors { get; }
    }
}
