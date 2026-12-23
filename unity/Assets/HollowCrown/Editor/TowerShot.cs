using System;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.Editor
{
    /// <summary>
    /// The player under an enemy Bulwark that shoots at it (tools/unity.sh shot, towers.png), one near its own Bulwark
    /// (towers-own.png), an enemy the pointer is on (meant.png), and the grey world after it fell (dead.png).
    /// </summary>
    public static class TowerShot
    {
        public static void Draw(GameContent content, Camera camera, GreyboxMaterials materials, Action<string, Action<RenderTexture>> shoot)
        {
            MatchSession session = MatchFactory.Create(content, MatchConfig.Standard(1, 3));
            var wire = new WireContent(content);
            var looks = new UnitLooks(content, wire);
            var history = new SnapshotHistory();
            var known = new ClientMatchView(content, wire, TeamId.Team1);
            var hud = new OwnHud(content, wire);
            var scene = new UnitScene(looks);
            var towers = new TowerScene(content, known, looks);
            Unit me = session.Team1[0], foe = session.Team2[0];
            UnitId meant = UnitId.None;

            var root = new GameObject("Towers");
            using var grey = new GreyedWorld();
            using (var units = new UnitViews(root.transform, materials))
            using (var structures = new StructuresView(root.transform, materials, looks))
            using (var rings = new TowersView(root.transform, materials, TeamId.Team1))
            using (var mark = new MeantView(root.transform, materials))
            {
                double now = 0;
                void Show(string name)
                {
                    Snapshot s = history.Capture(session.World, TeamId.Team1, wire);
                    known.Update(s);
                    hud.Update(s, me.Id);
                    var moment = new SnapshotInterpolator();
                    moment.Update(history, (uint)session.World.Tick, session.World.Tick);
                    scene.Update(moment);
                    towers.Update(scene, me.Id, hud.AimedAtBy);
                    units.Apply(scene, now, null, meant);
                    mark.Apply(scene, meant.IsNone ? -1 : scene.Find(meant));
                    structures.Apply(known, now);
                    rings.Apply(towers, now);
                    PlayerCamera.Look(camera, me.Position);
                    shoot(name, target => HudShot.Overlay(target, hud, (view, _) => new DangerView(view.Screen).Apply(hud)));
                }
                void Stand(Vec2 at)
                {
                    for (int t = 0; t < 6; t++)
                    {
                        me.Position = at;
                        session.Match.Step();
                    }
                }
                Unit theirs = Outer(session.World, TeamId.Team2), ours = Outer(session.World, TeamId.Team1);
                Stand(ours.Position + new Vec2(3f, -2f));
                Show("towers-own.png");
                foe.Position = ours.Position + new Vec2(6f, -1f);
                Stand(ours.Position + new Vec2(3f, -2f));
                meant = foe.Id;
                Show("meant.png");
                meant = UnitId.None;
                foe.Position = theirs.Position + new Vec2(20f, 0f);
                Stand(theirs.Position + new Vec2(-6.5f, -1.5f));
                Show("towers.png");
                session.World.Combat.Deal(theirs, me, DamageType.True, 1e6f);
                session.Match.Step();
                grey.Apply(true, 0);
                grey.Apply(true, 5);
                Show("dead.png");
            }
            Object.DestroyImmediate(root);
        }

        private static Unit Outer(World world, TeamId team)
        {
            foreach (Unit u in world.Units)
                if (u.Team == team && u.Brain.Kind == BrainKind.Bulwark && !u.IsInvulnerable) return u;
            throw new InvalidOperationException("no outer Bulwark");
        }
    }
}
