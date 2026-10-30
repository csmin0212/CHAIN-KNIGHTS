using System.Linq;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Profile;
using ChainKnights.Core.Town;
using NUnit.Framework;

namespace ChainKnights.Tests
{
    public class TownTests
    {
        [Test]
        public void Script_EveryNextAndChoiceResolves_AndNoEmptyNodes()
        {
            foreach (var node in TownScript.All)
            {
                Assert.IsTrue(node.Lines.Count > 0, node.Id + " has no lines");
                if (node.Next != null)
                    Assert.IsNotNull(TownScript.Get(node.Next), node.Id + " -> " + node.Next);
                foreach (var c in node.Choices)
                {
                    Assert.IsNotNull(TownScript.Get(c.Next), node.Id + " choice -> " + c.Next);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(c.Text), node.Id + " empty choice");
                }
                foreach (var l in node.Lines)
                    Assert.IsFalse(string.IsNullOrWhiteSpace(l.Text), node.Id + " empty line");
            }
        }

        [Test]
        public void Data_MapsNpcsQuestsAndThingsAgree()
        {
            foreach (var npc in TownData.Npcs)
            {
                Assert.IsNotNull(TownData.Map(npc.Map), npc.Key + " map");
                Assert.IsNotNull(TownScript.Get(npc.Key + ".talk"), npc.Key + ".talk");
                foreach (var a in npc.Actions.Where(a => a.Kind == TownActionKind.Hero || a.Kind == TownActionKind.Trade))
                    Assert.IsNotNull(TownScript.Get(npc.Key + "." + a.Key), npc.Key + "." + a.Key);
            }
            foreach (var q in TownData.Quests)
            {
                Assert.IsNotNull(TownData.Npc(q.Npc), q.Id + " npc");
                Assert.IsNotNull(QuestCatalog.Get(q.QuestId), q.Id + " quest " + q.QuestId);
                if (q.After != null)
                    Assert.IsNotNull(TownData.Quest(q.After), q.Id + " after");
                foreach (var n in new[] { q.OfferNode, q.WaitNode, q.ReportNode })
                    Assert.IsNotNull(TownScript.Get(n), n);
                Assert.IsTrue(TownScript.Get(q.OfferNode).Choices.Any(c => c.Effect == "accept:" + q.Id), q.Id + " offer has no accept");
                Assert.AreEqual("report:" + q.Id, TownScript.Get(q.ReportNode).Effect, q.Id + " report effect");
            }
            foreach (var t in TownData.Things)
            {
                Assert.IsNotNull(TownData.Map(t.Map), t.Key + " map");
                if (t.Node != null) Assert.IsNotNull(TownScript.Get(t.Node), t.Key + " node");
                if (t.CardId != 0) Assert.IsTrue(CardCatalog.TryGet(t.CardId, out _), t.Key + " card");
            }
            foreach (var m in TownData.Maps)
                foreach (var e in m.Exits)
                    Assert.IsNotNull(TownData.Map(e.ToMap), m.Id + " exit -> " + e.ToMap);
            Assert.AreEqual(TownData.Things.Count, TownData.Things.Select(t => t.Key).Distinct().Count());
            Assert.AreEqual(TownData.Npcs.Count, TownData.Npcs.Select(n => n.Key).Distinct().Count());
        }

        [Test]
        public void Progress_BornChainWalksOfferWaitReportThenNext()
        {
            var p = PlayerProfile.CreateNew();
            var born = TownData.Npc("born");
            var q1 = TownData.Quest("born-1");
            Assert.AreSame(q1, TownProgress.CurrentQuest(p, "born"));
            Assert.AreEqual("born-1.offer", TownScript.StartFor(born, p, Job.Warrior));
            Assert.AreEqual("!", TownProgress.Marker(p, born, Job.Mage));

            TownProgress.Set(p, "q:born-1:accepted");
            Assert.AreEqual("born-1.wait", TownScript.StartFor(born, p, Job.Warrior));
            Assert.AreEqual("?", TownProgress.Marker(p, born, Job.Warrior));
            Assert.AreEqual("…", TownProgress.Marker(p, born, Job.Mage));

            p.ApplyReward(QuestCatalog.Get(q1.QuestId));
            Assert.AreEqual("born-1.report", TownScript.StartFor(born, p, Job.Warrior));
            Assert.AreEqual("!", TownProgress.Marker(p, born, Job.Mage));

            TownProgress.Set(p, "q:born-1:done");
            Assert.AreEqual("born-2.offer", TownScript.StartFor(born, p, Job.Warrior));
            Assert.IsNull(TownProgress.CurrentQuest(p, "ines"), "ines waits for born-2");

            TownProgress.Set(p, "q:born-2:accepted");
            TownProgress.Set(p, "q:born-2:done");
            Assert.AreEqual("born.after", TownScript.StartFor(born, p, Job.Warrior));
            Assert.AreEqual("ines-1.offer", TownScript.StartFor(TownData.Npc("ines"), p, Job.Warrior));
        }

        [Test]
        public void SparQuests_BuildWaves_AndStayOutOfTheBoard()
        {
            Assert.AreEqual(2, QuestCatalog.Spars.Count);
            foreach (var s in QuestCatalog.Spars)
            {
                Assert.AreEqual(QuestKind.Spar, s.Kind);
                Assert.AreEqual(1, s.Waves().Count, s.Id);
                Assert.AreSame(s, QuestCatalog.Get(s.Id));
                Assert.IsFalse(QuestCatalog.All.Contains(s), s.Id);
            }
        }

        [Test]
        public void HeroLines_OverrideOnlyForTheirJob()
        {
            var node = TownScript.Get("born-1.offer");
            var heroLine = node.Lines.First(l => l.Speaker == "hero");
            Assert.AreNotEqual(heroLine.For(Job.Warrior), heroLine.For(Job.Mage));
            Assert.AreEqual(heroLine.Text, heroLine.For(Job.None));
            Assert.IsTrue(node.Choices.Any(c => c.Only == Job.Warrior));
            Assert.IsTrue(node.Choices.Where(c => c.Only == null).Count() >= 2);
        }
    }
}
