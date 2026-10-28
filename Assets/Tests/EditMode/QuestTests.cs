using System.Linq;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Profile;
using NUnit.Framework;

namespace ChainKnights.Tests
{
    public class QuestTests
    {
        [Test]
        public void Catalog_HasThreeRegionsOfThreeQuests_AndEveryQuestBuildsWaves()
        {
            Assert.AreEqual(3, QuestCatalog.Regions.Count);
            foreach (var region in QuestCatalog.Regions)
            {
                Assert.AreEqual(3, region.Quests.Count, region.Name);
                Assert.IsTrue(region.Quests[2].IsBoss, region.Name);
            }
            foreach (var quest in QuestCatalog.All)
            {
                var waves = quest.Waves();
                Assert.IsTrue(waves.Count >= 1, quest.Id);
                Assert.IsTrue(waves.All(w => w.Count >= 1), quest.Id);
                Assert.IsNotNull(quest.Reward, quest.Id);
                if (quest.Requires != null)
                    Assert.IsNotNull(QuestCatalog.Get(quest.Requires), quest.Id + " requires " + quest.Requires);
            }
            Assert.AreEqual(QuestCatalog.All.Count, QuestCatalog.All.Select(q => q.Id).Distinct().Count());
        }

        [Test]
        public void Unlocking_FollowsTheChain()
        {
            var cleared = new System.Collections.Generic.List<string>();
            Assert.AreEqual("start-1", QuestCatalog.NextNormal(cleared).Id);
            Assert.IsFalse(QuestCatalog.IsUnlocked(QuestCatalog.Get("start-2"), cleared));
            cleared.Add("start-1");
            Assert.AreEqual("start-2", QuestCatalog.NextNormal(cleared).Id);
            cleared.Add("start-2");
            cleared.Add("start-3");
            Assert.AreEqual("coast-1", QuestCatalog.NextNormal(cleared).Id);
            Assert.IsTrue(QuestCatalog.IsUnlocked(QuestCatalog.Get("raid-medium"), cleared));
            Assert.IsFalse(QuestCatalog.IsUnlocked(QuestCatalog.Get("raid-hard"), cleared));
        }

        [Test]
        public void Reward_GivesBossCardOnce_ThenRenown()
        {
            var profile = PlayerProfile.CreateNew();
            var boss = QuestCatalog.Get("start-3");
            Assert.IsFalse(profile.Owns(boss.Reward.DropCardId));
            int gold = profile.Gold;
            var lines = profile.ApplyReward(boss);
            Assert.IsTrue(profile.Owns(boss.Reward.DropCardId));
            Assert.AreEqual(gold + boss.Reward.Gold, profile.Gold);
            Assert.IsTrue(profile.HasCleared(boss.Id));
            Assert.IsTrue(lines.Any(l => l.amount == "카드 획득"));

            int renown = profile.Renown;
            profile.ApplyReward(boss);
            Assert.AreEqual(1, profile.Find(boss.Reward.DropCardId).Copies, "second clear must not drop the card again");
            Assert.AreEqual(renown + boss.Reward.Renown / 2, profile.Renown, "repeat clears give half renown");
        }

        [Test]
        public void ArthurStats_GrowWithDeckRarityAndLevel()
        {
            var starter = StarterDecks.For(Job.Warrior, maxLevel: true);
            int hp = ArthurStats.MaxHp(Job.Warrior, starter);
            Assert.IsTrue(hp >= 5000 && hp <= 8000, "starter warrior HP should be around 6000: " + hp);
            Assert.IsTrue(ArthurStats.MaxHp(Job.Guardian, starter) > hp, "guardian is sturdier");
            var weak = starter.Select(d => new DeckCard(d.CardId, 1)).ToList();
            Assert.IsTrue(ArthurStats.MaxHp(Job.Warrior, weak) < hp, "level 1 cards give less HP");
            Assert.AreEqual(6, QuestCatalog.Dungeons.Count);
            Assert.IsTrue(QuestCatalog.Dungeons.Count(d => d.Requires == null) == 2, "two beginner dungeons open at start");
        }

        [Test]
        public void Records_TrackWinsChainsAndFastestClears()
        {
            var profile = PlayerProfile.CreateNew();
            var news = profile.RecordBattle("start-1", true, 5, 3, 10000);
            Assert.AreEqual(1, profile.BattlesWon);
            Assert.AreEqual(3, profile.BestChain);
            Assert.AreEqual(5, profile.FastestFor("start-1"));
            Assert.IsTrue(news.Any(n => n.name == "최대 체인"));
            news = profile.RecordBattle("start-1", true, 3, 2, 5000);
            Assert.AreEqual(3, profile.FastestFor("start-1"));
            Assert.IsTrue(news.Any(n => n.name == "최단 턴"));
            Assert.AreEqual(3, profile.BestChain, "a lower chain is not a record");
            profile.RecordBattle("start-1", false, 9, 0, 100);
            Assert.AreEqual(1, profile.BattlesLost);
            Assert.AreEqual(15100, profile.TotalDamage);
        }

        [Test]
        public void ChainBuild_FocusesOnOneElement()
        {
            var profile = PlayerProfile.CreateNew();
            var (deck, focus) = DeckRules.AutoBuildForChain(profile, Job.Warrior);
            Assert.AreEqual(BattleRules.DeckSize, deck.Count);
            int focused = deck.Count(id => CardCatalog.Get(id).Element == focus);
            int plain = DeckRules.AutoBuild(profile, Job.Warrior).Count(id => CardCatalog.Get(id).Element == focus);
            Assert.IsTrue(focused >= plain, "chain build should hold at least as many focus-element cards");
            Assert.IsNull(DeckRules.Validate(profile, new JobDeck { Job = Job.Warrior, CardIds = deck }));
        }

        [Test]
        public void Waves_ContinueAfterTheFirstGroupFalls()
        {
            var jobs = new[] { Job.Warrior, Job.Guardian, Job.Mage, Job.Priest };
            var waves = QuestCatalog.Get("start-1").Waves();
            var session = new BattleSession(new BattleSetup
            {
                Arthurs = jobs.Select(job => new ArthurSetup { Name = job.ToString(), Job = job, MaxHp = 6000, Deck = StarterDecks.For(job, maxLevel: true) }).ToList(),
                Enemies = waves[0],
                NextWaves = waves.Skip(1).ToList(),
                Random = new SeededBattleRandom(7),
            });
            Assert.AreEqual(2, session.WaveCount);
            bool sawWave = false;
            for (int turn = 0; turn < 30 && session.Outcome == BattleOutcome.Ongoing; turn++)
            {
                session.StartTurn();
                for (int i = 0; i < 4; i++)
                    session.Submit(i, BattleAI.ChoosePlays(session, i));
                var events = session.ResolveTurn();
                if (events.Any(e => e.Type == BattleEventType.WaveCleared))
                {
                    sawWave = true;
                    Assert.AreEqual(2, session.Wave);
                    Assert.IsTrue(session.Enemies.All(e => e.IsAlive), "new wave must be fresh");
                }
            }
            Assert.IsTrue(sawWave, "second wave should have appeared");
            Assert.AreEqual(BattleOutcome.Victory, session.Outcome);
        }
    }
}
