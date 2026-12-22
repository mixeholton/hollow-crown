using HollowCrown.Client;
using HollowCrown.Net;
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

namespace HollowCrown.Editor
{
    /// <summary>
    /// The player's panel drawn over a picture (M6 HUD b, tools/unity.sh shot): a Claimant of a local match at level 7
    /// with a piece of Regalia, hurt and shielded, two abilities cooling, points to spend, recalling.
    /// </summary>
    public static class HudShot
    {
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

            using InputActionMap keys = ControlBindings.CreateDefault();
            UIDocument document = OwnHudView.CreateDocument(null);
            PanelSettings settings = Object.Instantiate(document.panelSettings);
            settings.targetTexture = target;
            document.panelSettings = settings;
            var view = new OwnHudView(document.rootVisualElement, keys);
            view.Apply(hud);
            var window = new ShopView(view.Screen, hud.Shop, keys);
            window.Show(shop);
            window.Apply(hud);
            for (int pass = 0; pass < 2; pass++) RuntimePanels.Draw(); // glyphs come into the atlas on the first
            Object.DestroyImmediate(document.gameObject);
            Object.DestroyImmediate(settings);
        }
    }
}
