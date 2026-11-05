using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;

namespace ChainKnights.Core.Profile
{
    /// <summary>가진 카드 한 종류. 같은 카드를 또 얻으면 Copies만 늘고, 그만큼 명성으로 바뀐다.</summary>
    [Serializable]
    public sealed class OwnedCard
    {
        public int CardId;
        public int Level = 1;
        public int Copies = 1;
    }

    /// <summary>직업 하나의 덱 (카드 번호 목록, 최대 10장).</summary>
    [Serializable]
    public sealed class JobDeck
    {
        public Job Job;
        public List<int> CardIds = new List<int>();
    }

    /// <summary>
    /// 플레이어 한 명의 저장 데이터. 필드는 저장 형식(JSON) 그대로라 공개 필드로 둔다.
    /// 지금은 기기에 저장하고, 서버가 생기면 서버가 같은 형식을 들고 있는다.
    /// </summary>
    [Serializable]
    public sealed class PlayerProfile
    {
        public const int Version = 1;
        public static readonly Job[] Jobs = { Job.Warrior, Job.Guardian, Job.Mage, Job.Priest };

        public int SaveVersion = Version;
        public string Name = "모험가";
        /// <summary>혼자 출격할 때 내가 직접 조작하는 직업.</summary>
        public Job MainJob = Job.Warrior;
        public int AdventurerLevel = 1;
        public int Renown;
        public int Gold;
        /// <summary>길드 증표 (카드 뽑기).</summary>
        public int Tokens;
        /// <summary>강화 재료.</summary>
        public int Materials;
        public List<OwnedCard> Cards = new List<OwnedCard>();
        public List<JobDeck> Decks = new List<JobDeck>();
        /// <summary>깬 퀘스트 번호 (QuestCatalog의 Id).</summary>
        public List<string> ClearedQuests = new List<string>();
        /// <summary>마을 진행 표식 (의뢰 수락·보고, 연 상자, 이스터에그, 힌트). Core.Town.TownProgress가 읽고 쓴다.</summary>
        public List<string> TownFlags = new List<string>();
        /// <summary>여관에서 쉰 횟수 (마을 시간대를 한 칸 돌린다).</summary>
        public int RestCount;

        public bool HasCleared(string questId) => ClearedQuests.Contains(questId);

        // 기록 (접수대 등록증과 타이틀에 보여준다)
        public int BattlesWon;
        public int BattlesLost;
        public int BestChain;
        public long TotalDamage;
        /// <summary>가장 빨리 깬 턴 수 (퀘스트 번호별). 0이면 기록 없음.</summary>
        public List<string> FastestQuestIds = new List<string>();
        public List<int> FastestTurns = new List<int>();

        /// <summary>전투가 끝났을 때 기록을 갱신한다. 신기록이면 (항목, 값) 목록을 돌려준다.</summary>
        public List<(string name, string value)> RecordBattle(string questId, bool victory, int turns, int bestChain, long damage)
        {
            var news = new List<(string, string)>();
            if (victory) BattlesWon++; else BattlesLost++;
            TotalDamage += damage;
            if (bestChain > BestChain)
            {
                BestChain = bestChain;
                if (bestChain >= 2)
                    news.Add(("최대 체인", $"{bestChain} CHAIN"));
            }
            if (victory)
            {
                int index = FastestQuestIds.IndexOf(questId);
                if (index < 0)
                {
                    FastestQuestIds.Add(questId);
                    FastestTurns.Add(turns);
                }
                else if (turns < FastestTurns[index])
                {
                    FastestTurns[index] = turns;
                    news.Add(("최단 턴", $"{turns}턴"));
                }
            }
            return news;
        }

        public int FastestFor(string questId)
        {
            int index = FastestQuestIds.IndexOf(questId);
            return index < 0 ? 0 : FastestTurns[index];
        }

        /// <summary>카드를 얻는다. 이미 가졌으면 장수만 늘고 false.</summary>
        public bool AddCard(int cardId)
        {
            var owned = Find(cardId);
            if (owned != null)
            {
                owned.Copies++;
                return false;
            }
            Cards.Add(new OwnedCard { CardId = cardId });
            return true;
        }

