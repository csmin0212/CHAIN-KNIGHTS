using ChainKnights.Core.Cards;

namespace ChainKnights.Client.Battle
{
    /// <summary>타격 연출의 갈래. 물리 카드는 무기 모양, 마법 카드는 속성으로 나눈다 (Docs/UI_목업_타격감.html).</summary>
    public enum HitStyle
    {
        Slash,   // 장검 · 손도끼 · 기사검: 한 줄 베기
        Great,   // 대검: 크고 무거운 베기
        Twin,    // 쌍검: X자 두 번
        Dagger,  // 단검: 작게 세 번
        Thrust,  // 창: 꿰뚫기
        Smash,   // 철퇴 · 전곤: 내리치기
        Claw,    // 송곳니: 세 줄 할퀴기
        Core,    // 핵 · 영원의 불꽃: 무거운 구슬이 터진다
        Magic,   // 주문서 · 보주 · 마도서 · 기도서 · 성종 · 향로 · 등롱
        Plain,   // 카드 없이 들어오는 피해 (독 · 반사 등)
    }

    public static class HitStyles
    {
        /// <summary>카드 한국어 원래 이름의 무기 낱말로 나눈다 (번역 이름은 바뀔 수 있어 쓰지 않는다).</summary>
        public static HitStyle Of(CardDefinition card)
        {
            if (card == null)
                return HitStyle.Plain;
            if (card.Category == SkillCategory.Magic)
                return HitStyle.Magic;
            string name = card.NameKo ?? "";
            if (name.Contains("대검")) return HitStyle.Great;
            if (name.Contains("쌍검")) return HitStyle.Twin;
            if (name.Contains("단검")) return HitStyle.Dagger;
            if (name.Contains("송곳니")) return HitStyle.Claw;
            if (name.EndsWith("창")) return HitStyle.Thrust;   // 「창공 군기」는 창이 아니다
            if (name.Contains("철퇴") || name.Contains("전곤")) return HitStyle.Smash;
            if (name.Contains("핵") || name.Contains("영원의 불꽃")) return HitStyle.Core;
            return HitStyle.Slash;
        }

        /// <summary>바람 마법 가운데 번개로 보여 줄 카드 (뇌운 성종).</summary>
        public static bool IsLightning(CardDefinition card) => card != null && (card.NameKo ?? "").Contains("뇌운");
    }
}
