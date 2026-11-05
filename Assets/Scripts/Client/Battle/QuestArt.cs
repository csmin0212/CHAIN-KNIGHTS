using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using UnityEngine;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 의뢰 일러스트 (Docs/에셋_목록.md 11절). 의뢰마다 한 장: `Art/Quests/quest_{의뢰 id, -는 _}.png`.
    /// 의뢰 게시판 미리보기, 출격 준비와 결과 화면의 흐린 배경, 출격 직전 제목 카드에 같은 그림을 쓴다.
    /// 그 의뢰 그림이 없으면 같은 갈래 그림(재료 던전·레이드·대련은 단계가 같은 장면이라 `quest_raid` 같은 한 장)을,
    /// 그것도 없으면 null을 돌려준다. null이면 화면은 지금 방식(배경 + 적 그림)으로 그린다.
    /// </summary>
    public static class QuestArt
    {
        public static string PathOf(QuestDef quest) => "Quests/quest_" + quest.Id.Replace('-', '_');

        /// <summary>단계만 다른 의뢰가 함께 쓸 수 있는 그림. 지역 의뢰는 의뢰마다 장면이 달라 없다.</summary>
        public static string FamilyPathOf(QuestDef quest)
        {
            switch (quest.Kind)
            {
                case QuestKind.Dungeon: return "Quests/quest_dungeon_" + (quest.Id.Contains("gold") ? "gold" : "exp");
                case QuestKind.Raid: return "Quests/quest_raid";
                case QuestKind.Spar: return "Quests/quest_spar";
                default: return null;
            }
        }

        /// <summary>전투 중 뒤 그림. 의뢰 배경이 아직 없으면 BackgroundFallback을, 그것도 없으면 null.</summary>
        public static string BackdropPath(QuestDef quest)
        {
            if (quest == null) return null;
            if (Art.Get(quest.Background) != null) return quest.Background;
            if (quest.BackgroundFallback != null && Art.Get(quest.BackgroundFallback) != null) return quest.BackgroundFallback;
            return quest.Background;
        }

        public static Sprite Backdrop(QuestDef quest) => quest == null ? null : (Art.Get(quest.Background) ?? (quest.BackgroundFallback != null ? Art.Get(quest.BackgroundFallback) : null));

        public static Sprite Get(QuestDef quest)
        {
            if (quest == null)
                return null;
            var sprite = Art.Get(PathOf(quest));
            if (sprite != null)
                return sprite;
            string family = FamilyPathOf(quest);
            return family != null ? Art.Get(family) : null;
        }
    }
}
