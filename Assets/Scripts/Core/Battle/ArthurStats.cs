using System.Collections.Generic;
using System.Linq;
using ChainKnights.Core.Cards;

namespace ChainKnights.Core.Battle
{
    /// <summary>
    /// 아서의 최대 HP와 방어 = 직업 기본치 + 덱 10장의 보너스 (기획서 3장).
    /// 보너스는 카드의 성과 레벨로 정한다: 높은 성·높은 레벨 카드가 많을수록 단단해진다.
    /// 스타터 덱(★1~2 최대 레벨) 기준 약 6,000 HP가 나오도록 맞췄다.
    /// </summary>
    public static class ArthurStats
    {
        public static int BaseHp(Job job)
        {
            switch (job)
            {
                case Job.Guardian: return 5600;
                case Job.Warrior: return 4700;
                case Job.Priest: return 4300;
                default: return 4000;
            }
        }

        public static int BaseDefense(Job job) => job == Job.Guardian ? 140 : job == Job.Warrior ? 100 : 80;

        /// <summary>카드 한 장의 HP 보너스. ★1 Lv10 = 60, ★5 Lv50 = 500.</summary>
        public static int HpBonus(CardDefinition card, int level) => card.Rarity * 50 + level * 5;

        public static int MaxHp(Job job, IEnumerable<DeckCard> deck)
        {
            return BaseHp(job) + deck.Sum(d => HpBonus(CardCatalog.Get(d.CardId), d.Level));
        }

        public static int Defense(Job job, IEnumerable<DeckCard> deck)
        {
            return BaseDefense(job) + deck.Sum(d => CardCatalog.Get(d.CardId).Rarity * 2);
        }
    }
}
