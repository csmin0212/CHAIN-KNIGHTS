using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Text;

namespace ChainKnights.Core.Profile
{
    /// <summary>뽑기 결과 한 장.</summary>
    public sealed class SupplyResult
    {
        public int CardId { get; }
        public bool IsNew { get; }
        /// <summary>이미 가진 카드라 명성으로 바뀐 양 (새 카드면 0).</summary>
        public int Renown { get; }

        public SupplyResult(int cardId, bool isNew, int renown)
        {
            CardId = cardId;
            IsNew = isNew;
            Renown = renown;
        }
    }

    /// <summary>
    /// 길드 보급 (카드 뽑기). 뽑기 출처 카드만 나온다 (모두 ★3 이상).
    /// 확률은 초안: ★5 3%, ★4 12%, ★3 85%. 10회는 ★4 이상 1장 확정.
    /// 이미 가진 카드는 장수만 늘고 명성으로 바뀐다 (원작처럼 중복은 명성).
    /// </summary>
    public static class GuildSupply
    {
        public const int TokensPerPull = 1;
        public const int TenPull = 10;
        public const double FiveStarRate = 0.03;
        public const double FourStarRate = 0.12;

        public static IReadOnlyList<CardDefinition> Pool => CardCatalog.All.Where(c => c.Source == CardSource.Gacha).ToList();

        /// <summary>중복일 때 받는 명성. 높은 성일수록 많다.</summary>
        public static int RenownFor(int rarity) => rarity >= 5 ? 100 : rarity >= 4 ? 30 : 10;

        /// <summary>
        /// count장을 뽑아 프로필에 넣는다. 증표가 모자라면 아무것도 바꾸지 않고 null.
        /// </summary>
        public static List<SupplyResult> Pull(PlayerProfile profile, int count, IBattleRandom random)
        {
            if (count < 1 || profile.Tokens < count * TokensPerPull)
                return null;
            profile.Tokens -= count * TokensPerPull;

            var pool = Pool;
            var rarities = Enumerable.Range(0, count).Select(_ => RollRarity(random)).ToList();
            if (count >= TenPull && rarities.All(r => r < 4))
                rarities[random.Next(count)] = 4;

            var results = new List<SupplyResult>();
            foreach (int rarity in rarities)
            {
                var candidates = pool.Where(c => c.Rarity == rarity).ToList();
                var card = candidates[random.Next(candidates.Count)];
                var owned = profile.Find(card.Id);
                if (owned == null)
                {
                    profile.Cards.Add(new OwnedCard { CardId = card.Id, Level = 1 });
                    results.Add(new SupplyResult(card.Id, true, 0));
                }
                else
                {
                    owned.Copies++;
                    int renown = RenownFor(card.Rarity);
                    profile.Renown += renown;
                    results.Add(new SupplyResult(card.Id, false, renown));
                }
            }
            return results;
        }

        private static int RollRarity(IBattleRandom random)
        {
            double roll = random.NextDouble();
            return roll < FiveStarRate ? 5 : roll < FiveStarRate + FourStarRate ? 4 : 3;
        }
    }

    /// <summary>
    /// 카드 강화: 강화 재료와 골드를 써서 레벨을 1씩 올린다. 레벨이 오르면 수치만 오른다.
    /// 비용은 초안: 재료 = ⌈성 × (지금 레벨 + 1) / 12⌉, 골드 = 150 × 지금 레벨.
    /// </summary>
    public static class CardUpgrade
    {
        public static int MaterialCost(CardDefinition card, int level) => (int)Math.Ceiling(card.Rarity * (level + 1) / 12.0);

        public static int GoldCost(int level) => 150 * level;

        /// <summary>이 카드를 지금 한 번 강화할 수 있으면 null, 아니면 이유.</summary>
        public static string CanUpgrade(PlayerProfile profile, int cardId)
        {
            var owned = profile.Find(cardId);
            if (owned == null)
                return L.T("upgrade.notOwned");
            var card = CardCatalog.Get(cardId);
            if (owned.Level >= card.MaxLevel)
                return L.T("upgrade.max");
            if (profile.Materials < MaterialCost(card, owned.Level))
                return L.T("upgrade.needMat");
            if (profile.Gold < GoldCost(owned.Level))
                return L.T("upgrade.needGold");
            return null;
        }

        /// <summary>최대 times번 강화한다. 실제로 오른 레벨 수를 돌려준다 (중간에 재료가 떨어지면 거기서 멈춘다).</summary>
        public static int Upgrade(PlayerProfile profile, int cardId, int times = 1)
        {
            int done = 0;
            while (done < times && CanUpgrade(profile, cardId) == null)
            {
                var owned = profile.Find(cardId);
                var card = CardCatalog.Get(cardId);
                profile.Materials -= MaterialCost(card, owned.Level);
                profile.Gold -= GoldCost(owned.Level);
                owned.Level++;
                done++;
            }
            return done;
        }
    }
}