        /// <summary>
        /// 퀘스트를 깬 보상을 넣는다. 보스 카드는 처음 깰 때만, 이미 가졌으면 명성으로.
        /// 결과 화면이 보여줄 (이름, 양) 목록을 돌려준다.
        /// </summary>
        public List<(string name, string amount)> ApplyReward(QuestDef quest)
        {
            var lines = new List<(string, string)>();
            var reward = quest.Reward;
            bool first = !HasCleared(quest.Id);
            if (reward.Gold > 0) { Gold += reward.Gold; lines.Add(("골드", $"+{reward.Gold:N0}")); }
            if (reward.Materials > 0) { Materials += reward.Materials; lines.Add(("강화 재료", $"+{reward.Materials}")); }
            if (reward.Tokens > 0) { Tokens += reward.Tokens; lines.Add(("길드 증표", $"+{reward.Tokens}")); }
            int renown = first ? reward.Renown : reward.Renown / 2;
            if (renown > 0) { Renown += renown; lines.Add(("명성", $"+{renown}")); }
            if (reward.DropCardId > 0 && first)
            {
                var card = CardCatalog.Get(reward.DropCardId);
                if (AddCard(reward.DropCardId))
                    lines.Add((card.NameKo, "카드 획득"));
                else
                {
                    int bonus = GuildSupply.RenownFor(card.Rarity);
                    Renown += bonus;
                    lines.Add((card.NameKo, $"중복 · 명성 +{bonus}"));
                }
            }
            if (first)
                ClearedQuests.Add(quest.Id);
            AdventurerLevel = 1 + Renown / 500;
            return lines;
        }

        /// <summary>
        /// 처음 시작하는 플레이어: 스타터 카드 전부와 직업별 시작 덱.
        /// 스타터 카드는 아직 강화 화면이 없어서 최대 레벨로 준다 (전투 밸런스도 이 기준).
        /// </summary>
        public static PlayerProfile CreateNew()
        {
            var profile = new PlayerProfile { Gold = 5000, Tokens = 10, Materials = 20 };
            foreach (var card in CardCatalog.StarterCards)
                profile.Cards.Add(new OwnedCard { CardId = card.Id, Level = card.MaxLevel });
            foreach (var job in Jobs)
                profile.Decks.Add(new JobDeck { Job = job, CardIds = StarterDecks.For(job).Select(c => c.CardId).ToList() });
            return profile;
        }

        public OwnedCard Find(int cardId) => Cards.Find(c => c.CardId == cardId);

        public bool Owns(int cardId) => Find(cardId) != null;

        public JobDeck DeckFor(Job job)
        {
            var deck = Decks.Find(d => d.Job == job);
            if (deck == null)
            {
                deck = new JobDeck { Job = job };
                Decks.Add(deck);
            }
            return deck;
        }

        /// <summary>전투에 넘길 덱 (카드 번호와 지금 레벨).</summary>
        public List<DeckCard> BattleDeck(Job job)
        {
            return DeckFor(job).CardIds.Select(id => new DeckCard(id, Find(id)?.Level ?? 1)).ToList();
        }

        /// <summary>
        /// 불러온 데이터를 바로잡는다: 없는 카드 번호, 가지지 않은 카드, 빠진 직업 덱, 범위를 벗어난 레벨.
        /// 저장 파일을 손으로 고쳤거나 카드 목록이 바뀌어도 게임이 멈추지 않게 한다.
        /// </summary>
        public void Repair()
        {
            Cards.RemoveAll(c => !CardCatalog.TryGet(c.CardId, out _));
            foreach (var card in Cards)
            {
                card.Level = Math.Max(1, Math.Min(card.Level, CardCatalog.Get(card.CardId).MaxLevel));
                card.Copies = Math.Max(1, card.Copies);
            }
            foreach (var job in Jobs)
            {
                var deck = DeckFor(job);
                deck.CardIds = deck.CardIds.Where(Owns).Distinct().Take(BattleRules.DeckSize).ToList();
            }
            Decks.RemoveAll(d => !Jobs.Contains(d.Job));
            ClearedQuests = ClearedQuests.Where(id => QuestCatalog.Get(id) != null).Distinct().ToList();
            TownFlags = (TownFlags ?? new List<string>()).Where(f => !string.IsNullOrEmpty(f)).ToList();
            if (!Jobs.Contains(MainJob))
                MainJob = Job.Warrior;
            SaveVersion = Version;
        }
    }

