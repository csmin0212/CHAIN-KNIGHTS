using System.Linq;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Profile;
using NUnit.Framework;

namespace ChainKnights.Tests
{
    public class ProfileTests
    {
        [Test]
        public void NewProfileOwnsStartersAndHasValidDecks()
        {
            var profile = PlayerProfile.CreateNew();

            Assert.That(profile.Cards.Select(c => c.CardId), Is.EquivalentTo(CardCatalog.StarterCards.Select(c => c.Id)));
            Assert.That(DeckRules.ValidateAll(profile), Is.Null);
            foreach (var job in PlayerProfile.Jobs)
                Assert.That(profile.DeckFor(job).CardIds.Count, Is.EqualTo(BattleRules.DeckSize));
        }

        [Test]
        public void BattleDeckCarriesOwnedLevels()
        {
            var profile = PlayerProfile.CreateNew();
            var deck = profile.BattleDeck(Job.Warrior);

            Assert.That(deck, Has.Count.EqualTo(BattleRules.DeckSize));
            foreach (var card in deck)
                Assert.That(card.Level, Is.EqualTo(profile.Find(card.CardId).Level));
        }

        [Test]
        public void ValidateRejectsShortDeckAndUnownedCards()
        {
            var profile = PlayerProfile.CreateNew();
            var deck = profile.DeckFor(Job.Priest);
            deck.CardIds.RemoveAt(0);
            Assert.That(DeckRules.Validate(profile, deck), Does.Contain("9장"));

            int unowned = CardCatalog.All.First(c => !profile.Owns(c.Id)).Id;
            deck.CardIds.Add(unowned);
            Assert.That(DeckRules.Validate(profile, deck), Does.Contain("가지지 않은"));
        }

        [Test]
        public void CanAddRefusesDuplicatesAndFullDecks()
        {
            var profile = PlayerProfile.CreateNew();
            var deck = profile.DeckFor(Job.Warrior);
            int inDeck = deck.CardIds[0];
            Assert.That(DeckRules.CanAdd(profile, deck, inDeck), Is.Not.Null);

            int spare = profile.Cards.Select(c => c.CardId).First(id => !deck.CardIds.Contains(id));
            Assert.That(DeckRules.CanAdd(profile, deck, spare), Does.Contain("10장"));

            deck.CardIds.RemoveAt(0);
            Assert.That(DeckRules.CanAdd(profile, deck, spare), Is.Null);
        }

        [Test]
        public void AutoBuildMakesAValidDeckLedByTheJobsOwnCards()
        {
            var profile = PlayerProfile.CreateNew();
            foreach (var job in PlayerProfile.Jobs)
            {
                var deck = profile.DeckFor(job);
                deck.CardIds = DeckRules.AutoBuild(profile, job);
                Assert.That(DeckRules.Validate(profile, deck), Is.Null, job.ToString());
                Assert.That(CardCatalog.Get(deck.CardIds[0]).Job, Is.EqualTo(job));
            }
        }

        [Test]
        public void RepairDropsUnknownAndUnownedCards()
        {
            var profile = PlayerProfile.CreateNew();
            profile.Cards.Add(new OwnedCard { CardId = 99999 });
            int unowned = CardCatalog.All.First(c => !profile.Owns(c.Id)).Id;
            profile.DeckFor(Job.Mage).CardIds.Add(unowned);
            profile.Decks.RemoveAll(d => d.Job == Job.Guardian);

            profile.Repair();

            Assert.That(profile.Owns(99999), Is.False);
            Assert.That(profile.DeckFor(Job.Mage).CardIds, Has.No.Member(unowned));
            Assert.That(profile.Decks.Select(d => d.Job), Is.EquivalentTo(PlayerProfile.Jobs));
        }
    }
}
