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
            if (current.TryGetValue(key, out var text) || Korean.Table.TryGetValue(key, out text) || StoryKorean.Table.TryGetValue(key, out text))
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

        public static bool Has(string key) => current.ContainsKey(key) || Korean.Table.ContainsKey(key) || StoryKorean.Table.ContainsKey(key);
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
            ["ui.back"] = "◀ 광장", ["ui.close"] = "닫기", ["ui.next"] = "다음", ["ui.ok"] = "알겠어요", ["ui.quit"] = "게임 종료", ["ui.register"] = "등록",
            // 타이틀
            ["title.tagline"] = "보이지 않는 협동 · 4인 체인 카드 배틀", ["title.press"] = "아무 키나 누르세요", ["title.version"] = "v{0}", ["title.skipTutorial"] = "Tab   튜토리얼 건너뛰기", ["title.credits"] = "크레딧",
            ["credits.music"] = "음악", ["credits.sound"] = "효과음", ["credits.original"] = "자체 제작", ["credits.fonts"] = "글꼴", ["credits.tools"] = "도구", ["credits.effects"] = "이펙트",
            ["title.continue"] = "이어서 · {0} ({1}) · 깬 의뢰 {2} / {3} · 명성 {4:N0}",
            // 이름 입력
            ["festival.start"] = "체험 시작", ["festival.restart"] = "처음부터", ["festival.onlyFirst"] = "체험은 첫 의뢰부터예요",
            ["festival.idleWarn"] = "아무 키나 누르면 계속 · {0}초", ["festival.townHint"] = "성문 밖 보른에게 보고 · M 세계 지도", ["festival.pipHint"] = "어이! 문지기 보른 아저씨가 성문 밖에서 할 말 있다고 기다려!",
            ["name.default"] = "모험가", ["name.clerk"] = "마르그리트 · 길드 접수원", ["name.ask"] = "길드에 처음 오셨네요. 등록증에 적을 이름을 알려 주세요.",
            ["name.card"] = "모험가 등록증", ["name.label"] = "이름", ["name.rule"] = "2~8글자 · 비우면 「모험가」", ["name.tooShort"] = "이름은 2글자 이상이어야 해요.",
            // 설정
            ["settings.title"] = "설정", ["settings.closeEsc"] = "닫기  Esc", ["settings.sound"] = "소리", ["settings.master"] = "전체", ["settings.music"] = "음악", ["settings.sfx"] = "효과음",
            ["settings.screen"] = "화면", ["settings.fullscreen"] = "전체 화면", ["settings.on"] = "켜짐", ["settings.off"] = "꺼짐", ["settings.resolution"] = "해상도",
            ["settings.battle"] = "전투", ["settings.planTime"] = "카드 고르는 시간", ["settings.seconds"] = "{0}초", ["settings.speed"] = "연출 속도",
            ["settings.speed.normal"] = "보통", ["settings.speed.fast"] = "빠름", ["settings.speed.faster"] = "매우 빠름",
            ["settings.save"] = "저장", ["settings.resetNote"] = "카드, 덱, 의뢰 기록이 모두 지워집니다.", ["settings.reset"] = "저장 초기화",
            ["settings.resetConfirm"] = "정말 지우기", ["settings.cancel"] = "취소", ["settings.hint"] = "설정은 바로 적용됩니다.",
            ["settings.language"] = "언어",
            // 덱 편성
            ["deck.title"] = "덱 편성", ["deck.subtitle"] = "직업마다 10장 · 맡은 직업만 직접 조작",
            ["deck.previewHint"] = "카드를 올리면 크게 보입니다\n덱의 카드를 누르면 뺍니다", ["deck.auto"] = "자동 편성", ["deck.chain"] = "체인 편성", ["deck.clear"] = "비우기", ["deck.save"] = "저장",
            ["deck.owned"] = "보유 카드", ["deck.ownedHint"] = "누르면 넣기 · 덱에 든 카드는 빼기",
            ["deck.tabInfo"] = "{0}/{1} · 평균 코스트 {2:0.0}", ["deck.needFill"] = "채워야 출격 가능", ["deck.mine"] = "직접 조작", ["deck.ai"] = "AI 동료",
            ["deck.section"] = "{0} 덱 · {1} / {2}", ["deck.rule"] = "각성 {0}장", ["deck.empty"] = "빈 칸",
            ["deck.curve"] = "코스트 곡선 · 평균 {0:0.0}", ["deck.elements"] = "속성 · 체인 준비", ["deck.noCards"] = "덱이 비었습니다.",
            ["deck.adviceMany"] = "{0} {1}장 · {0} 체인 신호에 맞추기 좋습니다", ["deck.adviceFew"] = "한 속성을 3장 이상 모으면 체인이 쉬워집니다",
            ["deck.adviceSingles"] = "\n{0} 1장은 체인으로 잇기 어렵습니다",
            ["deck.filterAll"] = "전체", ["deck.filterHigh"] = "★4 이상", ["deck.inDeck"] = "덱", ["deck.noMatch"] = "조건에 맞는 카드가 없습니다",
            ["deck.awakened"] = "◆ 각성", ["deck.meta"] = "{0} · {1} · {2} · 코스트 {3} · Lv {4} / {5}",
            ["deck.chainDone"] = "{0} 덱 · {1} 속성 위주로 편성했습니다", ["deck.autoDone"] = "{0} 덱을 자동으로 채웠습니다",
            ["deck.saved"] = "저장했습니다", ["deck.savedWith"] = "저장했습니다 · {0}",
            // 카드 도감
            ["archive.title"] = "카드 도감", ["archive.subtitle"] = "전체 84장 · 강화는 오른쪽에서",
            ["archive.collected"] = "수집", ["archive.gold"] = "골드", ["archive.materials"] = "강화 재료", ["archive.job"] = "직업", ["archive.element"] = "속성",
            ["archive.stories"] = "마을 이야기", ["archive.storiesCount"] = "{0} / {1}", ["archive.storiesOpen"] = "펼치기", ["archive.storiesClose"] = "Esc · 닫기", ["archive.storiesTitle"] = "마을 이야기",
            ["archive.storiesSub"] = "마을 곳곳에서 본 것들 · 대표의 눈으로", ["archive.storyUnknown"] = "아직 못 본 것", ["archive.storiesNeed"] = "{0}개를 보면 촌장이 이야기를 들려준다 ({1} / {0})",
            ["archive.storiesOlga"] = "올가가 할 말이 있다. 광장으로.", ["archive.storiesTold"] = "올가의 이야기",
            ["archive.all"] = "전체", ["archive.allElements"] = "모든 속성", ["archive.noMatch"] = "조건에 맞는 카드가 없습니다", ["archive.pick"] = "카드를 고르세요",
            ["archive.unknown"] = "미발견", ["archive.category"] = "분류", ["archive.meta"] = "{0} · {1} · {2} · 코스트 {3}", ["archive.source"] = "획득", ["archive.sourceLine"] = "No. {0} · {1}",
            ["archive.owned"] = "보유", ["archive.oneCopy"] = "1장", ["archive.copies"] = "{0}장 · 겹친 {1}장은 명성으로",
            ["archive.notOwned"] = "아직 얻지 못한 카드", ["archive.fromSupply"] = "길드 보급", ["archive.fromRaid"] = "레이드 보상",
            ["archive.level1"] = "레벨 1 효과", ["archive.maxLevel"] = "최대 레벨 ({0})", ["archive.nextLevel"] = "강화하면 · Lv {0} → {1}",
            ["archive.normal"] = "통상", ["archive.awakenedBy"] = "각성 · {0}", ["archive.awakenNote"] = "{0} 전용 각성 스킬",
            ["archive.needs"] = "필요한 것", ["archive.dungeonNote"] = "재료 · 경험치 던전  |  골드 · 골드 던전",
            ["archive.have"] = "보유 {0:N0}", ["archive.upgradeFive"] = "5레벨 한 번에", ["archive.upgrade"] = "강화",
            ["archive.leveled"] = "Lv {0} → {1}",
            ["upgrade.notOwned"] = "없는 카드입니다", ["upgrade.max"] = "최대 레벨입니다", ["upgrade.needMat"] = "강화 재료가 모자랍니다", ["upgrade.needGold"] = "골드가 모자랍니다", ["archive.leveledShort"] = "Lv {0} → {1} · 재화가 모자라 여기까지",
            ["source.starter"] = "스타터", ["source.gacha"] = "길드 보급", ["source.raidDrop"] = "레이드",
            // 접수대 (메인)
            ["home.desk"] = "모험가 길드 접수대", ["home.clerk"] = "마르그리트 · 길드 접수원",
            ["home.solo"] = "혼자 출격", ["home.plaza"] = "파티 모집", ["home.plazaStatus"] = "게시판 · 최대 4명", ["home.plazaSoon"] = "파티 모집은 준비 중입니다",
            ["home.deck"] = "덱 편성", ["home.deckStatus"] = "직업마다 10장 · {0} 조작", ["home.supply"] = "길드 보급", ["home.supplyStatus"] = "카드 뽑기 · 길드 증표 {0}",
            ["home.archive"] = "카드 도감", ["home.archiveStatus"] = "수집 {0} / {1} · 강화", ["home.settings"] = "설정", ["home.settingsStatus"] = "소리 · 화면 · 전투 · 저장",
            ["home.deckProblem"] = "{0} · 덱 편성에서 채우기", ["home.nextQuest"] = "다음 의뢰 · {0}  ·  깬 의뢰 {1} / {2}", ["home.allDone"] = "모든 지역 완료 · 레이드와 재료 던전  ·  깬 의뢰 {0} / {1}",
            ["home.memoProblem"] = "잠깐만요, {0}. 여관의 덱 편성 화면에서 부족한 카드를 먼저 채워 주세요.", ["home.memoAllDone"] = "이 지역의 모든 의뢰를 끝내셨네요! 다음 도전은 강력한 레이드와 재료 던전이에요.",
            ["home.memoFirst"] = "어서 오세요! 첫 임무인 「{0}」 의뢰가 게시판에 붙어 있어요. 가볍게 혼자 출격으로 시작해 보세요.",
            ["home.memoBoss"] = "강적이 나타나는 「{0}」 의뢰예요. 적 기사를 처음으로 쓰러뜨리면 특별한 전리품 카드를 얻을 수 있어요.", ["home.memoNext"] = "다음 추천 의뢰는 「{0}」예요. 완수하시면 보수로 카드를 단련할 강화 재료를 받아요.",
            ["home.gold"] = "골드", ["home.tokens"] = "길드 증표", ["home.materials"] = "강화 재료", ["home.card"] = "모험가 등록증",
            ["desk.title"] = "접수대", ["desk.sub"] = "{0} · Lv {1} · 명성 {2:N0}", ["desk.back2"] = "광장으로 돌아가기",
            ["desk.soloNote"] = "다음 · {0}", ["desk.partyNote"] = "광장 · 최대 4명", ["desk.deckProblem"] = "빈 칸이 있어요", ["desk.supplyNote"] = "증표 {0}", ["desk.archiveNote"] = "{0} / {1}",
            ["desk.next"] = "다음 의뢰 · {0}", ["desk.allDone"] = "지역 의뢰 완료 · 레이드와 재료 던전", ["desk.chapter"] = "제{0}장 · {1}", ["desk.quests"] = "QUEST {0} / {1}",
            ["desk.lv"] = "Lv {0}", ["desk.def"] = "방어", ["desk.keySelect"] = "선택", ["desk.keyGo"] = "결정", ["desk.keyBack"] = "광장",
            ["hero.warrior"] = "가렌", ["hero.guardian"] = "이샤", ["hero.mage"] = "뤼미에르", ["hero.priest"] = "셀린",
            ["result.turnsShort"] = "{0} 턴", ["result.damage"] = "준 피해", ["result.bestChain"] = "최대 체인", ["result.missions"] = "추가 목표", ["result.down"] = "쓰러짐",
            ["result.mission.chain"] = "{0}체인 이상 터뜨리기", ["result.mission.alive"] = "아무도 쓰러지지 않기", ["result.mission.turns"] = "{0}턴 안에 끝내기",
            ["result.contrib.damage"] = "기여 피해", ["result.contrib.heal"] = "회복", ["result.contrib.taken"] = "받아 낸 피해",
            ["result.kind.normal"] = "FIELD", ["result.kind.dungeon"] = "DUNGEON", ["result.kind.raid"] = "RAID", ["result.kind.spar"] = "SPAR",
            ["counter.board"] = "의뢰 게시판", ["counter.keyTab"] = "분류", ["counter.keyPick"] = "고르기", ["counter.tab.region"] = "FIELD", ["counter.tab.boss"] = "KNIGHT", ["counter.tab.dungeon"] = "DUNGEON", ["counter.tab.raid"] = "RAID",
            ["counter.chip.boss"] = "보스", ["counter.chip.raid"] = "레이드", ["counter.pv.goal"] = "목적", ["counter.pv.waves"] = "적", ["counter.pv.wavesLine"] = "{0}무리 · {1}마리", ["counter.pv.reward"] = "보수", ["counter.pv.clerk"] = "접수원",
            ["supply.keyCount"] = "수량", ["supply.go"] = "보급 받기", ["supply.tenShort"] = "★4 이상 1장 보장", ["supply.costShort"] = "증표 {0}",
            ["archive.dungeonShort"] = "재료 · 골드는 재료 던전에서",
            ["settings.close"] = "닫기", ["settings.languageChanged"] = "언어를 바꿨습니다",
            ["battle.phase.plan"] = "카드 고르기", ["battle.phase.reveal"] = "공개", ["battle.phase.enemy"] = "적 행동", ["battle.warn.all"] = "전체 공격", ["battle.signalsLeft"] = "남은 {0}",
            ["battle.key.cards"] = "카드", ["battle.key.target"] = "대상", ["battle.key.journal"] = "일지", ["battle.key.menu"] = "메뉴", ["battle.key.rules"] = "규칙", ["battle.hint.meta"] = "코스트 {0} · {1} · {2}", ["rules.title"] = "전투 규칙", ["rules.close"] = "H · Esc  닫기", ["rules.turn.head"] = "한 턴", ["rules.turn.body"] = "카드를 고르고 확정\n넷이 함께 공개한 뒤 적 행동\n시간이 다 되면 고른 카드로 확정", ["rules.cost.head"] = "코스트", ["rules.cost.body"] = "첫 턴 3, 턴마다 +1 · 최대 10\n남은 코스트는 다음 턴에 없음", ["rules.element.head"] = "속성", ["rules.element.body"] = "화는 풍에, 풍은 빙에, 빙은 화에 ×2\n거꾸로 치면 ×½ · 광과 암은 서로 ×2", ["rules.chain.head"] = "체인", ["rules.chain.body"] = "다른 동료끼리 같은 속성을 내면 체인\n2체인 ×1.2 · 3체인 ×1.4 · 4체인 ×1.6\n혼자 낸 카드끼리는 체인 없음", ["rules.order.head"] = "처리 순서", ["rules.order.body"] = "지원 · 방어 · 치유 · 방해 · 공격 순\n같은 턴의 버프도 그 턴 공격에 적용", ["rules.signal.head"] = "신호", ["rules.signal.body"] = "공개 전까지 동료 카드는 비공개\n신호는 턴마다 3번", ["rules.intent.head"] = "적 예고", ["rules.intent.body"] = "적 머리 위 표식이 다음 행동\n「→ 이름」은 그 동료를 노림 · 붉은 띠는 전체 공격", ["rules.part.head"] = "부위", ["rules.part.body"] = "큰 적은 부위를 부수면 그 부위의 공격이 끊김", ["rules.crit.head"] = "치명타", ["rules.crit.body"] = "15% 확률로 ×1.5", ["rules.keys.head"] = "조작", ["rules.keys.body"] = "1~5 카드 · ← → 커서 · Space 고르기\n카드를 적에게 끌어 놓기 · Q / E 대상\nTab 일지 · Enter 확정 · H 규칙", ["battle.wheelCaption"] = "화 → 풍 → 빙 → 화  ·  광 · 암 서로", ["battle.weak.none"] = "적을 고르세요", ["battle.weak.target"] = "{0} · {1} 속성", ["battle.weak.strong"] = "약점 {0} ×2", ["battle.weak.resist"] = "{0} ×½", ["battle.weak.cardStrong"] = "약점 ×2", ["battle.weak.cardResist"] = "×½", ["widget.ready"] = "준비 ✓",
            ["deck.keyJob"] = "직업",
            ["transition.kicker"] = "{0} QUEST",
            ["setup.keyPick"] = "고르기", ["setup.keyDeck"] = "덱 고치기", ["setup.keyBack"] = "돌아가기", ["setup.waves"] = "{0}무리", ["setup.deck"] = "덱", ["setup.cost"] = "코스트", ["setup.element"] = "주속성",
            // 지역·의뢰·적 (QuestCatalog, Encounters)
            ["region.start"] = "시작의 대지", ["region.coast"] = "꿈과 현실의 해안", ["region.peak"] = "산 너머의 시련",
            ["boss.bors"] = "보어스", ["boss.nadezhda"] = "나제즈다", ["boss.lamorak"] = "라모락",
            ["quest.scout"] = "{0} · 구골 정찰", ["quest.scoutDesc"] = "길목에 {0}·{1} 구골이 나타났습니다. 두 무리를 쫓아내 주세요.",
            ["quest.sweep"] = "{0} · 구골 소탕", ["quest.sweepDesc"] = "구골 무리의 본진입니다. 세 무리, 마지막 무리는 단단합니다.",
            ["quest.boss"] = "{0} · 기사 {1}", ["quest.bossDesc"] = "구골을 거느린 기사 {0}. 3턴마다 전체 공격 「{1}」. 첫 토벌 보상으로 전리품 카드.",
            ["quest.tier1"] = "초급", ["quest.tier2"] = "중급", ["quest.tier3"] = "상급", ["quest.tierExtreme"] = "최상급",
            ["quest.expDungeon"] = "경험치 던전", ["quest.goldDungeon"] = "골드 던전", ["quest.dungeonName"] = "{0} · {1}",
            ["quest.expDesc"] = "치아리 요정이 강화 재료를 떨어뜨립니다.", ["quest.goldDesc"] = "환금 요정은 골드를 떨어뜨립니다.",
            ["quest.dungeonTail"] = " 요정은 공격이 약하지만 HP가 {0:N0}나 됩니다.",
            ["quest.raid"] = "빙결룡 글라키에스 · {0}",
            ["quest.raidMediumDesc"] = "본체와 얼음 발톱. 3턴 안에 발톱을 부수면 수월합니다. 전체 공격 「빙결 브레스」는 3의 배수 턴.",
            ["quest.raidHardDesc"] = "발톱과 서리 날개. 짝수 턴에 날개가 발톱을 강화합니다. 날개를 먼저 부수면 패턴이 끊깁니다.",
            ["rank.bronze"] = "동", ["rank.silver"] = "은", ["rank.gold"] = "금",
            ["enemy.golem"] = "{0}형 구골", ["enemy.golemHit"] = "구골 내려찍기", ["enemy.knight"] = "기사 {0}", ["enemy.chiari"] = "치아리 요정", ["enemy.goldFairy"] = "환금 요정", ["enemy.fairyHit"] = "요정의 장난",
            ["enemy.glacies"] = "빙결룡 글라키에스", ["enemy.claw"] = "얼음 발톱", ["enemy.wing"] = "서리 날개",
            ["enemy.whiteKing"] = "하얀 왕", ["enemy.spearCrystal"] = "창의 결정", ["enemy.breathCrystal"] = "숨의 결정",
            ["enemy.frostSpear"] = "서리 창", ["enemy.kingBlade"] = "왕의 검", ["enemy.gatherBreath"] = "숨을 모은다", ["enemy.whiteBreath"] = "흰 숨",
            ["enemy.frostBolt"] = "냉기탄", ["enemy.breath"] = "빙결 브레스", ["enemy.clawStrike"] = "발톱 찍기", ["enemy.wingBeat"] = "서리 날갯짓",
            ["boss.borsSingle"] = "보어스의 도끼", ["boss.borsAll"] = "불꽃 선풍", ["boss.nadezhdaSingle"] = "서리 창", ["boss.nadezhdaAll"] = "얼음 파도", ["boss.lamorakSingle"] = "쌍검 난무", ["boss.lamorakAll"] = "바람 가르기",
            // 전투 HUD · 출격 준비 · 결과 (BattleScreen)
            ["battle.quest.title"] = "출격 준비", ["battle.quest.subtitle"] = "맡을 직업을 고르세요 · 나머지는 AI 동료",
            ["battle.quest.info"] = "의뢰 정보", ["battle.quest.cleared"] = "깬 의뢰 {0} / {1}", ["battle.quest.dungeons"] = "재료 던전", ["battle.quest.raids"] = "레이드",
            ["battle.quest.locked"] = "잠김", ["battle.quest.done"] = "완료", ["battle.quest.needFirst"] = "「{0}」 완료 후 열림",
            ["battle.kind.raid"] = "레이드", ["battle.kind.dungeon"] = "재료 던전", ["battle.kind.boss"] = "기사 보스", ["battle.kind.normal"] = "지역 의뢰", ["battle.kind.raidQuest"] = "레이드 의뢰",
            ["battle.quest.wave"] = "- {0}무리: {1}  <color=#9A9AA6>HP {2:N0}</color>", ["battle.quest.rewardPrefix"] = "보수: ",
            ["battle.reward.gold"] = "골드 {0:N0}", ["battle.reward.materials"] = "강화 재료 {0}", ["battle.reward.tokens"] = "길드 증표 {0}", ["battle.reward.renown"] = "명성 {0}", ["battle.reward.card"] = "카드 「{0}」 · 첫 토벌",
            ["battle.quest.region"] = "의뢰지역 : {0}", ["battle.region.iceCave"] = "얼음 동굴", ["battle.region.fairyWood"] = "요정의 숲",
            ["battle.quest.stateDone"] = "상태 : 완료 · 다시 받기 가능", ["battle.quest.stateOpen"] = "상태 : 접수 가능",
            ["battle.party.title"] = "모험가 등록증", ["battle.party.subtitle"] = "맡을 직업", ["battle.party.card"] = "모험가 등록증",
            ["battle.party.mine"] = "직접 조작", ["battle.party.ai"] = "AI 동료", ["battle.party.race"] = "종족 : 인간  |  직업 : {0}", ["battle.party.id"] = "ED : {0:0000}  ·  {1}",
            ["battle.party.stats"] = "HP {0:N0} · 방어 {1}  ·  ", ["battle.party.deckLine"] = "{0}평균 코스트 {1:0.0}  ·  각성 {2}장",
            ["battle.party.ready"] = "네 직업 덱 준비 완료", ["battle.party.problem"] = "{0} · 덱 편성에서 채우세요", ["battle.party.deck"] = "덱 편성",
            ["battle.go"] = "출격", ["battle.myJob"] = "직접 조작 · {0}",
            ["role.warrior"] = "물리 딜러 · 단일·전체 공격, 행동 정지", ["role.guardian"] = "서포터 · 방어력 업, 도발, 드로우", ["role.mage"] = "마법 딜러 · 공격·방어 다운, 독", ["role.priest"] = "힐러 · 회복, 피해 업, 상태이상 해제",
            ["battle.deckProblem"] = "{0} · 덱 편성에서 채워 주세요", ["battle.me"] = "나 · {0}", ["battle.wave"] = "무리 {0} / {1}",
            ["battle.turnLog"] = "<color=#8A6A3A>— {0}턴 · 코스트 {1} —</color>", ["battle.turnBanner"] = "TURN {0}", ["battle.costSub"] = "코스트 {0}", ["battle.timeout"] = "<color=#9B2F25>시간 초과</color>",
            ["battle.journal"] = "일지", ["battle.journalFull"] = "모험 일지", ["battle.deckCount"] = "덱 {0} · 버림 {1}", ["battle.keys"] = "1~5 카드 · ◀▶ 커서 · Space 고르기 · Enter 확정 · 패드 A 고르기 · Start 확정",
            ["battle.signals"] = "신호 · 남은 {0}", ["battle.confirm"] = "확정", ["battle.pass"] = "패스", ["battle.wait"] = "대기", ["battle.down"] = "쓰러짐", ["battle.noHand"] = "손패 없음",
            ["signal.attack"] = "공격 갈게", ["signal.defense"] = "방어 부탁", ["signal.heal"] = "회복 부탁", ["signal.buff"] = "버프 걸게", ["signal.part"] = "부위 노리자", ["signal.chain"] = "체인 가자",
            ["signal.partAt"] = "{0} 노리자", ["signal.chainAt"] = "{0} 체인 가자", ["signal.reply.yes.warrior"] = "좋아, 간다", ["signal.reply.no.warrior"] = "난 내 쪽부터", ["signal.reply.cant.warrior"] = "그건 손에 없어", ["signal.reply.yes.guardian"] = "좋아, 맞추지", ["signal.reply.no.guardian"] = "이번엔 내 판단대로 하지", ["signal.reply.cant.guardian"] = "맞출 패가 없어", ["signal.reply.yes.mage"] = "뭐, 맞춰 드리죠", ["signal.reply.no.mage"] = "제 방식이 낫습니다", ["signal.reply.cant.mage"] = "지금은 없네요. 흥", ["signal.reply.yes.priest"] = "네, 맞출게요", ["signal.reply.no.priest"] = "죄송해요, 이번엔 다른 걸로요", ["signal.reply.cant.priest"] = "그건 지금 없어요", ["battle.fullChainLogo"] = "FOUR CHAIN", ["signal.partWord"] = "부위",
            ["battle.toast.pick"] = "낼 카드를 고르세요 · 넘기려면 패스", ["battle.toast.cost"] = "코스트 부족 · {0} / {1}", ["battle.toast.dead"] = "이미 쓰러진 적입니다",
            ["battle.toast.partGone"] = "이미 파괴된 부위입니다", ["battle.toast.allyDown"] = "쓰러진 아군은 고를 수 없습니다", ["battle.toast.chainFirst"] = "체인할 속성의 카드를 먼저 고르세요", ["battle.toast.noPart"] = "노릴 부위가 없습니다",
            ["battle.intent.powerUp"] = "▲ {0} +{1}", ["battle.intent.attack"] = "{0} {1:N0} → {2}", ["battle.intent.all"] = "전체", ["battle.intent.me"] = "나", ["battle.stun"] = "행동 정지", ["battle.stunned"] = "행동 정지!", ["battle.canceled"] = "행동 취소!",
            ["battle.chainLog"] = "<color=#8A5A1A><b>{0} {1}체인 ×{2:0.0}</b></color>", ["battle.chainBanner"] = "{0}속성  {1} CHAIN", ["battle.chainSub"] = "피해·회복 ×{0:0.0}",
            ["battle.crit"] = "치명 {0:N0}!", ["battle.poison"] = "독 {0:N0}", ["battle.draw"] = "드로우 +{0}", ["stamp.chain"] = "연계", ["stamp.break"] = "격파", ["stamp.kill"] = "토벌", ["stamp.done"] = "완료", ["stamp.retry"] = "재도전",
            ["battle.win"] = "QUEST COMPLETE", ["battle.lose"] = "QUEST FAILED", ["battle.winSub"] = "{0} 토벌 완료", ["battle.loseSub"] = "모든 동료가 쓰러졌다…",
            ["result.title"] = "보수 정산서", ["result.quest"] = "의뢰", ["result.result"] = "결과", ["result.won"] = "토벌 완료", ["result.lost"] = "토벌 실패", ["result.turns"] = "걸린 턴",
            ["result.turnsValue"] = "{0}턴 · 생존 {1} / {2} · 피해 {3:N0}", ["result.reward"] = "보수", ["result.noReward"] = "보수 없음 · 다시 도전하세요", ["result.record"] = "신기록 · {0}",
            ["result.next"] = "다음 의뢰 · {0}", ["result.again"] = "다시 하기", ["result.setup"] = "출격 준비", ["result.home"] = "접수대로",
            ["result.hint.element"] = "- 적은 {0} 속성이에요. 덱에 {1} 카드가 {2}장뿐이네요.", ["result.hint.fast"] = "- 3턴 안에 무너졌어요. 수호자 덱에 방어 카드를, 사제 덱에 회복 카드를 더 넣어 보세요.",
            ["result.hint.slow"] = "- 오래 버텼지만 화력이 모자랐어요. 같은 속성을 몰아 체인을 노리고, 도감에서 카드를 강화해 보세요.", ["result.hint.dungeon"] = "- 재료 던전은 언제든 열려 있어요. 강화 재료를 모아 덱을 키운 뒤 다시 도전하세요.",
            ["pause.title"] = "일시정지", ["pause.resume"] = "계속하기  Esc", ["pause.settings"] = "설정", ["pause.giveUp"] = "의뢰 포기 · 출격 준비로", ["pause.resetDone"] = "저장을 지우고 처음부터 시작합니다",
            // 파티 칸 · 적 · 카드 (BattleWidgets, CardFace)
            ["status.atkUp"] = "공격↑", ["status.defUp"] = "방어↑", ["status.atkDown"] = "공격↓", ["status.defDown"] = "방어↓", ["status.poison"] = "독", ["status.regen"] = "재생", ["status.healUp"] = "회복↑",
            ["widget.picking"] = "고르는 중", ["widget.picked"] = "선택 완료", ["widget.down"] = "쓰러짐", ["widget.destroyed"] = "파괴됨", ["widget.target"] = "▼ 대상", ["widget.noCost"] = "코스트 부족",
            ["card.all"] = "전체", ["card.allies"] = "전원", ["card.ally"] = "아군", ["card.self"] = "자신", ["card.everyTurn"] = "매턴 {0}T",
            ["card.dmgUp"] = "피해↑", ["card.defUp"] = "방어↑", ["card.dmgDown"] = "피해↓", ["card.defDown"] = "방어↓", ["card.poison"] = "독", ["card.draw"] = "드로우", ["card.stun"] = "정지", ["card.healUp"] = "회복↑",
            ["chip.heal"] = "회복 +{0:N0}", ["chip.regen"] = "재생 +{0:N0}", ["chip.dmgUp"] = "피해 +{0}{1}", ["chip.defUp"] = "방어 +{0}{1}", ["chip.dmgDown"] = "피해 −{0}{1}", ["chip.defDown"] = "방어 −{0}{1}",
            ["chip.poison"] = "독 {0}{1}", ["chip.draw"] = "드로우 +{0}", ["chip.crit"] = "크리 {0}", ["chip.stun"] = "정지 {0}", ["chip.lifesteal"] = "흡혈 {0}", ["chip.healUp"] = "회복↑{0}",
            ["mini.unknown"] = "미발견", ["mini.unknownLine"] = "{0} · 미발견",
            // 카드 상세
            ["detail.meta"] = "{0}  ·  {1}  ·  {2} 속성  ·  {3}  ·  코스트 {4}  ·  Lv {5} / {6}", ["detail.metaLine"] = "{0}  ·  {1} 속성  ·  {2}", ["detail.active"] = "지금 나가는 효과", ["detail.awakenNote"] = "{0}가 내면 이 효과", ["detail.normal"] = "통상 스킬", ["detail.awakened"] = "각성 스킬 · {0}가 쓸 때",
            ["detail.good"] = "유리 · 피해 {0:P0}", ["detail.bad"] = "불리 · 피해 {0:P0}", ["detail.even"] = "보통 · 피해 100%", ["detail.vs"] = "지금 대상 {0} ({1}) 에게  {2}",
            ["detail.hint"] = "Esc · 닫기",
            // 결과 캐릭터
            ["result.rewardTitle"] = "의뢰 보상", ["result.noRewardLine"] = "보수 없음", ["result.sayWin"] = "끝났다. 다 같이 돌아왔어.", ["result.sayLose"] = "…한 번 더 준비하자.",
            ["result.sayWin.warrior"] = "좋아, 상황 끝. 다들 팔다리 멀쩡하지? 어서 돌아가자.", ["result.sayLose.warrior"] = "…젠장, 방심했어. 다음에 다시 붙으면 그땐 단숨에 끝낸다.",
            ["result.sayWin.guardian"] = "동행한 모두가 무사히 생환했으니, 그것으로 충분합니다.", ["result.sayLose.guardian"] = "앞장선 제가 한 발 더 막아냈어야 했습니다. 전열을 가다듬고 다시 가죠.",
            ["result.sayWin.mage"] = "역시 제 완벽한 계산대로군요. 뭐, 이 몸이 함께였으니 당연한 결과지만요.", ["result.sayLose.mage"] = "…흥, 이건 절대 제 마법 탓이 아니에요. 다음번엔 제가 직접 끝내주죠.",
            ["result.sayWin.priest"] = "다들 크게 다친 데는 없으시죠? 무사히 끝나서 정말 다행이에요.", ["result.sayLose.priest"] = "…몸은 괜찮으세요? 너무 상심 말고 마을로 돌아가서 한 번 더 준비해요.",
            // 튜토리얼
            ["tut.clerk"] = "마르그리트 · 길드 접수원", ["tut.next"] = "다음  E", ["tut.ok"] = "알겠어요  E", ["tut.skip"] = "안내 건너뛰기  Esc",
            ["tut.1a"] = "화면 아래에 있는 게 당신의 손패예요.\n카드를 누르면 선택되고, 다시 누르면 취소돼요.",
            ["tut.1b"] = "카드 오른쪽 위에 적힌 숫자가 행동 코스트예요.\n이번 턴에는 코스트가 3이니 그 안에서 카드를 내야 해요.",
            ["tut.1c"] = "적을 누르면 그쪽을 노려요.\n카드 아래 큰 숫자가 위력이고요.",
            ["tut.1d"] = "오른쪽 위에 빛나는 속성 고리가 보이시나요?\n저기서 밝게 커진 속성의 카드를 쓰면 위력이 두 배가 돼요.",
            ["tut.1e"] = "동료들이 낸 카드는 다 같이 공개하기 전까진 알 수 없어요.\n그래서 미리 신호를 주고받는 게 중요해요.", ["tut.1f"] = "동료 이름 아래 띠가 신호예요.\n「화 체인 가자」면 화를 맞춰 봐요.", ["tut.1fChain"] = "동료 이름 아래에 뜨는 띠가 바로 신호예요.\n「{0} 속성 체인을 잇자」는 뜻이죠. 마침 손패에 {0} 카드가 있네요!", ["tut.1g"] = "낼 카드를 다 골랐다면 빨간색 확정 버튼을 누르세요.\n네 분 모두 확정을 누르면 카드가 동시에 펼쳐져요.",
            ["tut.2a"] = "방금 보셨죠? 저게 바로 호흡을 맞춘 체인 공격이에요.\n서로 다른 동료가 같은 속성의 카드를 내면 사슬처럼 이어지죠.", ["tut.2b"] = "두 명이면 1.2배, 세 명이면 1.4배, 네 명 모두 맞추면 무려 1.6배나 강해져요.\n단, 혼자서 낸 카드끼리는 이어지지 않으니 주의하세요.",
            ["tut.3a"] = "적의 머리 위에 뜬 표식은 다음 턴의 행동 예고예요.\n화살표가 「→ 나」로 되어 있다면 당신을 노리고 있다는 뜻이에요.", ["tut.3b"] = "붉은 띠는 전체 공격.\n큰 녀석은 <b>부위</b>를 부수면 그 수가 끊겨요.", ["tut.3c"] = "…후후, 기본적인 건 다 익히셨으니 이제 더 조언할 게 없네요.\n뒤에서 끝까지 지켜보고 있을게요. 힘내세요!",
            // 길드 보급
            ["supply.title"] = "길드 보급", ["supply.subtitle"] = "길드 증표로 보급 · 10장은 ★4 이상 1장 확정",
            ["supply.tokens"] = "길드 증표", ["supply.renown"] = "명성", ["supply.request"] = "보급 신청", ["supply.count"] = "{0}장 보급",
            ["supply.instructions"] = "수량을 고르고\n봉랍으로 확정하세요.\n\n겹치는 카드는\n명성으로 바뀝니다.", ["supply.chest"] = "보급 상자",
            ["supply.hint"] = "증표를 써서 보급 상자를 열어 보세요", ["supply.confirm"] = "보급\n확정", ["supply.pullLine"] = "{0}장 보급 · 길드 증표 {1}\n",
            ["supply.short"] = "길드 증표가 모자랍니다", ["supply.shortDetail"] = "길드 증표가 모자랍니다 ({0} / {1})", ["supply.guarantee"] = "★4 이상 1장 보장", ["supply.single"] = "보급 상자에서 카드 1장 지급",
            ["supply.guide"] = "보급 안내", ["supply.rates"] = "보급 확률", ["supply.pool"] = "{0}종 · 겹치면 명성으로", ["supply.receipt"] = "이번 보급 정산", ["supply.receiptEmpty"] = "아직 보급 내역이 없습니다",
            ["supply.newCard"] = "신규", ["supply.dup"] = "명성 +{0}", ["supply.summaryNew"] = "새 카드 {0}장", ["supply.summaryBoth"] = "새 카드 {0}장 · 명성 +{1}", ["supply.tenNote"] = "10장 보급 · ★4 이상 1장 확정",
            ["home.level"] = "Lv {0} · 명성 {1:N0}", ["home.record"] = " · 토벌 {0}승 {1}패", ["home.bestChain"] = " · 최대 {0}체인",             // 광장 (4인 협력)
            ["plaza.title"] = "파티 모집", ["plaza.subtitle"] = "최대 4명 · 빈자리는 AI 동료",
            ["plaza.hostTitle"] = "방 열기", ["plaza.hostDesc"] = "방을 열고 의뢰를 고릅니다.\n친구는 아래 주소로 들어옵니다.", ["plaza.myAddress"] = "내 주소", ["plaza.open"] = "방 열기",
            ["plaza.lan"] = "같은 네트워크에서 연결됩니다 · 포트 {0}",
            ["plaza.joinTitle"] = "참가하기", ["plaza.joinDesc"] = "호스트의 주소를 입력하세요\n예) 192.168.0.12", ["plaza.join"] = "참가", ["plaza.connecting"] = "연결 중…",
            ["plaza.board"] = "의뢰 게시판", ["plaza.hostPicks"] = "호스트가 의뢰를 고르는 중", ["plaza.youPick"] = "같이 갈 의뢰를 고르세요", ["plaza.party"] = "파티원", ["plaza.partySub"] = "전원 준비 완료 후 출발",
            ["plaza.seatEmpty"] = "비어 있음", ["plaza.seatAi"] = "AI 동료가 대신 출격", ["plaza.host"] = "호스트", ["plaza.you"] = "나", ["plaza.readyMark"] = "준비 완료", ["plaza.notReady"] = "준비 중",
            ["plaza.ready"] = "준비 완료", ["plaza.unready"] = "준비 취소", ["plaza.go"] = "출발", ["plaza.leave"] = "나가기", ["plaza.myJob"] = "내 직업 · {0}",
            ["plaza.address"] = "방 주소  {0}  ·  친구에게 알려 주세요", ["plaza.connected"] = "{0} 의 방에 들어왔습니다", ["plaza.waitHost"] = "호스트의 출발을 기다리는 중",
            ["plaza.needReady"] = "전원 준비 완료가 필요합니다", ["safety.recovered"] = "문제가 생겨 처음 화면으로 돌아왔습니다", ["plaza.versionMismatch"] = "서버와 버전이 다릅니다 · 서버 v{0} · 이 PC v{1}", ["plaza.noRoomYet"] = "아직 열린 방이 없어요", ["plaza.pickRoom"] = "방 코드를 입력하거나 아래 방을 고르세요", ["plaza.joinFailed"] = "연결하지 못했습니다 · {0}", ["plaza.hostFailed"] = "방을 열지 못했습니다 · {0}",
            ["plaza.rejected"] = "입장할 수 없습니다 · {0}", ["plaza.hostLeft"] = "호스트가 방을 닫았습니다", ["plaza.left"] = "{0} 님이 나갔습니다 · AI 동료가 이어서 싸웁니다", ["plaza.joined"] = "{0} 님이 들어왔습니다",
            ["plaza.deckProblem"] = "{0} · 덱 편성에서 채우기", ["plaza.humans"] = "모험가 {0}명 · AI {1}명",
            ["coop.jobTaken"] = "다른 모험가가 고른 직업입니다", ["plaza.entrySub"] = "최대 4명 · 빈자리는 AI 동료", ["plaza.hostNote"] = "호스트", ["plaza.joinNote"] = "주소 입력", ["plaza.toDesk"] = "접수대로", ["plaza.addressHint"] = "친구에게 알려 주세요", ["plaza.otherNet"] = "다른 네트워크", ["plaza.lanShort"] = "같은 네트워크에서 바로 연결됩니다", ["plaza.jobLater"] = "직업은 방에서 변경", ["plaza.joinHint"] = "호스트의 주소를 입력하세요", ["plaza.recentRoom"] = "{0}의 방", ["plaza.keyPick"] = "고르기", ["plaza.keyRecent"] = "최근 주소", ["plaza.keyDesk"] = "접수대", ["plaza.roomSub"] = "모험가 {0}명 · AI {1}명", ["plaza.roomSubAll"] = "모험가 {0}명 · 모두 준비 완료", ["plaza.quest"] = "의뢰", ["plaza.hostQuest"] = "호스트가 고른 의뢰", ["plaza.tell"] = "친구에게 알려 주세요", ["plaza.roomOf"] = "{0} 님의 방", ["plaza.rooms"] = "열린 방", ["plaza.joinNoteCode"] = "방 코드", ["plaza.codeNotFound"] = "「{0}」 코드로 열린 방이 없어요", ["steam.invite"] = "친구 초대", ["lobby.chatSlow"] = "말이 너무 빨라요. 잠깐 쉬었다 보내세요", ["steam.opening"] = "방을 여는 중…", ["steam.finding"] = "방을 찾는 중…", ["steam.joining"] = "방에 들어가는 중…", ["steam.otherVersion"] = "버전이 다른 방이에요", ["steam.inviteFailed"] = "스팀 오버레이를 열 수 없어요", ["plaza.needPlaza"] = "광장 서버에 연결되어 있지 않습니다", ["plaza.waitBand"] = "{0} 님의 출발을 기다리는 중", ["plaza.notReadyWho"] = "{0} 님이 아직 준비 중", ["plaza.aiWill"] = "AI 동료 · {0}", ["plaza.invite"] = "친구를 기다리는 중", ["plaza.aiSeat"] = "빈자리 · AI 동료", ["plaza.readyHint"] = "Space · 준비 완료", ["plaza.waiting"] = "준비 중…", ["plaza.keyJob"] = "직업", ["plaza.closeRoom"] = "방 닫기", ["plaza.questTitle"] = "파티 의뢰", ["plaza.pickThis"] = "이 의뢰로",
            ["coop.waitClock"] = "동료를 기다리는 중", ["coop.desync"] = "동기화가 어긋났습니다 · {0}턴 · 결과가 다를 수 있습니다", ["coop.timeout"] = "시간 종료 · 고른 카드를 그대로 냈습니다",
            ["coop.full"] = "방이 가득 찼습니다", ["coop.version"] = "게임 버전이 다릅니다", ["coop.badDeck"] = "덱이 10장이 아니거나 겹칩니다", ["coop.inBattle"] = "이미 전투 중인 방입니다",
            ["coop.noQuest"] = "의뢰를 먼저 고르세요", ["coop.noPlayers"] = "참가자가 없습니다", ["coop.lost"] = "연결이 끊어졌습니다", ["coop.hostOnly"] = "호스트만 할 수 있습니다",
            ["result.plaza"] = "광장으로", ["pause.leaveParty"] = "파티에서 나가기 · 접수대로",
            // 의뢰 접수 (접수대)
            ["counter.title"] = "의뢰 접수", ["counter.subtitle"] = "의뢰를 고르면 출격 준비로 넘어갑니다", ["counter.eyebrow"] = "QUEST COUNTER",
            ["counter.categories"] = "의뢰 분류", ["counter.cat.region"] = "지역 의뢰", ["counter.cat.regionSub"] = "세 지역 · 정찰과 소탕", ["counter.cat.boss"] = "기사 토벌", ["counter.cat.bossSub"] = "지역 보스 · 전리품 카드",
            ["counter.cat.dungeon"] = "재료 던전", ["counter.cat.dungeonSub"] = "경험치 · 골드 · 초급~상급", ["counter.cat.raid"] = "레이드", ["counter.cat.raidSub"] = "빙결룡 글라키에스", ["counter.progress"] = "{0} / {1}",
            ["counter.rank"] = "등급", ["counter.all"] = "전체", ["counter.unclearedOnly"] = "안 깬 것만", ["counter.count"] = "{0}건 · 깬 의뢰 {1}", ["counter.scrollHint"] = "휠 · 스크롤",
            ["counter.new"] = "NEW", ["counter.done"] = "완료 ✓", ["counter.locked"] = "잠김", ["counter.fastest"] = "최단 {0}턴", ["counter.after"] = "{0} 토벌 후", ["counter.coopRange"] = "협력 1~4명",
            ["counter.enemies"] = "적 {0}마리", ["counter.meta"] = "{0} · {1}웨이브 · 골드 {2:N0}", ["counter.metaBoss"] = "{0} · {1}웨이브 · 골드 {2:N0}", ["counter.drop"] = "전리품 카드", ["counter.dropFirst"] = "첫 토벌",
            ["counter.client"] = "의뢰인", ["counter.clientRegion"] = "{0} 촌장", ["counter.clientDungeon"] = "길드 자재부", ["counter.clientRaid"] = "길드 토벌대", ["counter.content"] = "의뢰 내용",
            ["counter.goal"] = "목표 · 적 무리", ["counter.waveLine"] = "{0}무리", ["counter.conditions"] = "조건", ["counter.condTime"] = "턴당 <b>{0}초</b> · 전원 전투 불능 시 실패",
            ["counter.condPrereq"] = "선행 조건 <b>{0}</b> 완료", ["counter.condNone"] = "선행 조건 없음", ["counter.recommended"] = "추천 속성", ["counter.vs"] = "{0}에 ×2",
            ["counter.record"] = "내 기록", ["counter.recordDone"] = "완료 · 최단 <b>{0}</b>", ["counter.turns"] = "{0}턴", ["counter.recordNone"] = "기록 없음", ["counter.partyAdvice"] = "파티원 추천: {0} 속성 덱",
            ["counter.rewards"] = "보수", ["counter.renown"] = "명성", ["counter.stampOpen"] = "접수\n가능", ["counter.stampDone"] = "완료", ["counter.stampLocked"] = "잠김",
            ["counter.accept"] = "수주", ["counter.party"] = "파티 모집 · 광장", ["counter.deck"] = "덱 편성", ["counter.acceptHint"] = "수주하면 출격 준비로", ["counter.regionLine"] = "의뢰 지역: {0}",
            ["counter.chipElement"] = "{0} 속성", ["counter.chipKnight"] = "{0} 속성 기사", ["counter.chipWaves"] = "{0}웨이브",
            ["counter.tip.normal"] = "{0} 구골이에요. <b>{1} 카드</b>를 챙기면 두 배로 들어가요. 체인 연습엔 딱이죠!", ["counter.tip.boss"] = "{0} 속성 기사예요. 3턴마다 전체 공격이 오니 그 턴엔 방어·회복을 맞추세요. <b>{1} 카드</b>가 잘 들어가요.",
            ["counter.tip.dungeon"] = "요정은 HP가 많지만 공격이 약해요. 공격 카드를 몰아서 빨리 끝내는 게 이득이에요.", ["counter.tip.raid"] = "빙결룡이에요. 부위를 먼저 부수면 패턴이 끊겨요. <b>풍 속성 카드</b>를 꼭 챙기세요.",
            ["counter.tip.locked"] = "이 의뢰는 아직이에요. 먼저 「{0}」을 끝내고 오세요.", ["counter.tip.done"] = "이미 끝낸 의뢰예요. 다시 받으면 보수를 또 받을 수 있어요.",
            ["setup.accepted"] = "수주한 의뢰", ["setup.change"] = "의뢰 바꾸기",
            // 공유 로비 (길드 앞 광장)
            ["lobby.eyebrow"] = "PLAZA", ["lobby.title"] = "길드 앞 광장", ["lobby.offline"] = "오프라인", ["lobby.online"] = "온라인 · {1}명 접속",
            ["lobby.players"] = "접속한 모험가", ["lobby.state.plaza"] = "광장", ["lobby.state.party"] = "파티 모집 중", ["lobby.state.battle"] = "전투 중",
            ["lobby.chatHint"] = "Enter · 채팅", ["lobby.chatCommands"] = "오프라인",
            ["lobby.sysWelcome"] = "<color=#E0B64A>· 브렌 마을에 왔습니다</color>", ["lobby.sysOffline"] = "<color=#E0B64A>· 오프라인 · 혼자 둘러보는 중</color>",
            ["lobby.poi.guild"] = "길드 홀", ["lobby.poi.board"] = "게시판", ["lobby.poi.supply"] = "보급소", ["lobby.poi.inn"] = "여관",
            ["lobby.prompt.guild"] = "접수대", ["lobby.prompt.board"] = "파티 모집", ["lobby.prompt.supply"] = "길드 보급", ["lobby.prompt.inn"] = "덱 편성", ["lobby.prompt.clerk"] = "말 걸기", ["lobby.prompt.talk"] = "말 걸기", ["lobby.offlineWhy"] = "오프라인 · 다시 연결하는 중",
            ["lobby.key.move"] = "이동", ["lobby.key.zoom"] = "확대", ["town.exitPrompt"] = "→ {0}", ["town.navDistance"] = "{0}m", ["lobby.key.run"] = "달리기", ["lobby.key.interact"] = "상호작용", ["lobby.key.chat"] = "채팅", ["lobby.key.players"] = "접속자", ["lobby.key.menu"] = "메뉴", ["lobby.key.map"] = "지도",
            ["lobby.map.title"] = "세계 지도", ["lobby.map.hint"] = "M · 닫기", ["lobby.menu.map"] = "세계 지도",
            ["lobby.map.log"] = "의뢰 일지", ["lobby.map.log.none"] = "받은 의뢰 없음", ["lobby.map.log.report"] = "보고", ["lobby.map.log.going"] = "진행 중", ["lobby.map.log.offer"] = "새 의뢰", ["lobby.map.eggs"] = "마을 이야기 {0} / {1}", ["lobby.map.chests"] = "상자 {0} / {1}",
            ["lobby.menu.title"] = "메뉴", ["lobby.menu.resume"] = "계속", ["lobby.menu.desk"] = "접수대", ["lobby.menu.settings"] = "설정", ["lobby.menu.toTitle"] = "타이틀로",
            ["lobby.tag"] = "{0} · Lv {1}", ["lobby.clerkSub"] = "길드 접수원", ["lobby.me"] = "나", ["desk.back"] = "◀ 광장",
            ["lobby.connecting"] = "연결하는 중…", ["lobby.sysOnline"] = "<color=#7CCF95>· 서버에 연결했습니다</color>", ["lobby.sysJoin"] = "<color=#E0B64A>· {0} 님이 광장에 들어왔습니다</color>",
            ["lobby.sysLeave"] = "<color=#E0B64A>· {0} 님이 나갔습니다</color>", ["lobby.sysLost"] = "<color=#E2735A>· 서버와 연결이 끊어졌습니다</color>", ["lobby.lost"] = "서버 연결이 끊어졌습니다",
            ["lobby.serverError"] = "서버 오류", ["settings.server"] = "광장 서버", ["settings.serverHint"] = "주소:포트",
            // 마을 (Core.Town)
            ["town.map.field"] = "성문 밖 들판", ["town.map.hall"] = "길드 홀 안", ["town.act.talk"] = "말 걸기", ["town.act.observe"] = "살펴보기", ["town.act.trade"] = "거래",
            ["town.act.haggle"] = "흥정", ["town.act.comfort"] = "위로", ["town.act.inquire"] = "탐문", ["town.act.spar"] = "대련", ["town.act.rest"] = "방에서 쉬기",
            ["town.rest.title"] = "방에서 쉬기", ["town.rest.sub"] = "쉬고 나면 시간이 흐르고, 대표가 바뀐다", ["town.rest.now"] = "지금 대표", ["town.rest.back"] = "그냥 나가기", ["town.rest.toast"] = "대표 · {0}",
            ["town.time.day"] = "낮", ["town.time.evening"] = "저녁", ["town.time.night"] = "밤",
            ["town.egg.cat"] = "노란 고양이", ["town.egg.compass"] = "광장의 나침반", ["town.egg.statue"] = "구골 동상", ["town.egg.oldsign"] = "옛 표지판", ["town.egg.altar"] = "숲 속 제단", ["town.egg.letter"] = "핍의 편지",
            ["town.egg.stele"] = "성터의 비석", ["town.egg.view"] = "고원의 전망", ["town.egg.poster"] = "길드 벽보", ["town.egg.cane"] = "새 지팡이", ["town.egg.ledger"] = "할리의 장부", ["town.egg.spring"] = "요정 샘",
            ["town.npc.clerk"] = "마르그리트", ["town.npc.harley"] = "할리", ["town.npc.olga"] = "올가", ["town.npc.pip"] = "핍", ["town.npc.born"] = "보른", ["town.npc.ines"] = "이네스",
            ["town.role.harley"] = "잡화 상인", ["town.role.olga"] = "촌장", ["town.role.pip"] = "동네 아이", ["town.role.born"] = "성문 문지기", ["town.role.ines"] = "사냥꾼",
            ["town.npc.cat"] = "노란 고양이", ["town.npc.compass"] = "나침반 문양", ["town.npc.statue"] = "구골 동상", ["town.npc.sign"] = "옛 표지판", ["town.npc.altar"] = "옛 제단", ["town.npc.letter"] = "편지",
            ["town.map.farm"] = "농가 길", ["town.map.forest"] = "숲길", ["town.map.fairy"] = "요정 숲", ["town.map.deep"] = "숲 깊은 곳", ["town.map.gate"] = "옛 관문",
            ["town.map.inn"] = "여관 안", ["town.map.supply"] = "보급소 안", ["town.map.smithy"] = "대장간 안", ["town.map.house"] = "핍의 집",
            ["town.npc.farmer"] = "테오", ["town.npc.guard"] = "말로", ["town.npc.innkeeper"] = "베르타", ["town.npc.shopkeeper"] = "니나", ["town.npc.smith"] = "그레그",
            ["town.role.farmer"] = "농부", ["town.role.guard"] = "토벌대원", ["town.role.innkeeper"] = "여관 주인", ["town.role.shopkeeper"] = "보급소 점원", ["town.role.smith"] = "대장장이",
            ["town.map.pass"] = "산길", ["town.map.ruins"] = "옛 성터", ["town.map.summit"] = "제단 고원", ["town.map.alley"] = "뒷골목", ["town.map.olgahouse"] = "올가의 집", ["town.map.storehouse"] = "할리 창고", ["town.map.hill"] = "언덕길", ["town.map.spring"] = "요정 샘",
            ["town.npc.hermit"] = "로완", ["town.npc.scholar"] = "엘리아스", ["town.npc.hunter"] = "브람",
            ["town.role.hermit"] = "은둔자", ["town.role.scholar"] = "학자", ["town.role.hunter"] = "사냥꾼",
            ["town.npc.stele"] = "비석", ["town.npc.view"] = "전망", ["town.npc.poster"] = "벽보", ["town.npc.cane"] = "지팡이", ["town.npc.ledger"] = "장부", ["town.npc.spring"] = "샘",
            ["lobby.poi.raid"] = "제단 고원", ["lobby.prompt.raid"] = "레이드",
            ["lobby.poi.dungeon"] = "요정 숲 입구", ["lobby.poi.boss"] = "옛 관문",
            ["lobby.prompt.stairs"] = "2층 · 숙소", ["town.toast.stairs"] = "2층은 숙소 · 지금은 닫혀 있다", ["lobby.prompt.dungeon"] = "재료 던전", ["lobby.prompt.boss"] = "기사 토벌", ["lobby.prompt.deck"] = "덱 편성", ["lobby.prompt.chest"] = "보급 상자", ["lobby.prompt.forge"] = "카드 강화",
            ["quest.spar"] = "대련 · {0}", ["quest.sparDesc"] = "마을 사람과 대련. 한 무리, 전체 공격 없음. 이기면 골드와 재료를 조금.", ["enemy.sparHit"] = "대련 일격",
            ["town.prompt.chest"] = "상자 열기", ["town.prompt.look"] = "살펴보기", ["town.list.hint"] = "↑↓ Enter · 숫자 · Esc 닫기", ["town.list.only"] = "{0}만", ["town.list.hero"] = "대표 행동",
            ["town.dialog.hint"] = "E 다음 · Tab 기록 · Esc 그만", ["town.dialog.choose"] = "↑↓ Enter · 숫자로 고르기",
            ["town.dialog.log"] = "기록", ["town.dialog.auto"] = "자동", ["town.dialog.autoOn"] = "자동 진행 켬", ["town.dialog.autoOff"] = "자동 진행 끔", ["town.dialog.logTitle"] = "지난 대사", ["town.dialog.logHint"] = "Tab · 닫기",
            ["town.toast.chest"] = "상자 · {0}", ["town.toast.nothing"] = "비어 있습니다", ["town.toast.accepted"] = "의뢰 수락 · {0}", ["town.toast.reported"] = "의뢰 완료 · {0} · {1}",
            ["town.toast.story"] = "올가가 할 말이 있는 것 같다", ["town.toast.got"] = "{0}", ["town.toast.needMat"] = "강화 재료가 {0}개 필요해요", ["town.toast.hint"] = "어딘가 반짝이는 곳이 생겼다", ["town.toast.trade"] = "거래 · {0}",
        };
    }
}