    /// <summary>덱 규칙: 10장, 같은 이름은 1장, 가진 카드만.</summary>
    public static class DeckRules
    {
        /// <summary>이 덱으로 출격할 수 있으면 null, 아니면 이유.</summary>
        public static string Validate(PlayerProfile profile, JobDeck deck)
        {
            if (deck.CardIds.Count != BattleRules.DeckSize)
                return $"{CardText.JobName(deck.Job)} 덱이 {deck.CardIds.Count}장입니다 ({BattleRules.DeckSize}장 필요)";
            if (deck.CardIds.Any(id => !profile.Owns(id)))
                return $"{CardText.JobName(deck.Job)} 덱에 가지지 않은 카드가 있습니다";
            if (deck.CardIds.Select(id => CardCatalog.Get(id).NameKo).Distinct().Count() != deck.CardIds.Count)
                return $"{CardText.JobName(deck.Job)} 덱에 이름이 같은 카드가 있습니다";
            return null;
        }

        /// <summary>네 직업 덱이 모두 출격할 수 있으면 null, 아니면 첫 번째 이유.</summary>
        public static string ValidateAll(PlayerProfile profile)
        {
            return PlayerProfile.Jobs.Select(job => Validate(profile, profile.DeckFor(job))).FirstOrDefault(e => e != null);
        }

        /// <summary>이 카드를 덱에 더 넣을 수 있으면 null, 아니면 이유.</summary>
        public static string CanAdd(PlayerProfile profile, JobDeck deck, int cardId)
        {
            if (!profile.Owns(cardId))
                return "가지지 않은 카드입니다";
            if (deck.CardIds.Contains(cardId))
                return "이미 덱에 있습니다";
            if (deck.CardIds.Count >= BattleRules.DeckSize)
                return $"덱은 {BattleRules.DeckSize}장까지입니다";
            string name = CardCatalog.Get(cardId).NameKo;
            if (deck.CardIds.Any(id => CardCatalog.Get(id).NameKo == name))
                return "이름이 같은 카드가 이미 있습니다";
            return null;
        }

        /// <summary>
        /// 자동 편성: 그 직업 카드(각성)를 먼저, 높은 성과 레벨, 높은 코스트 순으로 10장.
        /// 남으면 다른 직업 카드로 채운다.
        /// </summary>
        public static List<int> AutoBuild(PlayerProfile profile, Job job, Element? focus = null)
        {
            var picked = new List<int>();
            var names = new HashSet<string>();
            var ordered = profile.Cards
                .Select(c => (owned: c, def: CardCatalog.Get(c.CardId)))
                .OrderByDescending(x => focus.HasValue && x.def.Element == focus.Value)
                .ThenByDescending(x => x.def.IsAwakenedFor(job))
                .ThenByDescending(x => x.def.Rarity)
                .ThenByDescending(x => x.owned.Level)
                .ThenByDescending(x => x.def.Cost);
            foreach (var (owned, def) in ordered)
            {
                if (picked.Count >= BattleRules.DeckSize)
                    break;
                if (names.Add(def.NameKo))
                    picked.Add(owned.CardId);
            }
            return picked;
        }

        /// <summary>체인 편성: 그 직업이 가장 많이 가진 속성으로 몰아서 10장. 동료가 그 속성 신호를 보내면 맞추기 쉽다.</summary>
        public static (List<int> deck, Element focus) AutoBuildForChain(PlayerProfile profile, Job job)
        {
            var best = profile.Cards
                .Select(c => CardCatalog.Get(c.CardId))
                .GroupBy(d => d.Element)
                .OrderByDescending(g => g.Count(d => d.IsAwakenedFor(job)) * 2 + g.Count())
                .ThenByDescending(g => g.Sum(d => d.Rarity))
                .First().Key;
            return (AutoBuild(profile, job, best), best);
        }
    }
}
