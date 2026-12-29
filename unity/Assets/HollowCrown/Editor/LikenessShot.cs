using System;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.Editor
{
    /// <summary>
    /// Sidony, the Court Painter, among her likenesses (tools/unity.sh shot likeness): likeness.png as she sees them, and
    /// likeness-foe.png as her enemy does, at the same tick, one of them just torn; likeness-near.png near by.
    /// </summary>
    public static class LikenessShot
    {
        public static void Draw(GameContent content, Camera camera, GreyboxMaterials materials, Action<int, int, string, Action<RenderTexture>?> shoot)
        {
            foreach (bool mine in new[] { true, false })
            {
                MatchConfig config = MatchConfig.Standard(1, 5);
                (config.Team1, config.Team2) = (new[] { "claimant.sidony" }, new[] { "claimant.grael" });
                MatchSession session = MatchFactory.Create(content, config);
                World world = session.World;
                Unit her = session.Team1[0], foe = session.Team2[0];
                foreach (Unit u in new[] { her, foe })
                {
                    for (int slot = 0; slot < 4; slot++) u.Abilities.Learn(slot);
                    u.Stats.SetBase(StatId.MaxHealth, 2000);
                    u.RestoreFullHealth();
                    u.RestoreFullResource();
                }
                (her.Position, foe.Position) = (new Vec2(110f, 62f), new Vec2(115f, 63.5f));
                var wire = new WireContent(content);
                var looks = new EffectLooks(content, wire);
                var history = new SnapshotHistory();
                var interpolator = new SnapshotInterpolator();
                var units = new UnitScene(new UnitLooks(content, wire));
                var casts = new CastScene(looks);
                var field = new FieldScene(looks);
                var hits = new HitScene();
                var motes = new MoteScene(looks);
                Unit me = mine ? her : foe;
                var leads = new PlayerControls(new ClaimantKits(content, wire), me.Id, me.Team);
                var root = new GameObject("Likeness shot");
                using (var bodies = new UnitViews(root.transform, SideColours.Seen(materials, me.Team)))
                using (var flying = new MoteView(root.transform))
                using (var rings = new MeantView(root.transform, materials))
                {
                    const int ticks = 60;
                    for (int t = 0; t < ticks; t++)
                    {
                        if (t == 5) Likenesses.Call(world, her, 2, 900);
                        if (t == 6) (her.BodyAt(1)!.Position, her.BodyAt(2)!.Position) = (new Vec2(107f, 63.5f), new Vec2(111.5f, 65f));
                        if (t == 20) world.Combat.Deal(foe, her, DamageType.True, 700f);
                        if (t == ticks - 12) world.Commands.Enqueue(Command.Cast(her.Id, 1, foe.Position));
                        if (t == ticks - 6) world.Combat.Deal(foe, her.BodyAt(2)!, DamageType.True, 1e6f);
                        session.Match.Step();
                        history.Capture(world, me.Team, wire);
                        history.TryGet((uint)world.Tick, out Snapshot newest);
                        interpolator.Update(history, (uint)world.Tick, world.Tick - 0.5);
                        units.Update(interpolator);
                        casts.Update(interpolator, units, newest);
                        field.Update(interpolator, units, newest);
                        hits.Update(interpolator, units, newest, me.Id);
                        motes.Update(interpolator, units, field, casts, hits, her.Position);
                        leads.Frame(units, true, foe.Position);
                        bodies.Apply(units, t * SimInfo.SecondsPerTick);
                    }
                    PlayerCamera.Look(camera, new Vec2(110f, 63f));
                    flying.Apply(motes);
                    rings.Apply(units, -1, leads);
                    var seen = new Snapshot();
                    seen.Capture(world, me.Team, wire);
                    var hud = new OwnHud(content, wire);
                    hud.Update(seen, me.Id);
                    shoot(1920, 1080, mine ? "likeness.png" : "likeness-foe.png", target =>
                    {
                        camera.aspect = target.width / (float)target.height;
                        HudShot.Overlay(target, hud, (view, _) =>
                        {
                            var bars = new UnitBarsView(view.Screen);
                            RuntimePanels.Layout();
                            bars.Apply(units, camera, me.Id, me.Team, hud);
                        });
                        camera.ResetAspect();
                    });
                    if (mine)
                    {
                        camera.transform.position += camera.transform.forward * 9f;
                        shoot(1920, 1080, "likeness-near.png", null);
                    }
                }
                Object.DestroyImmediate(root);
            }
        }
    }
}
