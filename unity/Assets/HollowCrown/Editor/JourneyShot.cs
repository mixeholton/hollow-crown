using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.Editor
{
    /// <summary>
    /// Those who are about to be elsewhere (tools/unity.sh shot journey), seen by Team 1. journey.png, from the left: a mate's
    /// recall just begun, an enemy's nearly made, and an enemy who has just gone. journey-out.png: where a passage of the
    /// enemy's is about to let somebody out, with one lying in wait.
    /// </summary>
    public static class JourneyShot
    {
        public static void Draw(GameContent content, Camera camera, GreyboxMaterials materials, Action<int, int, string> shoot)
        {
            var wire = new WireContent(content);
            var session = MatchFactory.Create(content, new MatchConfig
            {
                Team1 = new[] { "claimant.vesper", "claimant.brakka", "claimant.wren" }, Team2 = new[] { "claimant.grael", "claimant.kesh", "claimant.quill" }, Seed = 3,
            });
            World world = session.World;
            var history = new SnapshotHistory();
            var looks = new EffectLooks(content, wire);
            var interpolator = new SnapshotInterpolator();
            var units = new UnitScene(new UnitLooks(content, wire));
            var (field, casts, hits, journeys, motes) = (new FieldScene(looks), new CastScene(looks), new HitScene(), new JourneyScene(content), new MoteScene(looks));
            Passage stair = content.Map.Passages.First(p => p.Team == TeamId.Team2);
            var middle = new Vec2(110f, 62f);
            Unit mate = session.Team1[0], near = session.Team2[0], gone = session.Team2[1], comes = session.Team2[2], waits = session.Team1[1];
            session.Team1[2].Position = middle + new Vec2(1f, -4f);
            mate.Position = middle + new Vec2(-7f, 0f);
            near.Position = middle;
            gone.Position = middle + new Vec2(7f, 1f);
            int recall = (int)SimInfo.SecondsToTicks(content.Economy.RecallSeconds), wait = (int)SimInfo.SecondsToTicks(content.Economy.PassageSeconds);
            var root = new GameObject("Journey shot");
            using (var bodies = new UnitViews(root.transform, materials))
            using (var rings = new JourneysView(root.transform, materials))
            using (var air = new MoteView(root.transform))
            {
                int ticks = recall + 6; // the last of them drawn is four after the first has gone
                void Frame(Vec2 eye)
                {
                    session.Match.Step();
                    history.Capture(world, TeamId.Team1, wire);
                    history.TryGet((uint)world.Tick, out Snapshot newest);
                    interpolator.Update(history, (uint)world.Tick, world.Tick - 0.5);
                    units.Update(interpolator);
                    casts.Update(interpolator, units, newest);
                    field.Update(interpolator, units, newest);
                    hits.Update(interpolator, units, newest, mate.Id);
                    journeys.Update(interpolator, newest, mate.Id);
                    motes.Update(interpolator, units, field, casts, hits, eye, journeys);
                    bodies.Apply(units, world.Tick * SimInfo.SecondsPerTick);
                }
                void Shoot(Vec2 eye, string name)
                {
                    rings.Apply(journeys);
                    PlayerCamera.Look(camera, eye);
                    air.Apply(motes);
                    shoot(1920, 1080, name);
                }
                for (int t = 0; t < ticks; t++)
                {
                    if (t == 1) world.Commands.Enqueue(Command.Recall(gone.Id));
                    if (t == 40) world.Commands.Enqueue(Command.Recall(near.Id));
                    if (t == ticks - 70) world.Commands.Enqueue(Command.Recall(mate.Id));
                    Frame(middle);
                }
                Shoot(middle, "journey.png");
                waits.Position = stair.Exit + new Vec2(-3f, -1f); // not before: a Bulwark stands there
                comes.Position = stair.Door;
                for (int t = 0; t < wait - 8; t++) Frame(stair.Exit);
                Shoot(stair.Exit, "journey-out.png");
            }
            Object.DestroyImmediate(root);
        }
    }
}
