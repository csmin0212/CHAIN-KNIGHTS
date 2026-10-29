using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;

namespace ChainKnights.Core.Net
{
    /// <summary>로비에 앉은 사람 한 명 (또는 빈자리를 채운 AI 동료).</summary>
    public sealed class PlayerInfo
    {
        public string Name = "";
        public Job Job = Job.Warrior;
        public List<DeckCard> Deck = new List<DeckCard>();
        public bool Ready;
        public bool IsAi;

        public PlayerInfo Clone() => new PlayerInfo { Name = Name, Job = Job, Deck = Deck.ToList(), Ready = Ready, IsAi = IsAi };

        /// <summary>한 칸 안에 담는다: 이름|직업|준비|AI|카드:레벨,카드:레벨…</summary>
        public string Encode()
        {
            string deck = string.Join(",", Deck.Select(d => d.CardId + ":" + d.Level));
            return string.Join("|", Coop.Clean(Name), ((int)Job).ToString(), Ready ? "1" : "0", IsAi ? "1" : "0", deck);
        }

        public static PlayerInfo Decode(string text)
        {
            if (string.IsNullOrEmpty(text))
                return null;
            var parts = text.Split('|');
            var info = new PlayerInfo
            {
                Name = parts.Length > 0 ? parts[0] : "",
                Job = parts.Length > 1 && int.TryParse(parts[1], out int job) ? (Job)job : Job.Warrior,
                Ready = parts.Length > 2 && parts[2] == "1",
                IsAi = parts.Length > 3 && parts[3] == "1",
            };
            if (parts.Length > 4 && parts[4].Length > 0)
            {
                foreach (var entry in parts[4].Split(','))
                {
                    var pair = entry.Split(':');
                    if (pair.Length == 2 && int.TryParse(pair[0], out int id) && int.TryParse(pair[1], out int level))
                        info.Deck.Add(new DeckCard(id, level));
                }
            }
            return info;
        }
    }

    /// <summary>
    /// 4인 협력 프로토콜. 호스트가 판정하고, 모두가 같은 시드로 같은 BattleSession을 돌린다 (결정론적 락스텝).
    /// 아군이 낸 카드는 공개(resolve) 전까지 호스트만 알고, 다른 사람 화면에는 "선택 완료"만 보인다.
    /// </summary>
    public static class Coop
    {
        public const string Version = "1";
        public const int DefaultPort = 27888;

        // 클라이언트 → 호스트
        public const string Hello = "hello";        // version, player
        public const string Update = "update";      // player (직업·덱·준비 변경)
        public const string Ready = "ready";        // turn: 연출이 끝나 이번 턴을 시작했다
        public const string Submit = "submit";      // turn, plays
        public const string Signal = "signal";      // turn, kind, element(-1 없음), part
        public const string Bye = "bye";            // 나간다

        // 호스트 → 클라이언트
        public const string Welcome = "welcome";    // seat
        public const string Reject = "reject";      // reason key
        public const string Roster = "roster";      // questId, planSeconds, seat0..3 (빈자리는 빈 칸)
        public const string Start = "start";        // seed, questId, planSeconds, seat0..3 (AI 포함)
        public const string Clock = "clock";        // turn, seconds: 호스트 시계가 돌기 시작했다
        public const string Submitted = "submitted";// turn, seat
        public const string Signaled = "signaled";  // turn, seat, kind, element, part
        public const string Resolve = "resolve";    // turn, fingerprint, plays0..3
        public const string Left = "left";          // seat, name
        public const string Closed = "closed";      // 호스트가 방을 닫았다

        public static string Clean(string name)
        {
            if (string.IsNullOrEmpty(name))
                return "";
            return name.Replace('|', '/').Replace('\t', ' ').Replace('\n', ' ').Replace(',', '.').Replace(':', '.').Trim();
        }

        // ───────────────────────── 카드 제출 ─────────────────────────

        /// <summary>id:진영:번호:부위;… (진영 0 아군, 1 적)</summary>
        public static string EncodePlays(IReadOnlyList<CardPlay> plays)
        {
            if (plays == null || plays.Count == 0)
                return "";
            return string.Join(";", plays.Select(p => $"{p.InstanceId}:{(int)p.Target.Side}:{p.Target.Index}:{p.Target.Part}"));
        }

