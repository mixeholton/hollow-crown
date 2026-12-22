using System;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HollowCrown.Editor
{
    /// <summary>The HUD drawn over pictures (M6, tools/unity.sh shot), from matches played in the editor.</summary>
    public static class HudShot
    {
        /// <summary>
        /// The player's panel: a Claimant at level 7 with a piece of Regalia, hurt and shielded, two abilities cooling,
        /// points to spend, recalling.
        /// </summary>
        /// <param name="shop">Later in the match, with gold to spend and the shop open.</param>
        public static void Draw(GameContent content, RenderTexture target, bool shop = false)
        {
            MatchSession session = MatchFactory.Create(content, MatchConfig.Standard(1, 3));
            Unit me = session.Team1[0];
            session.Match.Step();
            session.World.Shop!.TryBuy(session.World, me, content.Regalia.Get("regalia.pilgrim_boots").Index);
            EconomySystem.GrantExperience(me, (Progression.TotalExperienceFor(7) + Progression.TotalExperienceFor(8)) / 2);
            foreach (int slot in new[] { 0, 1, 2, 0, 3 }) me.Abilities.Learn(slot);
            for (int t = 0; t < (shop ? 400 : 95) * 30; t++) session.Match.Step();
            if (!shop) session.World.Commands.Enqueue(Command.Recall(me.Id));

            var wire = new WireContent(content);
            var snapshot = new Snapshot();
            var hud = new OwnHud(content, wire);
            for (int t = 0; t < 90; t++)
            {
                if (t == 89) // hurt only now: the fountain heals
                {
                    session.World.Combat.Deal(null, me, DamageType.True, 420f);
                    me.AddResource(-260f);
                    me.Shields.Add(default, 120f, session.World.Tick + 900);
                }
                session.Match.Step();
                snapshot.Capture(session.World, me.Team, wire);
                snapshot.Private(0).CooldownTicks[0] = 200 - t;
                snapshot.Private(0).CooldownTicks[2] = 2_400 - t * 20;
                hud.Update(snapshot, me.Id);
            }
            Overlay(target, hud, (view, keys) =>
            {
                var window = new ShopView(view.Screen, hud.Shop, keys);
                window.Show(shop);
                window.Apply(hud);
            });
        }

        /// <summary>
        /// A fight as a player sees it: a Medium 5v5 up to the first moment, three minutes in or later, with five living
        /// Claimants or more near one of Team 1's, two of each side at least; the units as drawn and the bars over them.
        /// </summary>
        /// <param name="shoot">Takes the picture and calls back with it, to draw the HUD over it.</param>
        public static void Fight(GameContent content, Camera camera, GreyboxMaterials materials, Action<Action<RenderTexture>> shoot)
        {
            MatchConfig config = MatchConfig.Standard(5, 9);
            MatchSession session = MatchFactory.Create(content, config);
            var driver = new BotDriver(session.World, BotMatch.Utilities(session, content, config));
            var wire = new WireContent(content);
            var looks = new UnitLooks(content, wire);
            var snapshot = new Snapshot();
            var known = new ClientMatchView(content, wire, TeamId.Team1); // all along: the minimap remembers
            Unit? me = null;
            while (me == null && session.World.Tick < 20 * 60 * 30)
            {
                driver.Think();
                session.Match.Step();
                if (session.World.Tick % 15 != 0) continue;
                snapshot.Capture(session.World, TeamId.Team1, wire);
                known.Update(snapshot);
                if (session.World.Tick >= 3 * 60 * 30) me = InAFight(session);
            }
            if (me == null) throw new InvalidOperationException("no fight in twenty minutes");

            var history = new SnapshotHistory();
            history.Capture(session.World, me.Team, wire);
            var interpolator = new SnapshotInterpolator();
            interpolator.Update(history, (uint)session.World.Tick, session.World.Tick);
            var scene = new UnitScene(looks);
            scene.Update(interpolator);
            var hud = new OwnHud(content, wire);
            hud.Update(snapshot, me.Id);
            var map = new MiniMap(content.Map, looks);
            map.Update(known, me.Id);
            var fog = new TeamFog(content.Map, looks);
            fog.Update(snapshot);

            UnitId id = me.Id;
            TeamId team = me.Team;
            var root = new GameObject("Units");
            using (var views = new UnitViews(root.transform, materials))
            {
                views.Apply(scene);
                PlayerCamera.Look(camera, me.Position);
                shoot(target =>
                {
                    camera.aspect = target.width / (float)target.height;
                    MiniMapView? miniMap = null;
                    Overlay(target, hud, (view, _) =>
                    {
                        var bars = new UnitBarsView(view.Screen);
                        miniMap = new MiniMapView(view.Screen, content.Map, map, fog);
                        RuntimePanels.Layout();
                        bars.Apply(scene, camera, id, team);
                        miniMap.Apply(camera);
                    });
                    miniMap?.Dispose(); // drawn by now
                    camera.ResetAspect();
                });
            }
            Object.DestroyImmediate(root);
        }

        private static Unit? InAFight(MatchSession session)
        {
            foreach (Unit me in session.Team1)
            {
                if (me.IsDead) continue;
                int allies = 0, enemies = 0;
                foreach (Unit u in session.World.Units)
                {
                    if (u.Role != UnitRole.Claimant || u.IsDead || Vec2.Distance(u.Position, me.Position) > 8f || !session.World.CanSee(me.Team, u)) continue;
                    if (u.Team == me.Team) allies++;
                    else enemies++;
                }
                if (allies >= 2 && enemies >= 2 && allies + enemies >= 5) return me;
            }
            return null;
        }

        private static void Overlay(RenderTexture target, OwnHud hud, Action<OwnHudView, InputActionMap> more)
        {
            using InputActionMap keys = ControlBindings.CreateDefault();
            UIDocument document = OwnHudView.CreateDocument(null);
            PanelSettings settings = Object.Instantiate(document.panelSettings);
            settings.targetTexture = target;
            document.panelSettings = settings;
            var view = new OwnHudView(document.rootVisualElement, keys);
            view.Apply(hud);
            more(view, keys);
            for (int pass = 0; pass < 2; pass++) RuntimePanels.Draw(); // glyphs come into the atlas on the first
            Object.DestroyImmediate(document.gameObject);
            Object.DestroyImmediate(settings);
        }
    }
}
