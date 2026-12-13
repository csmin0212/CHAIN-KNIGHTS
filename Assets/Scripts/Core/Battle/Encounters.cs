using System.Collections.Generic;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Text;

namespace ChainKnights.Core.Battle
{
    public enum RaidDifficulty
    {
        Medium,
        Hard,
        Extreme,
    }

    /// <summary>적 구성. 수치는 기획서 7장 "몬스터"를 따른다.</summary>
    public static class Encounters
    {
        private static readonly Dictionary<Element, string> ElementNames = new Dictionary<Element, string>
        {
            { Element.Fire, "화" },
            { Element.Ice, "빙" },
            { Element.Wind, "풍" },
            { Element.Light, "광" },
            { Element.Dark, "암" },
        };

        /// <summary>노멀 퀘스트 잡몹. HP 2,000~4,000, 단일 공격 300~500.</summary>
        public static EnemySetup Golem(Element element, int maxHp = 3000, int power = 400)
        {
            var bite = EnemyAction.Attack(L.T("enemy.golemHit"), StatType.Physical, power);
            return new EnemySetup
            {
                Name = L.F("enemy.golem", CardText.ElementName(element)),
                Element = element,
                MaxHp = maxHp,
                Brain = new PatternBrain(_ => new[] { bite }),
            };
        }

        /// <summary>시작의 대지 첫 웨이브: 화·풍 구골 3마리.</summary>
        public static IReadOnlyList<EnemySetup> GolemPack()
        {
            return new[] { Golem(Element.Fire), Golem(Element.Wind), Golem(Element.Fire) };
        }

        /// <summary>지역 기사 보스. 매 턴 단일 강공, 3턴마다 전체 공격(단일의 2/3). HP 3.6만~6만, 공격 1,300~1,900, 방어 80~120.</summary>
        public static EnemySetup Knight(string name, Element element, int maxHp, int power, string singleName, string allName, int defense = 50, string art = null)
        {
            var single = EnemyAction.Attack(singleName, StatType.Physical, power);
            var all = EnemyAction.Attack(allName, StatType.Physical, power * 2 / 3, targetsAll: true);
            return new EnemySetup
            {
                Name = L.F("enemy.knight", name),
                Element = element,
                MaxHp = maxHp,
                PhysicalDefense = defense,
                MagicDefense = defense,
                Brain = new PatternBrain(turn => turn % 3 == 0 ? new[] { all } : new[] { single }),
                Art = art,
            };
        }

        /// <summary>마을 사람과의 대련 상대. 기사처럼 치지만 약하고, 전체 공격은 없다. art는 그 사람의 전신 그림.</summary>
        public static EnemySetup Sparring(string name, Element element, int maxHp, int power, string art = null)
        {
            var hit = EnemyAction.Attack(L.T("enemy.sparHit"), StatType.Physical, power);
            return new EnemySetup
            {
                Name = name,
                Element = element,
                MaxHp = maxHp,
                PhysicalDefense = 30,
                MagicDefense = 30,
                Brain = new PatternBrain(_ => new[] { hit }),
                Art = art,
            };
        }

        /// <summary>재료 던전 요정. HP가 높고 공격이 약하다.</summary>
        public static EnemySetup Fairy(string name, Element element, int maxHp, int power, string art = "Enemies/enemy_chiari_fairy")
        {
            var tap = EnemyAction.Attack(L.T("enemy.fairyHit"), StatType.Magic, power);
            return new EnemySetup { Name = name, Element = element, MaxHp = maxHp, Brain = new PatternBrain(_ => new[] { tap }), Art = art };
        }

        /// <summary>
        /// 레이드 보스 빙결룡 글라키에스. 중급은 본체와 얼음 발톱, 상급부터 서리 날개가 붙는다.
        /// 발톱과 날개는 풍 150%, 화 25%, 빙·광·암 50%를 받는다.
        /// </summary>
        /// <param name="dream">새 게임 맨 앞의 꿈: 날개까지 붙은 상급의 몸에 중급의 공격 (3턴 동안 보여 주기만 한다).</param>
        public static EnemySetup Glacies(RaidDifficulty difficulty, bool dream = false)
        {
            int bodyHp, clawHp, wingHp, frostBolt, breath, claw;
            switch (difficulty)
            {
                case RaidDifficulty.Hard:
                    bodyHp = 130000; clawHp = 40000; wingHp = 40000; frostBolt = 2600; breath = 3600; claw = 2200;
                    break;
                case RaidDifficulty.Extreme:
                    bodyHp = 220000; clawHp = 70000; wingHp = 70000; frostBolt = 2600; breath = 3600; claw = 2800;
                    break;
                default:
                    bodyHp = 48000; clawHp = 15000; wingHp = 0; frostBolt = 1100; breath = 1700; claw = 1000;
                    break;
            }
            if (dream)
            {
                frostBolt = 1100;
                breath = 1700;
                claw = 1000;
            }

            var partMultipliers = new Dictionary<Element, double>
            {
                { Element.Wind, 1.5 },
                { Element.Fire, 0.25 },
                { Element.Ice, 0.5 },
                { Element.Light, 0.5 },
                { Element.Dark, 0.5 },
            };
            var parts = new List<PartSetup> { new PartSetup { Name = L.T("enemy.claw"), MaxHp = clawHp, ElementMultipliers = partMultipliers } };
            bool hasWing = wingHp > 0;
            if (hasWing)
                parts.Add(new PartSetup { Name = L.T("enemy.wing"), MaxHp = wingHp, ElementMultipliers = partMultipliers });

            var frostBoltAction = EnemyAction.Attack(L.T("enemy.frostBolt"), StatType.Magic, frostBolt);
            var breathAction = EnemyAction.Attack(L.T("enemy.breath"), StatType.Magic, breath, targetsAll: true);
            var clawAction = EnemyAction.Attack(L.T("enemy.clawStrike"), StatType.Physical, claw, sourcePart: 0);
            // 날개의 강화는 다음 턴까지 남아서 발톱 찍기가 2배가 된다.
            var wingAction = EnemyAction.PowerUp(L.T("enemy.wingBeat"), StatType.Physical, claw, turns: 2, sourcePart: 1);

            var brain = new PatternBrain(turn =>
            {
                var actions = new List<EnemyAction> { frostBoltAction };
                if (turn % 3 == 0)
                    actions.Add(breathAction);
                if (hasWing && turn % 2 == 0)
                    actions.Add(wingAction);
                actions.Add(clawAction);
                return actions;
            });

            return new EnemySetup
            {
                Name = L.T("enemy.glacies"),
                Element = Element.Ice,
                MaxHp = bodyHp,
                Parts = parts,
                Brain = brain,
            };
        }