        public static List<CardPlay> DecodePlays(string text)
        {
            var plays = new List<CardPlay>();
            if (string.IsNullOrEmpty(text))
                return plays;
            foreach (var entry in text.Split(';'))
            {
                var p = entry.Split(':');
                if (p.Length != 4)
                    continue;
                if (!int.TryParse(p[0], out int id) || !int.TryParse(p[1], out int side) || !int.TryParse(p[2], out int index) || !int.TryParse(p[3], out int part))
                    continue;
                plays.Add(new CardPlay(id, new TargetRef((BattleSide)side, index, part)));
            }
            return plays;
        }

        // ───────────────────────── 전투 구성 ─────────────────────────

        /// <summary>덱이 전투에 쓸 수 있는 꼴인지. 돌려주는 값은 문자열 키 (없으면 null).</summary>
        public static string ValidateDeck(IReadOnlyList<DeckCard> deck)
        {
            if (deck == null || deck.Count != BattleRules.DeckSize)
                return "coop.badDeck";
            try
            {
                var names = new HashSet<string>();
                foreach (var entry in deck)
                {
                    var card = CardCatalog.Get(entry.CardId);
                    if (entry.Level < 1 || entry.Level > card.MaxLevel || !names.Add(card.NameKo))
                        return "coop.badDeck";
                }
            }
            catch (Exception)
            {
                return "coop.badDeck";
            }
            return null;
        }

        /// <summary>
        /// start 메시지의 자리 네 칸으로 모두가 같은 BattleSetup을 만든다.
        /// 이름은 사람은 자기 이름, AI는 직업 이름. 호스트와 클라이언트가 이 함수 하나를 같이 써서 어긋나지 않는다.
        /// </summary>
        public static BattleSetup BuildSetup(int seed, string questId, IReadOnlyList<PlayerInfo> seats, Func<Job, string> aiName)
        {
            var quest = QuestCatalog.Get(questId);
            if (quest == null)
                throw new ArgumentException("없는 의뢰: " + questId);
            var arthurs = seats.Where(s => s != null).Select(s => new ArthurSetup
            {
                Name = s.IsAi ? aiName(s.Job) : s.Name,
                Job = s.Job,
                MaxHp = ArthurStats.MaxHp(s.Job, s.Deck),
                PhysicalDefense = ArthurStats.Defense(s.Job, s.Deck),
                MagicDefense = ArthurStats.Defense(s.Job, s.Deck),
                Deck = s.Deck,
            }).ToList();
            var waves = quest.Waves();
            return new BattleSetup
            {
                Arthurs = arthurs,
                Enemies = waves[0],
                NextWaves = waves.Skip(1).ToList(),
                Random = new SeededBattleRandom(seed),
            };
        }

        public static NetMessage StartMessage(int seed, string questId, double planSeconds, IReadOnlyList<PlayerInfo> seats)
        {
            var fields = new List<string> { seed.ToString(), questId, planSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture) };
            for (int i = 0; i < BattleRules.MaxArthurs; i++)
                fields.Add(i < seats.Count && seats[i] != null ? seats[i].Encode() : "");
            return new NetMessage(Start, fields);
        }

        public static NetMessage RosterMessage(string questId, double planSeconds, IReadOnlyList<PlayerInfo> seats)
        {
            var fields = new List<string> { questId ?? "", planSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture) };
            for (int i = 0; i < BattleRules.MaxArthurs; i++)
                fields.Add(i < seats.Count && seats[i] != null ? seats[i].Encode() : "");
            return new NetMessage(Roster, fields);
        }

        /// <summary>roster/start 메시지의 자리 칸들을 읽는다 (칸 offset부터 4개).</summary>
        public static PlayerInfo[] ReadSeats(NetMessage message, int offset)
        {
            var seats = new PlayerInfo[BattleRules.MaxArthurs];
            for (int i = 0; i < seats.Length; i++)
                seats[i] = PlayerInfo.Decode(message[offset + i]);
            return seats;
        }

        public static double ReadDouble(NetMessage message, int index, double fallback)
        {
            return double.TryParse(message[index], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value) ? value : fallback;
        }
    }
}
