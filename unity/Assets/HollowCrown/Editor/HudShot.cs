using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Jungle;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Spells;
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
        /// points to spend, recalling; and Q pressed too early.
        /// </summary>
        /// <param name="shop">Later in the match, with gold to spend and the shop open.</param>
        /// <param name="notice">With a message of the client's over it.</param>
        /// <param name="rests">The ability the pointer rests on, or -1 the level's ring, or -2 the stats, or -3 the picture on the ring; null nowhere.</param>
        /// <param name="who">The Claimant, or null for a standard match's first.</param>
        public static void Draw(GameContent content, RenderTexture target, bool shop = false, bool notice = false, int? rests = null, string? who = null)
        {
            MatchConfig config = MatchConfig.Standard(1, 3);
            if (who != null) config.Team1 = new[] { who };
            MatchSession session = MatchFactory.Create(content, config);
            Unit me = session.Team1[0];
            session.Match.Step();
            session.World.Shop!.TryBuy(session.World, me, content.Regalia.Get("regalia.pilgrim_boots").Index);
            EconomySystem.GrantExperience(me, (Progression.TotalExperienceFor(7) + Progression.TotalExperienceFor(8)) / 2);
            foreach (int slot in new[] { 0, 1, 2, 0, 3, 4 }) me.Abilities.Learn(slot);
            session.World.Shop!.TryChoose(me, SpellCatalogue.Code(content.Spells.Advised(content.Claimants.Get(me.Archetype).Role, 0), 0));
            if (!shop) session.World.Shop!.TryChoose(me, SpellCatalogue.Code(content.Spells.Advised(content.Claimants.Get(me.Archetype).Role, 1), 1));
            for (int t = 0; t < (shop ? 400 : 95) * 30; t++) session.Match.Step();
            if (!shop) session.World.Commands.Enqueue(Command.Recall(me.Id));

            var wire = new WireContent(content);
            var snapshot = new Snapshot();
            var hud = new OwnHud(content, wire);
            for (int bought = 0; shop && bought < 5; bought++) // as it is told to, until the purse is nearly empty
            {
                snapshot.Capture(session.World, me.Team, wire);
                hud.Update(snapshot, me.Id);
                if (hud.Advice.Next >= 0) session.World.Shop!.TryBuy(session.World, me, hud.Advice.Next);
            }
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
            if (!shop && !notice && rests == null) // Q pressed while it cools
            {
                var pressed = new PlayerControls(new ClaimantKits(content, wire), me.Id, me.Team);
                pressed.Frame(wire.ArchetypeIndex(me.Archetype), me.Position, true, me.Position, Pointed.None);
                pressed.AbilityDown(0, false);
                hud.Why.Hear(pressed, hud);
                hud.Begun = pressed.Begun; // whoever makes more of two keys has only begun
            }
            Overlay(target, hud, (view, keys) =>
            {
                var window = new ShopView(view.Screen, hud, keys);
                window.Show(shop);
                window.Apply(hud);
                if (shop)
                {
                    view.Apply(hud);
                    RuntimePanels.Layout();
                    window.Point(window.Card(content.Regalia.Get("regalia.pyre_scepter").Index).Root.worldBound.center, hud);
                }
                if (rests is int on)
                {
                    view.Apply(hud);
                    RuntimePanels.Layout();
                    view.Point((on == -2 ? view.Stats.Root : on == -1 ? view.LevelRing : on == -3 ? view.Trait.Icon : view.Ability(on).Root).worldBound.center, hud);
                }
                if (!notice) return;
                var session = new ClientSession(wire, new Nowhere(), TeamId.Team1, 0);
                session.OnDisconnected(null, 0); // tried once and found nobody
                new NoticeView(view.Screen.parent).Apply(ClientNotice.Of(new ClientLink(content, session), 0));
            });
        }

        private sealed class Nowhere : IClientTransport
        {
            public void Send(byte[] data, int count, bool reliable) { }
        }

        private static void Lift(Unit unit, int levels) => EconomySystem.GrantExperience(unit, Progression.TotalExperienceFor(unit.Stats.Level + levels) - unit.Experience);

        /// <summary>
        /// A fight as a player sees it: a Medium 5v5 up to the first moment, three minutes in or later, with five living
        /// Claimants or more near one of Team 1's, two of each side at least; the units as drawn and the bars over them.
        /// Then on, for a moment, until one of the player's own hits has just landed.
        /// </summary>
        /// <param name="board">With the scoreboard up instead, once somebody has fallen; the next is felled for the picture, to have two in the kill feed.</param>
        /// <param name="shoot">Takes the picture and calls back with it, to draw the HUD over it.</param>
        public static void Fight(GameContent content, Camera camera, GreyboxMaterials materials, bool board, Action<Action<RenderTexture>> shoot)
        {
            MatchConfig config = MatchConfig.Standard(5, 9);
            MatchSession session = MatchFactory.Create(content, config);
            var driver = new BotDriver(session.World, BotMatch.Utilities(session, content, config));
            var wire = new WireContent(content);
            var looks = new UnitLooks(content, wire);
            var snapshot = new Snapshot();
            var known = new ClientMatchView(content, wire, TeamId.Team1); // all along: the minimap remembers
            var score = new ScoreHud(content, wire);
            var events = new EventsHud(content, wire);
            Unit? me = null;
            while (me == null && session.World.Tick < 20 * 60 * 30)
            {
                driver.Think();
                session.Match.Step();
                if (session.World.Tick % 15 != 0) continue;
                snapshot.Capture(session.World, TeamId.Team1, wire);
                known.Update(snapshot);
                events.Update(known);
                if (session.World.Tick < 3 * 60 * 30) continue;
                score.Update(snapshot, UnitId.None);
                if (board && score.FeedCount == 1 && session.Team2.FirstOrDefault(u => !u.IsDead) is Unit next)
                    session.World.Combat.Deal(session.Team1.FirstOrDefault(u => !u.IsDead), next, DamageType.True, 1e6f);
                me = !board ? InAFight(session) : score.FeedCount >= 2 ? session.Team1.FirstOrDefault(u => !u.IsDead) : null;
            }
            if (me == null) throw new InvalidOperationException("no such moment in a match of twenty minutes");

            var history = new SnapshotHistory();
            var interpolator = new SnapshotInterpolator();
            var scene = new UnitScene(looks);
            var effects = new EffectLooks(content, wire);
            var field = new FieldScene(effects);
            var casts = new CastScene(effects);
            var hits = new HitScene();
            var motes = new MoteScene(effects);
            Unit[] others = (me.Team == TeamId.Team1 ? session.Team1 : session.Team2).Where(u => u != me).ToArray();
            for (int t = 0, last = 600; t < last; t++)
            {
                if (!board && t % 60 == 0) Point(session, me, others);
                snapshot = history.Capture(session.World, me.Team, wire);
                known.Update(snapshot);
                interpolator.Update(history, (uint)session.World.Tick, session.World.Tick);
                scene.Update(interpolator);
                field.Update(interpolator, scene, snapshot);
                casts.Update(interpolator, scene, snapshot);
                hits.Update(interpolator, scene, snapshot, me.Id);
                motes.Update(interpolator, scene, field, casts, hits, me.Position);
                if (board) break;
                if (last == 600 && hits.PopCount > 1 && casts.Count > 1 && hits.Pop(hits.PopCount - 1).Age > 0f)
                {
                    last = t + 2;
                    Unit[] near = session.Team2.OrderBy(u => (u.Position - me.Position).LengthSquared).ToArray();
                    Lift(near[0], 3); // one ahead of the player, and with the player's own level another behind
                    Lift(me, 1);
                }
                driver.Think();
                session.Match.Step();
            }
            var hud = new OwnHud(content, wire);
            hud.Update(snapshot, me.Id);
            var map = new MiniMap(content.Map, looks);
            map.Update(known, me.Id);
            var names = new SeatNames(5) { [TeamId.Team1, 0] = "Ann", [TeamId.Team1, 2] = "Søren Æblekind", [TeamId.Team1, 3] = "Wilhelmina of 16", [TeamId.Team2, 1] = "Bo", [TeamId.Team2, 3] = "Old Margaret" };
            score.Update(snapshot, me.Id, names);
            hud.Player = names[me.Team, Array.IndexOf(me.Team == TeamId.Team1 ? session.Team1.ToArray() : session.Team2.ToArray(), me)];
            var fog = new TeamFog(content.Map, looks);
            fog.Update(snapshot);
            var returns = new ReturnsClock(content);
            returns.Update(snapshot, known);

            UnitId id = me.Id;
            TeamId team = me.Team;
            var root = new GameObject("Units");
            using (var dark = new DarkWorld(content.Map, fog))
            using (var views = new UnitViews(root.transform, materials))
            using (var ground = new FieldView(root.transform, materials))
            using (var landing = new CastGroundView(root.transform, materials, effects))
            using (var flying = new MoteView(root.transform))
            using (var structures = new StructuresView(root.transform, materials, looks))
            {
                var drawn = new UnitScene(looks); // the views follow who appeared since the last frame: everybody, in their first
                drawn.Update(interpolator);
                views.Apply(drawn, 0, hits);
                structures.Apply(known, 0, hits);
                dark.Apply(0);
                ground.Apply(field);
                landing.Apply(casts);
                flying.Apply(motes);
                PlayerCamera.Look(camera, me.Position);
                shoot(target =>
                {
                    camera.aspect = target.width / (float)target.height;
                    MiniMapView? miniMap = null;
                    Overlay(target, hud, (view, _) =>
                    {
                        var bars = new UnitBarsView(view.Screen);
                        var numbers = new HitNumbersView(view.Screen);
                        miniMap = new MiniMapView(view.Screen, content.Map, map, fog);
                        var tally = new ScoreView(view.Screen);
                        tally.Show(board);
                        tally.Apply(score);
                        new EventsView(view.Screen).Apply(events, board);
                        RuntimePanels.Layout();
                        bars.Apply(scene, camera, id, team, hud, score);
                        numbers.Apply(hits, camera);
                        var pings = new PingsHud();
                        pings.Update(snapshot, score);
                        var times = new TimersView(view.Screen, miniMap);
                        var signs = new PingsView(view.Screen, miniMap);
                        RuntimePanels.Layout();
                        miniMap.Apply(camera);
                        times.Apply(returns, camera);
                        signs.Apply(pings, camera);
                    });
                    miniMap?.Dispose(); // drawn by now
                    camera.ResetAspect();
                });
            }
            Object.DestroyImmediate(root);
        }

        /// <summary>Three of the team point something out: near by, beyond the picture's edge, and a warning.</summary>
        private static void Point(MatchSession session, Unit me, Unit[] others)
        {
            session.World.Commands.Enqueue(Command.Ping(others[0].Id, me.Position + new Vec2(-7f, 3f), PingKind.Here));
            session.World.Commands.Enqueue(Command.Ping(others[1].Id, me.Position + new Vec2(9f, 1f), PingKind.Danger));
            session.World.Commands.Enqueue(Command.Ping(others[2].Id, new Vec2(110f, 35f), PingKind.Here));
        }

        /// <summary>The King's Hound just awake, as the player who stands before its lair sees it: the strip, what is said, the map's mark.</summary>
        /// <param name="wanted">The size of the HUD the player has set.</param>
        public static void Hound(GameContent content, Camera camera, GreyboxMaterials materials, Action<Action<RenderTexture>> shoot, float wanted = 1f)
        {
            MatchSession session = MatchFactory.Create(content, MatchConfig.Standard(5, 3));
            var wire = new WireContent(content);
            var looks = new UnitLooks(content, wire);
            var known = new ClientMatchView(content, wire, TeamId.Team1);
            var events = new EventsHud(content, wire);
            var snapshot = new Snapshot();
            CampState lair = session.World.Camps.Find(c => c.Great == GreatMonster.Hound);
            Unit me = session.Team1[0];
            void Run(float seconds, int every)
            {
                for (long until = SimInfo.SecondsToTicks(seconds); session.World.Tick < until;)
                {
                    session.Match.Step();
                    if (session.World.Tick % every != 0) continue;
                    snapshot.Capture(session.World, TeamId.Team1, wire);
                    known.Update(snapshot);
                    events.Update(known);
                }
            }
            Run(content.Monsters.Hound.FirstSpawnSeconds - 1f, 30);
            for (int i = 0; i < 3; i++) session.Team1[i].Position = lair.Position + new Vec2(-5f + 3f * i, 5.5f - 0.5f * i);
            Run(content.Monsters.Hound.FirstSpawnSeconds + 1f, 1);

            var history = new SnapshotHistory();
            snapshot = history.Capture(session.World, TeamId.Team1, wire);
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
            var root = new GameObject("Units");
            using (var views = new UnitViews(root.transform, materials))
            {
                views.Apply(scene, 0, new HitScene());
                PlayerCamera.Look(camera, lair.Position + new Vec2(0f, 2.5f));
                shoot(target =>
                {
                    camera.aspect = target.width / (float)target.height;
                    MiniMapView? miniMap = null;
                    Overlay(target, hud, (view, _) =>
                    {
                        var bars = new UnitBarsView(view.Screen);
                        miniMap = new MiniMapView(view.Screen, content.Map, map, fog);
                        var tally = new ScoreView(view.Screen);
                        tally.Apply(new ScoreHud(content, wire));
                        var strip = new EventsView(view.Screen);
                        strip.Apply(events);
                        RuntimePanels.Layout();
                        new HudSize(view, miniMap, tally, strip).Apply(wanted, false);
                        RuntimePanels.Layout();
                        if (wanted != 1f) view.Point(view.Stats.Root.worldBound.center, hud);
                        bars.Apply(scene, camera, id, TeamId.Team1);
                        miniMap.Apply(camera);
                    });
                    miniMap?.Dispose();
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

        /// <summary>Whether anything as bright as text stands inside this dark label.</summary>
        private static bool HasText(RenderTexture target, VisualElement label)
        {
            Rect place = label.worldBound;
            int margin = 4; // its border is no text
            var part = new Texture2D((int)place.width - 2 * margin, (int)place.height - 2 * margin, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            part.ReadPixels(new Rect((int)place.x + margin, target.height - (int)place.yMax + margin, part.width, part.height), 0, 0);
            RenderTexture.active = previous;
            bool found = false;
            foreach (Color32 pixel in part.GetPixels32()) found |= pixel.r > 150 && pixel.g > 150 && pixel.b > 150;
            Object.DestroyImmediate(part);
            return found;
        }

        internal static void Overlay(RenderTexture target, OwnHud hud, Action<OwnHudView, InputActionMap> more)
        {
            using InputActionMap keys = ControlBindings.CreateDefault();
            UIDocument document = OwnHudView.CreateDocument(null);
            PanelSettings settings = Object.Instantiate(document.panelSettings);
            settings.targetTexture = target;
            document.panelSettings = settings;
            var view = new OwnHudView(document.rootVisualElement, keys);
            view.Apply(hud);
            more(view, keys);
            RuntimePanels.Draw(); // glyphs come into the atlas on the first
            // The first run after a change to the code can draw every box and not one letter: try on, and then say so.
            int passes = 1;
            bool text = false;
            while (!text && passes < 20)
            {
                RuntimePanels.Draw();
                passes++;
                text = HasText(target, view.Clock);
            }
            if (passes > 2) Debug.Log($"Hollow Crown: {passes} passes until the HUD's text was drawn");
            if (!text) throw new InvalidOperationException("the HUD was drawn without its text: run tools/unity.sh shot again");
            Object.DestroyImmediate(document.gameObject);
            Object.DestroyImmediate(settings);
        }
    }
}