        /// <summary>하얀 왕 그림 키. 클라이언트는 이 그림이면 왕 + 떠 있는 결정 둘로 늘어놓는다.</summary>
        public const string WhiteKingArt = "Enemies/boss_whiteking_body";

        /// <summary>
        /// 꿈 전용 보스 하얀 왕 (Docs/설계_꿈.md). 눈보라 속 얼음 왕관의 거인, 양옆에 결정 둘이 떠 있다.
        /// 창의 결정(부위 0)이 서리 창을 쏘고, 숨의 결정(부위 1)이 2턴에 숨을 모아 3턴의 흰 숨(전원)을 키운다.
        /// 결정은 풍 150%, 화 25%, 빙 · 광 · 암 50%. 창의 결정은 한두 번 노리면 깨지게 낮다 (안내가 「결정부터」라고 한다).
        /// </summary>
        public static EnemySetup WhiteKing()
        {
            var crystal = new Dictionary<Element, double>
            {
                { Element.Wind, 1.5 },
                { Element.Fire, 0.25 },
                { Element.Ice, 0.5 },
                { Element.Light, 0.5 },
                { Element.Dark, 0.5 },
            };
            var parts = new List<PartSetup>
            {
                new PartSetup { Name = L.T("enemy.spearCrystal"), MaxHp = 9000, ElementMultipliers = crystal },
                new PartSetup { Name = L.T("enemy.breathCrystal"), MaxHp = 16000, ElementMultipliers = crystal },
            };
            var spear = EnemyAction.Attack(L.T("enemy.frostSpear"), StatType.Magic, 1000, sourcePart: 0);
            var blade = EnemyAction.Attack(L.T("enemy.kingBlade"), StatType.Physical, 1100);
            var gather = EnemyAction.PowerUp(L.T("enemy.gatherBreath"), StatType.Magic, 600, turns: 2, sourcePart: 1);
            var breath = EnemyAction.Attack(L.T("enemy.whiteBreath"), StatType.Magic, 1700, targetsAll: true);
            var brain = new PatternBrain(turn =>
            {
                switch (turn % 3)
                {
                    case 1: return new[] { spear, blade };
                    case 2: return new[] { gather, spear };
                    default: return new[] { breath };
                }
            });
            return new EnemySetup
            {
                Name = L.T("enemy.whiteKing"),
                Element = Element.Ice,
                MaxHp = 130000,
                PhysicalDefense = 60,
                MagicDefense = 60,
                Parts = parts,
                Brain = brain,
                Art = WhiteKingArt,
            };
        }
    }

    /// <summary>처음 시작할 때 받는 카드로 직업별 덱을 짠다.</summary>
    public static class StarterDecks
    {
        /// <summary>
        /// 내 직업의 스타터 카드를 먼저 넣고(각성), 남는 칸은 공용 카드와 다른 직업의 스타터 카드로 채운다.
        /// maxLevel이 true면 카드를 최대 레벨로 넣는다 (테스트 플레이용).
        /// </summary>
        public static List<DeckCard> For(Job job, bool maxLevel = false)
        {
            var picked = new List<CardDefinition>();
            void AddFrom(IEnumerable<CardDefinition> cards)
            {
                foreach (var card in cards)
                {
                    if (picked.Count >= BattleRules.DeckSize)
                        return;
                    if (!picked.Exists(c => c.NameKo == card.NameKo))
                        picked.Add(card);
                }
            }

            var starters = new List<CardDefinition>(CardCatalog.StarterCards);
            // 높은 성, 높은 코스트부터 넣어서 덱의 화력을 챙긴다.
            starters.Sort((a, b) => b.Rarity != a.Rarity ? b.Rarity.CompareTo(a.Rarity) : b.Cost.CompareTo(a.Cost));
            AddFrom(starters.FindAll(c => c.Job == job));
            AddFrom(starters.FindAll(c => c.Job == Job.None));
            AddFrom(starters);

            return picked.ConvertAll(c => new DeckCard(c.Id, maxLevel ? c.MaxLevel : 1));
        }
    }
}
