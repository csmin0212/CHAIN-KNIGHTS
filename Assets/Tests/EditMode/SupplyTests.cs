using System.Linq;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Profile;
using NUnit.Framework;

namespace ChainKnights.Tests
{
    public class SupplyTests
    {
        [Test]
        public void PoolIsOnlyGachaCardsOfThreeStarsOrMore()
        {
            Assert.That(GuildSupply.Pool, Is.Not.Empty);
            Assert.That(GuildSupply.Pool.All(c => c.Source == CardSource.Gacha && c.Rarity >= 3), Is.True);
            Assert.That(GuildSupply.Pool.Select(c => c.Rarity).Distinct(), Is.EquivalentTo(new[] { 3, 4, 5 }));
        }

        [Test]
        public void TenPullSpendsTokensAndGuaranteesAFourStar()
        {
            for (int seed = 1; seed <= 30; seed++)
            {
                var profile = PlayerProfile.CreateNew();
                profile.Tokens = 10;
                var results = GuildSupply.Pull(profile, 10, new SeededBattleRandom(seed));

                Assert.That(results, Has.Count.EqualTo(10));
                Assert.That(profile.Tokens, Is.Zero);
                Assert.That(results.Any(r => CardCatalog.Get(r.CardId).Rarity >= 4), Is.True, $"seed {seed}");
                foreach (var r in results)
                    Assert.That(profile.Owns(r.CardId), Is.True);
            }
        }

        [Test]
        public void DuplicatesBecomeRenownAndCopies()
        {
            var profile = PlayerProfile.CreateNew();
            profile.Tokens = 200;
            var results = GuildSupply.Pull(profile, 200, new SeededBattleRandom(7));

            var duplicates = results.Where(r => !r.IsNew).ToList();
            Assert.That(duplicates, Is.Not.Empty);
            Assert.That(profile.Renown, Is.EqualTo(duplicates.Sum(r => r.Renown)));
            var first = duplicates[0].CardId;
            Assert.That(profile.Find(first).Copies, Is.EqualTo(results.Count(r => r.CardId == first)));
            Assert.That(profile.Cards.Select(c => c.CardId).Distinct().Count(), Is.EqualTo(profile.Cards.Count));
        }

        [Test]
        public void PullFailsWithoutEnoughTokens()
        {
            var profile = PlayerProfile.CreateNew();
            profile.Tokens = 3;
            int cards = profile.Cards.Count;

            Assert.That(GuildSupply.Pull(profile, 10, new SeededBattleRandom(1)), Is.Null);
            Assert.That(profile.Tokens, Is.EqualTo(3));
            Assert.That(profile.Cards.Count, Is.EqualTo(cards));
        }

        [Test]
        public void UpgradeSpendsMaterialsAndGoldAndStopsAtMaxLevel()
        {
            var profile = PlayerProfile.CreateNew();
            var card = GuildSupply.Pool.First(c => c.Rarity == 4);
            profile.Cards.Add(new OwnedCard { CardId = card.Id, Level = 8 });
            profile.Materials = 100;
            profile.Gold = 100000;

            Assert.That(CardUpgrade.MaterialCost(card, 8), Is.EqualTo(3));
            Assert.That(CardUpgrade.GoldCost(8), Is.EqualTo(1200));
            Assert.That(CardUpgrade.Upgrade(profile, card.Id), Is.EqualTo(1));
            Assert.That(profile.Find(card.Id).Level, Is.EqualTo(9));
            Assert.That(profile.Materials, Is.EqualTo(97));
            Assert.That(profile.Gold, Is.EqualTo(100000 - 1200));

            profile.Materials = 100000;
            profile.Gold = 100000000;
            CardUpgrade.Upgrade(profile, card.Id, 1000);
            Assert.That(profile.Find(card.Id).Level, Is.EqualTo(card.MaxLevel));
            Assert.That(CardUpgrade.CanUpgrade(profile, card.Id), Does.Contain("최대"));
        }

        [Test]
        public void UpgradeStopsWhenMaterialsRunOut()
        {
            var profile = PlayerProfile.CreateNew();
            var card = GuildSupply.Pool.First(c => c.Rarity == 3);
            profile.Cards.Add(new OwnedCard { CardId = card.Id, Level = 1 });
            profile.Materials = 1;
            profile.Gold = 100000;

            Assert.That(CardUpgrade.Upgrade(profile, card.Id, 5), Is.EqualTo(1));
            Assert.That(CardUpgrade.CanUpgrade(profile, card.Id), Does.Contain("재료"));
        }
    }
}
