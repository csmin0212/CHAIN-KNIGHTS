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
            ["glyph.fire"] = "화", ["glyph.ice"] = "빙", ["glyph.wind"] = "풍", ["glyph.light"] = "광", ["glyph.dark"] = "암",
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
            // 카드 도감
            ["archive.title"] = "카드 도감", ["archive.subtitle"] = "출시 카드 84장 · 고른 카드는 오른쪽에서 강화한다",
            ["archive.collected"] = "수집", ["archive.gold"] = "골드", ["archive.materials"] = "강화 재료", ["archive.job"] = "직업", ["archive.element"] = "속성",
            ["archive.all"] = "전체", ["archive.allElements"] = "모든 속성", ["archive.noMatch"] = "조건에 맞는 카드가 없습니다", ["archive.pick"] = "카드를 고르면 여기에 자세히 보인다",
            ["archive.unknown"] = "미발견", ["archive.category"] = "분류", ["archive.meta"] = "{0} · {1} · {2} · 코스트 {3}", ["archive.source"] = "획득", ["archive.sourceLine"] = "No. {0} · {1}",
            ["archive.owned"] = "보유", ["archive.oneCopy"] = "1장", ["archive.copies"] = "{0}장 · 겹친 {1}장은 명성으로",
            ["archive.notOwned"] = "아직 얻지 못한 카드", ["archive.fromSupply"] = "길드 보급에서 나온다", ["archive.fromRaid"] = "레이드 보상으로 얻는다",
            ["archive.level1"] = "레벨 1 효과", ["archive.maxLevel"] = "최대 레벨 ({0})", ["archive.nextLevel"] = "강화하면 · Lv {0} → {1}",
            ["archive.normal"] = "통상", ["archive.awakenedBy"] = "각성 · {0}", ["archive.awakenNote"] = "{0}가 쓰면 각성 스킬이 나간다.",
            ["archive.needs"] = "필요한 것", ["archive.dungeonNote"] = "재료는 경험치 던전, 골드는 골드 던전에서 · 출격 준비 → 재료 던전",
            ["archive.have"] = "보유 {0:N0}", ["archive.upgradeFive"] = "5레벨 한 번에", ["archive.upgrade"] = "강화",
            ["archive.leveled"] = "Lv {0} → {1}", ["archive.leveledShort"] = "Lv {0} → {1} · 재화가 모자라 여기까지",
            ["source.starter"] = "스타터", ["source.gacha"] = "길드 보급", ["source.raidDrop"] = "레이드",
            // 접수대 (메인)
            ["home.desk"] = "모험가 길드 접수대", ["home.clerk"] = "마르그리트 · 길드 접수원",
            ["home.solo"] = "혼자 출격", ["home.plaza"] = "광장", ["home.plazaStatus"] = "준비 중 · 다른 모험가와 파티 모집", ["home.plazaSoon"] = "광장(멀티플레이)은 준비 중입니다",
            ["home.deck"] = "덱 편성", ["home.deckStatus"] = "직업마다 10장 · {0} 조작", ["home.supply"] = "길드 보급", ["home.supplyStatus"] = "카드 뽑기 · 길드 증표 {0}",
            ["home.archive"] = "카드 도감", ["home.archiveStatus"] = "수집 {0} / {1} · 강화", ["home.settings"] = "설정", ["home.settingsStatus"] = "소리 · 화면 · 전투 · 저장",
            ["home.deckProblem"] = "{0} · 덱 편성에서 채우기", ["home.nextQuest"] = "다음 의뢰 · {0}  ·  깬 의뢰 {1} / {2}", ["home.allDone"] = "모든 지역 완료 · 레이드와 재료 던전  ·  깬 의뢰 {0} / {1}",
            ["home.memoProblem"] = "{0}. 덱 편성에서 채워 주세요.", ["home.memoAllDone"] = "지역 의뢰를 모두 끝냈어요. 레이드와 재료 던전이 기다리고 있어요.",
            ["home.memoFirst"] = "어서 오세요. 첫 의뢰 「{0}」가 게시판에 붙어 있어요. 혼자 출격으로 시작해 보세요.",
            ["home.memoBoss"] = "「{0}」 의뢰예요. 기사를 처음 쓰러뜨리면 전리품 카드를 받아요.", ["home.memoNext"] = "다음 의뢰는 「{0}」예요. 보수로 강화 재료를 받아요.",
            ["home.gold"] = "골드", ["home.tokens"] = "길드 증표", ["home.materials"] = "강화 재료", ["home.card"] = "모험가 등록증",
            // 지역·의뢰·적 (QuestCatalog, Encounters)
            ["region.start"] = "시작의 대지", ["region.coast"] = "꿈과 현실의 해안", ["region.peak"] = "산 너머의 시련",
            ["boss.bors"] = "보어스", ["boss.nadezhda"] = "나제즈다", ["boss.lamorak"] = "라모락",
            ["quest.scout"] = "{0} · 구골 정찰", ["quest.scoutDesc"] = "{0}·{1} 구골이 길목에 나타났다. 2웨이브. 체인 연습에 알맞다.",
            ["quest.sweep"] = "{0} · 구골 소탕", ["quest.sweepDesc"] = "구골 무리의 본진. 3웨이브, 마지막 웨이브는 단단하다.",
            ["quest.boss"] = "{0} · 기사 {1}", ["quest.bossDesc"] = "구골을 거느린 기사 {0}. 3턴마다 전체 공격 「{1}」. 처음 쓰러뜨리면 전리품 카드를 얻는다.",
            ["quest.tier1"] = "초급", ["quest.tier2"] = "중급", ["quest.tier3"] = "상급", ["quest.tierExtreme"] = "최상급",
            ["quest.expDungeon"] = "경험치 던전", ["quest.goldDungeon"] = "골드 던전", ["quest.dungeonName"] = "{0} · {1}",
            ["quest.expDesc"] = "치아리 요정을 잡으면 강화 재료를 떨군다.", ["quest.goldDesc"] = "환금 요정은 골드를 떨군다.",
            ["quest.dungeonTail"] = " 요정은 공격이 약하지만 HP가 많다 ({0:N0}). 빨리 잡을수록 좋다.",
            ["quest.raid"] = "빙결룡 글라키에스 · {0}",
            ["quest.raidMediumDesc"] = "본체와 얼음 발톱. 3턴 안에 발톱을 부수면 편하다. 전체 공격 「빙결 브레스」는 3의 배수 턴.",
            ["quest.raidHardDesc"] = "발톱과 서리 날개. 짝수 턴에 날개가 발톱을 강화한다. 날개를 먼저 부수면 패턴이 끊긴다.",
            ["rank.bronze"] = "동", ["rank.silver"] = "은", ["rank.gold"] = "금",
            ["enemy.golem"] = "{0}형 구골", ["enemy.golemHit"] = "구골 내려찍기", ["enemy.knight"] = "기사 {0}", ["enemy.chiari"] = "치아리 요정", ["enemy.goldFairy"] = "환금 요정", ["enemy.fairyHit"] = "요정의 장난",
            ["enemy.glacies"] = "빙결룡 글라키에스", ["enemy.claw"] = "얼음 발톱", ["enemy.wing"] = "서리 날개",
            ["enemy.frostBolt"] = "냉기탄", ["enemy.breath"] = "빙결 브레스", ["enemy.clawStrike"] = "발톱 찍기", ["enemy.wingBeat"] = "서리 날갯짓",
            ["boss.borsSingle"] = "보어스의 도끼", ["boss.borsAll"] = "불꽃 선풍", ["boss.nadezhdaSingle"] = "서리 창", ["boss.nadezhdaAll"] = "얼음 파도", ["boss.lamorakSingle"] = "쌍검 난무", ["boss.lamorakAll"] = "바람 가르기",
            ["home.level"] = "Lv {0} · 명성 {1:N0}", ["home.record"] = " · 토벌 {0}승 {1}패", ["home.bestChain"] = " · 최대 {0}체인", ["home.build"] = "CHAIN KNIGHTS · 기획 단계 빌드",
        };
    }
}
