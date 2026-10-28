using System.Collections.Generic;

namespace ChainKnights.Core.Text
{
    /// <summary>
    /// 문자열 테이블. 화면 글은 코드에 박지 않고 키로 찾는다: <c>L.T("job.warrior")</c>, <c>L.F("quest.cleared", n)</c>.
    /// 기본은 한국어(<see cref="Korean"/>). 다른 언어는 같은 키의 사전을 <see cref="Use"/>로 얹는다.
    /// 키가 없으면 한국어로, 그것도 없으면 키 자체를 돌려줘서 화면이 비지 않는다.
    /// </summary>
    public static class L
    {
        private static IReadOnlyDictionary<string, string> current = Korean.Table;

        public static string Language { get; private set; } = "ko";

        public static void Use(string language, IReadOnlyDictionary<string, string> table)
        {
            Language = language;
            current = table ?? Korean.Table;
        }

        public static string T(string key)
        {
            if (current.TryGetValue(key, out var text) || Korean.Table.TryGetValue(key, out text))
                return text;
            return key;
        }

        public static string F(string key, params object[] args)
        {
            try
            {
                return string.Format(T(key), args);
            }
            catch (System.FormatException)
            {
                return T(key);
            }
        }

        public static bool Has(string key) => current.ContainsKey(key) || Korean.Table.ContainsKey(key);
    }

