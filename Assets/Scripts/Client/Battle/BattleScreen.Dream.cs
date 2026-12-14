using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Profile;
using ChainKnights.Core.Text;
using ChainKnights.Core.Town;
using UnityEngine;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 꿈 (새 게임의 맨 앞, Docs/설계_꿈.md). 언젠가의 겨울, 넷이 한 파티로 빙결룡 글라키에스와 싸운다.
    /// 턴 머리마다 넷이 주고받는 대화(BattleScreen.DreamTalk) 뒤에, 동료가 한마디씩 손패 · 코스트 · 속성 · 부위 · 신호 · 예고를 짚는 안내가 이어진다.
    /// 3턴의 브레스에서 하얗게 끊기고, 「누구의 아침으로」(지금의 아침)로 넘어간다. 대사 키는 dream.* (StoryStrings).
    /// </summary>
    public sealed partial class BattleScreen
    {
        private bool dreamActive;
        private const int DreamTurns = 3;

        private bool DreamActive => dreamActive && coop == null;

        private static QuestDef DreamQuest => new QuestDef
        {
            Id = "dream", Kind = QuestKind.Raid, RankKey = "rank.gold", IsBoss = true,
            NameFn = () => L.T("dream.title"), DescriptionFn = () => L.T("dream.detail"),
            Background = "Backgrounds/bg_raid_ice_cave", Music = "bgm_raid", TurnGoal = 12,
            // 꿈 전용 보스 (BattleScreen.DreamBoss). 진짜 레이드는 빙결룡 글라키에스 그대로
            Waves = () => new[] { (IReadOnlyList<EnemySetup>)new[] { Encounters.WhiteKing() } },
            Reward = new QuestReward(),
        };

        /// <summary>새 게임 · 체험의 첫 화면. 꿈 전투를 연다 (화면 전환 카드: RAID · 빙결룡 글라키에스 · 언젠가의 겨울).</summary>
        private void BeginDream()
        {
            dreamActive = true;
            dreamIntroDone = false;
            brokenShown.Clear();
            myJob = Job.Warrior;
            Me = 0;
            quest = DreamQuest;
            var jobs = new[] { Job.Warrior, Job.Guardian, Job.Mage, Job.Priest };
            var arthurs = jobs.Select(job =>
            {
                var deck = DreamDeck(job);
                return new ArthurSetup
                {
                    Name = Ui.CharacterName(job),
                    Job = job,
                    MaxHp = ArthurStats.MaxHp(job, deck),
                    PhysicalDefense = ArthurStats.Defense(job, deck),
                    MagicDefense = ArthurStats.Defense(job, deck),
                    Deck = deck,
                };
            }).ToList();
            var waves = quest.Waves();
            LaunchBattle(new BattleSetup
            {
                Arthurs = arthurs,
                Enemies = waves[0],
                NextWaves = new List<IReadOnlyList<EnemySetup>>(),
                Random = new SeededBattleRandom(System.Environment.TickCount),
                // 1턴에 동료 신호와 같은 속성이 손에 있어 체인이 반드시 한 번 이어진다.
                // 덱을 섞지 않아 맨 앞의 풍 카드가 손에 들어오고, 첫 체인도 풍(빙결룡에 ×2)이 된다
                OpeningChain = true,
                ShuffleDecks = false,
                // 꿈에선 아무도 쓰러지지 않는다 (브레스를 맞고도 1은 남는다)
                ArthurHpFloor = 1,
            });
        }

        /// <summary>
        /// 꿈 속 덱 (섞지 않는다, 위에서부터 뽑는다): 맨 앞에 풍 공격 카드 셋 (제 직업 것 먼저, 모자라면 다른 직업 것),
        /// 그 뒤는 그 직업의 카드 중 성이 높은 것. 모두 최대 레벨, 3턴 안에 쓰도록 코스트 3 이하. 모자라면 공용 카드로.
        /// </summary>
        private static List<DeckCard> DreamDeck(Job job)
        {
            var pool = CardCatalog.All.Where(c => c.Job == job && c.Cost <= 3)
                .OrderByDescending(c => c.Rarity).ThenByDescending(c => c.Cost).ToList();
            var picked = new List<CardDefinition>();
            void Add(IEnumerable<CardDefinition> cards)
            {
                foreach (var card in cards)
                {
                    if (picked.Count >= BattleRules.DeckSize)
                        return;
                    if (!picked.Any(p => p.NameKo == card.NameKo))
                        picked.Add(card);
                }
            }
            bool Attack(CardDefinition c) => c.Category == SkillCategory.Physical || c.Category == SkillCategory.Magic;
            // 직접 조작하는 가렌은 1턴 손패가 종류별 한 장씩: 공격(풍) · 버프(풍) · 방어 · 회복 · 방해(풍).
            // 안내가 한 장씩 짚으며 카드 종류를 알려 준다 (DreamTips). 풍이 셋이라 개막 체인도 풍
            if (job == Job.Warrior)
                Add(DreamTutorialHand.Select(CardCatalog.Get).Where(c => c != null));
            var wind = CardCatalog.All.Where(c => c.Element == Element.Wind && c.Cost <= 3 && Attack(c))
                .OrderBy(c => c.Job == job ? 0 : 1).ThenBy(c => c.Cost).ThenByDescending(c => c.Rarity);
            Add(wind.Take(3));
            // 남은 칸은 성 높은 제 직업 카드
            Add(pool);
            Add(CardCatalog.All.Where(c => c.Job == Job.None && c.Cost <= 3).OrderByDescending(c => c.Rarity));
            Add(StarterDecks.For(job).Select(d => CardCatalog.Get(d.CardId)));
            return picked.Select(c => new DeckCard(c.Id, c.MaxLevel)).ToList();
        }

        /// <summary>
        /// 꿈 3턴 (손패를 그리기 전): 넷 모두에게 풍 카드를 쥐어 준다. 그리기 뒤에는 이샤가 풍 체인 신호를 보내고 둘은 그대로 따른다.
        /// 내가 풍을 내면 넷 체인 → 컷인 → 브레스 → 하얗게.
        /// </summary>
        private void DreamTurnArrange()
        {
            if (!DreamActive || session.Turn != DreamTurns)
                return;
            session.ArrangeChain(Element.Wind);
        }

        private void DreamTurnSignal()
        {
            if (!DreamActive || session.Turn != DreamTurns)
                return;
            int caller = Enumerable.Range(0, session.Arthurs.Count).FirstOrDefault(i => i != Me && session.Arthurs[i].Job == Job.Guardian);
            if (caller == Me)
                return;
            aiSignalAt[caller] = -1;
            Signal(caller, SignalKind.Chain, Element.Wind);
            // 신호를 보낸 이샤 자신도 따르게, 내(Me) 부탁으로 넘긴다 (AI는 제 신호를 부탁으로 듣지 않는다)
            var call = new BattleSignal(Me, SignalKind.Chain, Element.Wind);
            for (int i = 0; i < session.Arthurs.Count; i++)
                if (i != Me)
                    aiHeed[i] = call;
        }

        /// <summary>가렌의 1턴 손패 (카드 번호): 바람 쌍검 · 바람결 호각 · 성에 방패 · 햇살 약초 · 돌풍 족쇄.</summary>
        private static readonly int[] DreamTutorialHand = { 81, 77, 39, 131, 106 };

        /// <summary>꿈 속 안내 (턴마다). 말하는 사람은 동료 넷.</summary>
        private void DreamTips(int turn)
        {
            switch (turn)
            {
                case 1:
                    tutorialQueue.Enqueue(new Tip { Speaker = Job.Priest, Text = L.T("dream.tut.hand"), AnchorX = 0.5f, AnchorY = 0, X = -80, Y = 560, Highlight = "Hand" });
                    // 카드 종류: 이번 턴에 쓸 공격 · 버프만. 방어 · 회복 · 방해는 맞기 시작하는 2턴에
                    tutorialQueue.Enqueue(new Tip { Speaker = Job.Warrior, Text = L.T("dream.tut.kind.physical"), AnchorX = 0.5f, AnchorY = 0, X = -80, Y = 560, HandKind = SkillCategory.Physical });
                    tutorialQueue.Enqueue(new Tip { Speaker = Job.Mage, Text = L.T("dream.tut.kind.support"), AnchorX = 0.5f, AnchorY = 0, X = -80, Y = 560, HandKind = SkillCategory.Support });
                    tutorialQueue.Enqueue(new Tip { Speaker = Job.Guardian, Text = L.T("dream.tut.cost"), AnchorX = 0.5f, AnchorY = 0, X = -80, Y = 560, Highlight = "Hand" });
                    tutorialQueue.Enqueue(new Tip { Speaker = Job.Mage, Text = L.T("dream.tut.element"), AnchorX = 1, AnchorY = 1, X = -560, Y = -330, Highlight = "ElementWheel" });
                    tutorialQueue.Enqueue(new Tip { Speaker = Job.Warrior, Text = L.T("dream.tut.part"), AnchorX = 0.5f, AnchorY = 1, X = 0, Y = -600, Highlight = "Enemies" });
                    tutorialQueue.Enqueue(new Tip { Speaker = Job.Guardian, Text = L.T("dream.tut.signal"), AnchorX = 1, AnchorY = 0, X = -560, Y = 400, Highlight = "Controls/Actions/SignalArea" });
                    var element = session?.OpeningChainElement;
                    tutorialQueue.Enqueue(new Tip
                    {
                        Speaker = Job.Priest, AnchorX = 1, AnchorY = 0, X = -560, Y = 400, Highlight = "Controls/Actions/SignalArea",
                        Text = element.HasValue ? L.F("dream.tut.chainSignal", CardText.ElementName(element.Value)) : L.T("dream.tut.signal2"),
                    });
                    tutorialQueue.Enqueue(new Tip { Speaker = Job.Warrior, Text = L.T("dream.tut.confirm"), AnchorX = 1, AnchorY = 0, X = -520, Y = 330, Highlight = "Controls/Actions/Confirm" });
                    break;
                case 2:
                    tutorialQueue.Enqueue(new Tip { Speaker = Job.Guardian, Text = L.T("dream.tut.intent"), AnchorX = 0.5f, AnchorY = 1, X = 0, Y = -600, Highlight = "Enemies" });
                    tutorialQueue.Enqueue(new Tip { Speaker = Job.Guardian, Text = L.T("dream.tut.kind.defense"), AnchorX = 0.5f, AnchorY = 0, X = -80, Y = 560, HandKind = SkillCategory.Defense });
                    tutorialQueue.Enqueue(new Tip { Speaker = Job.Priest, Text = L.T("dream.tut.kind.heal"), AnchorX = 0.5f, AnchorY = 0, X = -80, Y = 560, HandKind = SkillCategory.Heal });
                    tutorialQueue.Enqueue(new Tip { Speaker = Job.Mage, Text = L.T("dream.tut.kind.hinder"), AnchorX = 0.5f, AnchorY = 0, X = -80, Y = 560, HandKind = SkillCategory.Hinder });
                    break;
                case 3:
                    tutorialQueue.Enqueue(new Tip { Speaker = Job.Priest, Text = L.T("dream.tut.rules"), AnchorX = 0.5f, AnchorY = 0, X = -80, Y = 560 });
                    tutorialQueue.Enqueue(new Tip { Speaker = Job.Guardian, Text = L.T("dream.tut.fourChain"), AnchorX = 0.5f, AnchorY = 0, X = -80, Y = 560, Highlight = "Hand" });
                    break;
            }
        }

        /// <summary>
        /// 꿈이 끊긴다: 3턴 처리(브레스)가 끝났거나, 전투가 끝났거나, 일시정지에서 그만둘 때.
        /// 하얗게 덮이고 → 깨어나는 글 → 누구의 아침으로.
        /// </summary>
        private IEnumerator WakeFromDream()
        {
            dreamActive = false;
            tutorialActive = false;
            tutorialHold = false;
            CloseRules();
            var white = Ui.Rect(overlayLayer, "Whiteout").gameObject.AddComponent<Image>();
            white.color = new Color(1, 1, 1, 0);
            white.rectTransform.Fill(inset: -200);
            Sound.Play("sfx_cutin", "sfx_button", 0.8f);
            yield return Tween(0.9f, t => white.color = new Color(0.94f, 0.97f, 1f, t * t));
            yield return new WaitForSecondsRealtime(0.5f);
            // 하얀 왕이 남기는 말 (하얀 화면 위)
            if (session != null && session.Enemies.Count == 1 && session.Enemies[0].Art == Encounters.WhiteKingArt)
                yield return DreamBossLastWords(white.transform);
            EndDream();
        }

        /// <summary>꿈을 걷고 깨어나는 글. 일시정지에서 그만두기로도 여기로 온다.</summary>
        private void EndDream()
        {
            dreamActive = false;
            quest = null;
            TownProgress.Set(profile, "pro:dream");
            ClearScreens();
            ApplyBackground("Backgrounds/bg_title");
            Sound.Music("bgm_title");
            var lines = Enumerable.Range(1, 4).Select(i => L.T("dream.wake." + i)).Where(s => s.Length > 0).ToArray();
            ShowProse(lines, ShowProloguePick);
        }
    }
}
