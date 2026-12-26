using System;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using UnityEngine;

namespace HollowCrown.Editor
{
    /// <summary>The death recap over the panel of a player who lies dead (tools/unity.sh shot choose).</summary>
    public static class RecapShot
    {
        public static void Draw(GameContent content, RenderTexture target)
        {
            var wire = new WireContent(content);
            MatchSession session = MatchFactory.Create(content, MatchConfig.Standard(5, 3));
            Unit me = session.Team1[2];
            var snapshot = new Snapshot();
            var own = new OwnHud(content, wire);
            Show(session.World);
            RecapHud recap = Fall(content, wire, session, me, ordinary: true);
            Show(session.World);
            HudShot.Overlay(target, own, (view, _) => new RecapView(view.Screen).Apply(recap, covered: false));

            void Show(World world)
            {
                session.Match.Step();
                snapshot.Capture(world, me.Team, wire);
                own.Update(snapshot, me.Id);
            }
        }

        /// <summary>One of Team 1 brought down: by three of the enemy and a Bulwark, or in as many ways as the recap has lines for.</summary>
        public static RecapHud Fall(GameContent content, WireContent wire, MatchSession session, Unit me, bool ordinary)
        {
            World world = session.World;
            void Hit(Unit by, float amount, DamageType type, string ability = "") => world.Combat.Deal(by, me, type, amount, ability);
            if (ordinary)
            {
                Hit(Bulwark(world), 60f, DamageType.Physical);
                for (int t = 0; t < 40; t++) session.Match.Step();
                Hit(session.Team2[1], 70f, DamageType.Physical);
                Hit(session.Team2[1], 55f, DamageType.Physical, "kesh.knife_flurry");
                Hit(session.Team2[1], 70f, DamageType.Physical);
                for (int t = 0; t < 50; t++) session.Match.Step();
                Hit(session.Team2[2], 150f, DamageType.Magic, "quill.glyph_of_fire");
                Hit(session.Team2[2], 40f, DamageType.True, "spell.kings_brand");
                Hit(session.Team2[2], 1e6f, DamageType.Magic, "quill.final_edict");
            }
            else
            {
                me.Stats.SetBase(Sim.Stats.StatId.MaxHealth, 90_000f);
                me.RestoreFullHealth();
                Hit(Bulwark(world), 50f, DamageType.True);
                for (int foe = 0; foe < 5; foe++)
                    for (int i = 0; i < 5; i++)
                        for (int k = 0; k < 12; k++) Hit(session.Team2[foe], 90f + 10f * i - 5f * foe, (DamageType)(i % 3), i == 4 ? "" : session.Team2[4 - foe].Abilities[i].Definition!.Id);
                Hit(session.Team2[0], 1e6f, DamageType.True);
            }
            session.Match.Step();
            var word = new DeathRecap();
            word.Capture(world, world.Score.Recent(world.Score.RecentFalls - 1), wire);
            var recap = new RecapHud(content, wire);
            recap.Update(word, word.Tick, dead: true);
            return recap;
        }

        private static Unit Bulwark(World world)
        {
            foreach (Unit u in world.Units) if (u.Team == TeamId.Team2 && u.Role == UnitRole.Structure) return u;
            throw new InvalidOperationException("no Bulwark");
        }
    }
}
