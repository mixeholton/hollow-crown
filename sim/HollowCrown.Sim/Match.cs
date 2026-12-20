using System;
using System.Collections.Generic;

namespace HollowCrown.Sim
{
    /// <summary>
    /// Runs a <see cref="World"/> one fixed tick at a time, calling each system in <see cref="SimPhase"/> order.
    /// Systems in the same phase run in the order they were given.
    /// </summary>
    public sealed class Match
    {
        private readonly ISimSystem[] _systems;

        public Match(World world, IReadOnlyList<ISimSystem> systems)
        {
            World = world ?? throw new ArgumentNullException(nameof(world));
            _systems = SortByPhase(systems ?? throw new ArgumentNullException(nameof(systems)));
        }

        public World World { get; }

        /// <summary>Simulates exactly one tick. Does nothing once the match is over (a Throne has fallen).</summary>
        public void Step()
        {
            if (World.IsOver) return;
            World.AdvanceTick();
            for (int i = 0; i < _systems.Length; i++)
                _systems[i].Tick(World);
        }

        /// <summary>Stable insertion sort: same-phase systems keep their registration order.</summary>
        private static ISimSystem[] SortByPhase(IReadOnlyList<ISimSystem> systems)
        {
            var sorted = new ISimSystem[systems.Count];
            for (int i = 0; i < systems.Count; i++)
            {
                ISimSystem system = systems[i] ?? throw new ArgumentException($"System {i} is null.", nameof(systems));
                int j = i;
                while (j > 0 && sorted[j - 1].Phase > system.Phase)
                {
                    sorted[j] = sorted[j - 1];
                    j--;
                }
                sorted[j] = system;
            }
            return sorted;
        }
    }
}