    /// <summary>한국어 기본 테이블. 영어 등은 Assets/Resources/Text/strings.{lang}.json 에 같은 키로 둔다.</summary>
    public static class Korean
    {
        public static readonly IReadOnlyDictionary<string, string> Table = new Dictionary<string, string>
        {
            // 직업·속성·분류
            ["job.warrior"] = "전사", ["job.guardian"] = "수호자", ["job.mage"] = "마법사", ["job.priest"] = "사제", ["job.none"] = "공용",
            ["element.fire"] = "화", ["element.ice"] = "빙", ["element.wind"] = "풍", ["element.light"] = "광", ["element.dark"] = "암",
            ["category.physical"] = "물리", ["category.magic"] = "마법", ["category.support"] = "지원", ["category.defense"] = "방어", ["category.heal"] = "회복", ["category.hinder"] = "방해",
            // 효과문
            ["target.self"] = "자신", ["target.ally"] = "아군 1명", ["target.allies"] = "아군 전원", ["target.enemy"] = "적 단일", ["target.enemies"] = "적 전체",
            ["stat.physical"] = "물리", ["stat.magic"] = "마법", ["stat.all"] = "전체",
            ["effect.turns"] = "{0}턴 ",
            ["effect.damage"] = "{0} {1} {2}", ["effect.heal"] = "{0} 회복 {2}", ["effect.healOverTime"] = "{0} {3}매 턴 회복 {2}",
            ["effect.damageUp"] = "{0} {3}{1} 피해 +{2}", ["effect.defenseUp"] = "{0} {3}{1} 방어 +{2}", ["effect.damageDown"] = "{0} {3}{1} 피해 −{2}", ["effect.defenseDown"] = "{0} {3}{1} 방어 −{2}",
            ["effect.poison"] = "{0} {3}독 {2}", ["effect.draw"] = "드로우 +{2}", ["effect.critRateUp"] = "크리티컬 {2}", ["effect.stun"] = "{2} 행동 정지", ["effect.lifesteal"] = "흡혈 {2}", ["effect.healBoost"] = "{3}회복량 +{2}",
            // 공통 UI
            ["ui.back"] = "◀ 접수대", ["ui.close"] = "닫기", ["ui.next"] = "다음", ["ui.ok"] = "알겠어요", ["ui.quit"] = "게임 종료", ["ui.register"] = "등록",
            // 타이틀
            ["title.tagline"] = "보이지 않는 협동 · 4인 체인 카드 배틀", ["title.press"] = "아무 키나 누르세요", ["title.version"] = "v{0} · 기획 단계 빌드",
            ["title.continue"] = "이어서 · {0} ({1}) · 깬 의뢰 {2} / {3} · 명성 {4:N0}",
            // 이름 입력
            ["name.default"] = "모험가", ["name.clerk"] = "마르그리트 · 길드 접수원", ["name.ask"] = "길드에 처음 오셨네요. 등록증에 적을 이름을 알려 주세요.",
            ["name.card"] = "모험가 등록증", ["name.label"] = "이름", ["name.rule"] = "2~8글자 · 비우면 「모험가」", ["name.tooShort"] = "이름은 2글자 이상이어야 해요.",
            // 설정
            ["settings.title"] = "설정", ["settings.closeEsc"] = "닫기  Esc", ["settings.sound"] = "소리", ["settings.master"] = "전체", ["settings.music"] = "음악", ["settings.sfx"] = "효과음",
            ["settings.screen"] = "화면", ["settings.fullscreen"] = "전체 화면", ["settings.on"] = "켜짐", ["settings.off"] = "꺼짐", ["settings.resolution"] = "해상도",
            ["settings.battle"] = "전투", ["settings.planTime"] = "카드 고르는 시간", ["settings.seconds"] = "{0}초", ["settings.speed"] = "연출 속도",
            ["settings.speed.normal"] = "보통", ["settings.speed.fast"] = "빠름", ["settings.speed.faster"] = "매우 빠름",
            ["settings.save"] = "저장", ["settings.resetNote"] = "카드, 덱, 깬 의뢰가 모두 지워지고 처음부터 시작합니다.", ["settings.reset"] = "저장 초기화",
            ["settings.resetConfirm"] = "정말 지우기", ["settings.cancel"] = "취소", ["settings.hint"] = "설정은 바꾸는 즉시 적용되고 닫을 때 저장됩니다.",
            ["settings.language"] = "언어",
            // 덱 편성
            ["deck.title"] = "덱 편성", ["deck.subtitle"] = "혼자 출격하면 네 직업 덱을 모두 쓴다 · 내가 고른 직업만 직접 조작",
            ["deck.previewHint"] = "카드에 마우스를 올리면\n여기에 크게 보인다", ["deck.auto"] = "자동 편성", ["deck.chain"] = "체인 편성", ["deck.clear"] = "비우기", ["deck.save"] = "저장",
            ["deck.owned"] = "보유 카드", ["deck.ownedHint"] = "누르면 넣기 · 덱에 든 카드는 빼기",
            ["deck.tabInfo"] = "{0}/{1} · 평균 코스트 {2:0.0}", ["deck.needFill"] = "채워야 출격 가능", ["deck.mine"] = "내가 조작", ["deck.ai"] = "AI 동료",
            ["deck.section"] = "{0} 덱 · {1} / {2}", ["deck.rule"] = "같은 이름은 1장 · 각성 카드 {0}장", ["deck.empty"] = "빈 칸",
            ["deck.curve"] = "코스트 곡선 · 평균 {0:0.0}", ["deck.elements"] = "속성 · 체인 준비", ["deck.noCards"] = "덱이 비었습니다.",
            ["deck.adviceMany"] = "{0} {1}장: 동료가 {0} 체인 신호를 보내면 맞추기 쉽다.", ["deck.adviceFew"] = "한 속성이 3장 이상이면 체인을 맞추기 쉬워진다.",
            ["deck.adviceSingles"] = "\n{0}은 1장뿐이라 체인을 맞추기 어렵다.",
            ["deck.filterAll"] = "전체", ["deck.filterHigh"] = "★4 이상", ["deck.inDeck"] = "덱", ["deck.noMatch"] = "조건에 맞는 카드가 없습니다",
            ["deck.awakened"] = "◆ 각성", ["deck.meta"] = "{0} · {1} · {2} · 코스트 {3} · Lv {4} / {5}",
            ["deck.chainDone"] = "{0} 덱을 {1} 속성 위주로 짰습니다 · 체인 맞추기 쉬움", ["deck.autoDone"] = "{0} 덱을 자동으로 채웠습니다",
            ["deck.saved"] = "저장했습니다", ["deck.savedWith"] = "저장했습니다 · {0}",
        };
    }
}
