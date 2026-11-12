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
        private static bool OnFloor(TownMap map, float x, float y)
        {
            bool inside = false;
            int count = map.Floor.Length / 2;
            for (int i = 0, j = count - 1; i < count; j = i++)
            {
                float ax = map.Floor[i * 2], ay = map.Floor[i * 2 + 1];
                float bx = map.Floor[j * 2], by = map.Floor[j * 2 + 1];
                if ((ay > y) != (by > y) && x < (bx - ax) * (y - ay) / (by - ay) + ax)
                    inside = !inside;
            }
            return inside;
        }

        [Test]
        public void VillageArtLayout_SpawnsAndInteractionsRemainReachable()
        {
            foreach (var map in TownData.Maps)
            {
                Assert.IsTrue(OnFloor(map, map.SpawnX, map.SpawnY), map.Id + " spawn");
                foreach (var exit in map.Exits)
                {
                    Assert.IsTrue(OnFloor(map, exit.X + exit.W / 2, exit.Y + exit.H / 2), map.Id + " exit");
                    Assert.IsTrue(OnFloor(TownData.Map(exit.ToMap), exit.ArriveX, exit.ArriveY), map.Id + " arrival");
                }
            }
            foreach (var npc in TownData.Npcs)
                Assert.IsTrue(OnFloor(TownData.Map(npc.Map), npc.X, npc.Y), npc.Key);
            foreach (var thing in TownData.Things)
                Assert.IsTrue(OnFloor(TownData.Map(thing.Map), thing.X, thing.Y), thing.Key);
        }

        [Test]
        public void Scene_NothingStandsInsideABlockedSpot_AndEveryPieceHasArt()
        {
            foreach (var map in TownData.Maps)
            {
                var scene = map.Scene;
                Assert.IsNotNull(scene, map.Id + " scene");
                float d = TownScene.Dot;
                Assert.IsFalse(scene.Blocked(map.SpawnX / d, map.SpawnY / d), map.Id + " spawn blocked");
                foreach (var exit in map.Exits)
                {
                    Assert.IsFalse(scene.Blocked((exit.X + exit.W / 2) / d, (exit.Y + exit.H / 2) / d), map.Id + " exit blocked");
                    var to = TownData.Map(exit.ToMap);
                    Assert.IsFalse(to.Scene.Blocked(exit.ArriveX / d, exit.ArriveY / d), map.Id + " arrival blocked");
                    Assert.IsFalse(exit.Contains(exit.ArriveX, exit.ArriveY) && exit.ToMap == map.Id, map.Id + " arrival on its own exit");
                }
                // NPC는 접수대 뒤처럼 막힌 자리에 서도 된다 (사람이 못 가는 곳에 서 있는 게 자연스럽다)
                foreach (var thing in TownData.Things.Where(t => t.Map == map.Id))
                    Assert.IsFalse(scene.Blocked(thing.X / d, thing.Y / d), thing.Key + " blocked");
                foreach (var prop in scene.Props)
                    Assert.IsTrue(prop.X - prop.W / 2 < map.Width / d && prop.X + prop.W / 2 > 0 && prop.Y < map.Height / d, map.Id + " off-map " + prop.Key);
#if UNITY_EDITOR
                // 그림 파일이 있는지는 유니티 안에서만 (Tools/CoreTests는 UnityEngine 없이 돈다)
                foreach (var prop in scene.Props)
                    Assert.IsNotNull(UnityEngine.Resources.Load<UnityEngine.Sprite>("Art/Town/" + prop.Key), map.Id + " art " + prop.Key);
                foreach (var tile in scene.Grounds.Select(g => g.Tile).Append(scene.BaseTile).Distinct())
                    Assert.IsNotNull(UnityEngine.Resources.Load<UnityEngine.Sprite>("Art/Town/" + tile), map.Id + " tile " + tile);
#endif
            }
        }

        /// <summary>다음 노드 키가 가리키는 노드들: 보통 키 하나, 갈림길 "?조건|참|거짓"이면 둘, 파티 이름 칸 "!askname"이면 없음.</summary>
        private static string[] Targets(string next)
        {
            if (next == null || next == "!askname")
                return new string[0];
            if (next.StartsWith("?"))
            {
                var parts = next.Split('|');
                Assert.AreEqual(3, parts.Length, "route " + next);
                return new[] { parts[1], parts[2] };
            }
            return new[] { next };
        }

        /// <summary>이 노드에서 (갈림길 · 다음 · 선택지를 따라) 닿는 노드 전부.</summary>
        private static System.Collections.Generic.List<DialogueNode> Reachable(string start)
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            var list = new System.Collections.Generic.List<DialogueNode>();
            var queue = new System.Collections.Generic.Queue<string>(Targets(start));
            while (queue.Count > 0)
            {
                string id = queue.Dequeue();
                if (!seen.Add(id)) continue;
                var node = TownScript.Get(id);
                if (node == null) continue;
                list.Add(node);
                foreach (var t in Targets(node.Next)) queue.Enqueue(t);
                foreach (var c in node.Choices) foreach (var t in Targets(c.Next)) queue.Enqueue(t);
            }
            return list;
        }

        [Test]
        public void Script_EveryNextAndChoiceResolves_AndNoEmptyNodes()
        {
            foreach (var node in TownScript.All)
            {
                // 줄 없는 노드는 갈림길만 (프롤로그 · 의뢰 안내가 쓴다)
                Assert.IsTrue(node.Lines.Count > 0 || (node.Next != null && node.Next.StartsWith("?")), node.Id + " has no lines");
                foreach (var t in Targets(node.Next))
                    Assert.IsNotNull(TownScript.Get(t), node.Id + " -> " + t);
                foreach (var c in node.Choices)
                {
                    foreach (var t in Targets(c.Next))
                        Assert.IsNotNull(TownScript.Get(t), node.Id + " choice -> " + t);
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
                // 받기 · 보고는 그 노드에서 닿는 어딘가에 (프롤로그의 접수원 의뢰는 게시판 장면 끝 · 귀환 장면 끝에서)
                var offer = Reachable(q.OfferNode);
                Assert.IsTrue(offer.Any(n => n.Choices.Any(c => (c.Effect ?? "").Contains("accept:" + q.Id)) || (n.Effect ?? "").Contains("accept:" + q.Id)), q.Id + " offer has no accept");
                Assert.IsTrue(Reachable(q.ReportNode).Any(n => (n.Effect ?? "").Split('|').Contains("report:" + q.Id)), q.Id + " report effect");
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
            // 첫 정찰은 접수원 의뢰(clerk-0, 게시판의 보른 쪽지)가 먼저다. 보른은 그 뒤
            Assert.IsNull(TownProgress.CurrentQuest(p, "born"));
            Assert.AreEqual("clerk-0.offer", TownScript.StartFor(TownData.Npc("clerk"), p, Job.Warrior));
            TownProgress.Set(p, "q:clerk-0:done");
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
        public void PlainWalls_KeepTheOuterBarrierAndGatePassage()
        {
            foreach (var scene in new[] { TownScenes.Plaza, TownScenes.Field })
            {
                var walls = scene.Props.Where(p => p.Key == "prop_wall_plain").ToArray();
                Assert.AreEqual(2, walls.Length);
                float y = walls[0].Y + 44;
                foreach (float x in new[] { 8f, 300f, 520f, 760f, 1000f, 1272f })
                    Assert.IsTrue(walls.Any(w => w.Blocks(x, y)), "Wall gap at " + x);
                foreach (float x in new[] { 540f, 640f, 740f })
                    Assert.IsFalse(walls.Any(w => w.Blocks(x, y)), "Gate blocked at " + x);
            }
        }

        [Test]
        public void SparQuests_BuildWaves_AndStayOutOfTheBoard()
        {
            Assert.AreEqual(3, QuestCatalog.Spars.Count);
            foreach (var s in QuestCatalog.Spars)
            {
                Assert.AreEqual(QuestKind.Spar, s.Kind);
                Assert.AreEqual(1, s.Waves().Count, s.Id);
                Assert.AreSame(s, QuestCatalog.Get(s.Id));
                Assert.IsFalse(QuestCatalog.All.Contains(s), s.Id);
            }
        }

        [Test]
        public void Eggs_EveryOneLeavesAFlag_AndEightUnlockOlgasStory()
        {
            var eggs = TownData.Things.Where(t => t.Kind == TownThingKind.Egg).ToList();
            Assert.AreEqual(12, eggs.Count);
            var p = PlayerProfile.CreateNew();
            Assert.AreEqual(0, TownProgress.EggsFound(p));
            foreach (var egg in eggs)
            {
                var node = TownScript.Get(egg.Node);
                Assert.IsNotNull(node, egg.Key);
                Assert.IsTrue((node.Effect ?? "").Split('|').Contains("flag:egg:" + egg.Key), egg.Key + " leaves no egg flag: " + node.Effect);
                var (hero, place) = TownScript.EggLines(egg, Job.Mage);
                Assert.IsFalse(string.IsNullOrEmpty(hero), egg.Key + " hero line");
                Assert.IsFalse(string.IsNullOrEmpty(place), egg.Key + " place line");
            }
            var olga = TownData.Npc("olga");
            TownProgress.Set(p, "intro");
            foreach (var egg in eggs.Take(TownProgress.EggStoryNeed))
                TownProgress.Set(p, "egg:" + egg.Key);
            Assert.AreEqual(TownProgress.EggStoryNeed, TownProgress.EggsFound(p));
            Assert.IsTrue(TownProgress.StoryUnlocked(p));
            TownProgress.Set(p, "seen:egg:cane:olga"); // 지팡이를 본 반응은 따로 있다
            Assert.IsNull(TownScript.PendingReaction(olga, p), "the story waits for the eggs:story flag the client sets");
            TownProgress.Set(p, "eggs:story");
            Assert.AreEqual("olga.if.eggs:story", TownScript.PendingReaction(olga, p));
            Assert.AreEqual("~", TownProgress.Marker(p, olga, Job.Warrior), "a pending reaction gets its own mark, not the quest one");
            Assert.AreEqual("olga.if.eggs:story", TownScript.StartFor(olga, p, Job.Warrior));
            TownProgress.Set(p, "seen:eggs:story:olga");
            Assert.IsNull(TownScript.PendingReaction(olga, p));
            Assert.AreEqual("…", TownProgress.Marker(p, olga, Job.Warrior));
        }

        [Test]
        public void TimeOfDay_TurnsWithWinsAndRests_StartingAtDay()
        {
            var p = PlayerProfile.CreateNew();
            Assert.AreEqual(TimeOfDay.Day, TownProgress.TimeOfDay(p));
            p.BattlesWon = 1;
            Assert.AreEqual(TimeOfDay.Evening, TownProgress.TimeOfDay(p));
            p.RestCount = 1;
            Assert.AreEqual(TimeOfDay.Night, TownProgress.TimeOfDay(p));
            p.RestCount = 2;
            Assert.AreEqual(TimeOfDay.Day, TownProgress.TimeOfDay(p));
            Assert.IsTrue(TownScenes.Inn.Indoor);
            Assert.IsFalse(TownScenes.Plaza.Indoor);
            Assert.IsTrue(TownData.Npc("innkeeper").Actions.Any(a => a.Kind == TownActionKind.Rest));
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
