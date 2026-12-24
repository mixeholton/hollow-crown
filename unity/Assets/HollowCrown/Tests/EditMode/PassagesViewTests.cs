using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    public class PassagesViewTests
    {
        [Test]
        public void Both_ends_stand_open_until_the_keeper_has_fallen()
        {
            GameContent content = ContentSource.Load();
            MatchNews news = new ClientMatchView(content, new WireContent(content), TeamId.Team1).News;
            var root = new GameObject("Root");
            using (var view = new PassagesView(root.transform, GreyboxMaterials.CreateDefault(), content.Map))
            {
                Assert.That(view.Ends.Count, Is.EqualTo(8));
                view.Apply(news);
                Assert.That(view.Ends.All(e => e.Open.activeSelf && !e.Shut.activeSelf), Is.True);
                Passage first = content.Map.Passages[0];
                Assert.That(view.Ends[0].Open.transform.localPosition, Is.EqualTo(MapSpace.ToWorld(first.Door)));
                Assert.That(view.Ends[1].Shut.transform.localPosition, Is.EqualTo(MapSpace.ToWorld(first.Exit)));

                news.SetBulwark(content.Map.KeeperOf(first), false);
                view.Apply(news);
                foreach (PassagesView.End end in view.Ends)
                    Assert.That((end.Open.activeSelf, end.Shut.activeSelf), Is.EqualTo((end.Passage != first, end.Passage == first)));
                Assert.That(() => view.Apply(news), Is.Not.AllocatingGCMemory());
            }
            Assert.That(root.transform.childCount, Is.Zero);
            Object.DestroyImmediate(root);
        }
    }
}
