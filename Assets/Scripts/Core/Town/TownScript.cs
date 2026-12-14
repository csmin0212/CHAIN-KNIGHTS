using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Profile;

namespace ChainKnights.Core.Town
{
    /// <summary>대사 한 줄. Speaker는 NPC 키 또는 "hero"(대표 캐릭터). ByHero에 있으면 그 직업의 대표에게는 그 줄을 쓴다.</summary>
    public sealed class DialogueLine
    {
        public string Speaker;
        public string Expression = "";
        public string Text;
        public Dictionary<Job, string> ByHero;
        /// <summary>이 직업이 대표일 때만 나오는 줄 (null이면 늘).</summary>
        public Job? Only;

        public string For(Job hero) => ByHero != null && ByHero.TryGetValue(hero, out var t) ? t : Text;
    }

    public sealed class DialogueChoice
    {
        public string Text;
        public string Next;
        public string Effect;
        public Dictionary<Job, string> ByHero;
        /// <summary>이 직업의 대표에게만 보이는 선택지 (null이면 모두).</summary>
        public Job? Only;

        public string For(Job hero) => ByHero != null && ByHero.TryGetValue(hero, out var t) ? t : Text;
    }

    /// <summary>대화 노드: 줄 몇 개 → 선택지 또는 다음 노드. Effect는 노드에 들어올 때 적용한다.</summary>
    public sealed class DialogueNode
    {
        public string Id;
        public List<DialogueLine> Lines = new List<DialogueLine>();
        public List<DialogueChoice> Choices = new List<DialogueChoice>();
        public string Next;
        public string Effect;
    }

    /// <summary>
    /// 마을 대사. 규칙은 Docs/대사_지침.md: 입말, 사람마다 걱정 하나, 설명 대신 반응, 대표별 덮어쓰기는 첫인사·마지막·선택지 반응만.
    /// 효과 문자열: accept:&lt;townQuest&gt; · report:&lt;townQuest&gt; · gold:N · mat:N · token:N · flag:&lt;name&gt; · trade:matN:goldN · spar:&lt;npc&gt; · hint:&lt;map&gt; · shake
    /// </summary>
    public static partial class TownScript
    {
        private static readonly Dictionary<string, DialogueNode> nodes = new Dictionary<string, DialogueNode>();

        public static DialogueNode Get(string id) => nodes.TryGetValue(id, out var n) ? n : null;
        public static IEnumerable<DialogueNode> All => nodes.Values;

        private static DialogueNode N(string id, string next = null, string effect = null)
        {
            var node = new DialogueNode { Id = id, Next = next, Effect = effect };
            nodes[id] = node;
            return node;
        }

        private static DialogueNode Say(this DialogueNode node, string speaker, string text, string expression = "")
        {
            node.Lines.Add(new DialogueLine { Speaker = speaker, Text = text, Expression = expression });
            return node;
        }

        /// <summary>NPC 줄인데 대표에 따라 말이 바뀌는 것 (호칭 등).</summary>
        private static DialogueNode SayTo(this DialogueNode node, string speaker, string fallback, params (Job job, string text)[] byHero)
        {
            node.Lines.Add(new DialogueLine { Speaker = speaker, Text = fallback, ByHero = byHero.ToDictionary(x => x.job, x => x.text) });
            return node;
        }

        private static DialogueNode Hero(this DialogueNode node, string fallback, params (Job job, string text)[] byHero)
        {
            node.Lines.Add(new DialogueLine { Speaker = "hero", Text = fallback, ByHero = byHero.ToDictionary(x => x.job, x => x.text) });
            return node;
        }

        private static DialogueNode Pick(this DialogueNode node, string text, string next, string effect = null, Job? only = null)
        {
            node.Choices.Add(new DialogueChoice { Text = text, Next = next, Effect = effect, Only = only });
            return node;
        }

        /// <summary>NPC에게 「말 걸기」를 했을 때 시작할 노드.</summary>
        public static string StartFor(TownNpc npc, PlayerProfile profile, Job hero)
        {
            var q = TownProgress.CurrentQuest(profile, npc.Key);
            if (q != null)
            {
                if (!TownProgress.Accepted(profile, q)) return q.OfferNode;
                if (TownProgress.Cleared(profile, q)) return q.ReportNode;
                return q.WaitNode;
            }
            var reaction = PendingReaction(npc, profile);
            if (reaction != null)
                return reaction;
            bool allDone = TownData.Quests.Where(x => x.Npc == npc.Key).All(x => TownProgress.Reported(profile, x));
            if (allDone && TownData.Quests.Any(x => x.Npc == npc.Key) && nodes.ContainsKey(npc.Key + ".after"))
                return npc.Key + ".after";
            return npc.Key + ".talk";
        }

        /// <summary>「{npc}.if.{표식}」 노드: 그 표식이 있고 아직 안 들은 사람이면 한 번 (노드 효과로 seen:{표식}:{npc}를 찍는다). 없으면 null.</summary>
        public static string PendingReaction(TownNpc npc, PlayerProfile profile)
        {
            foreach (var node in nodes.Values)
                if (node.Id.StartsWith(npc.Key + ".if."))
                {
                    string flag = node.Id.Substring(npc.Key.Length + 4);
                    if (TownProgress.Has(profile, flag) && !TownProgress.Has(profile, "seen:" + flag + ":" + npc.Key))
                        return node.Id;
                }
            return null;
        }

        /// <summary>마을 이야기 한 토막 (도감 페이지): 대표의 한마디와 그 자리의 한 줄.</summary>
        public static (string hero, string place) EggLines(TownThing egg, Job hero)
        {
            var node = egg?.Node != null ? Get(egg.Node) : null;
            if (node == null) return ("", "");
            var mine = node.Lines.FirstOrDefault(l => l.Speaker == "hero");
            var there = node.Lines.FirstOrDefault(l => l.Speaker != "hero");
            return (mine?.For(hero) ?? "", there?.For(hero) ?? "");
        }

        /// <summary>「살펴보기」 한 줄 (대표 캐릭터의 눈으로).</summary>
        public static string Observe(string npcKey, Job hero)
        {
            switch (npcKey)
            {
                case "clerk": return hero == Job.Mage ? "서류에 도장 찍는 손놀림이 보이지 않을 만큼 빠르다. 하루에 대체 몇 번이나 찍는 걸까." : "접수대 뒤편으로 처리할 서류가 산처럼 쌓여 있는데도, 미소를 잃지 않고 손을 움직인다.";
                case "harley": return hero == Job.Guardian ? "나무 값표에 숫자가 지워진 자리가 역력하다. 말만 잘하면 흥정할 여지가 있다는 뜻이다." : "두른 앞치마 주머니가 동전으로 묵직하고 두둑하다. 요즘 장사가 꽤 잘되나 보다.";
                case "olga": return hero == Job.Priest ? "어깨에 두른 털실 숄의 끝부분이 보풀 일고 닳아 있다. 아주 오랜 세월 두르셨나 보다." : "낡은 지팡이를 짚고 서 계셔도, 마을을 지키는 등허리만큼은 대나무처럼 꼿꼿하다.";
                case "pip": return "장난감 나무칼 손잡이에 손이 까지지 않도록 부드러운 천 끈을 감아 놓았다. 다정한 어른이 해 준 걸까.";
                case "born": return hero == Job.Warrior ? "긴 창을 쥔 손바닥 마디마디에 단단한 굳은살이 박여 있다. 실전에서 창 좀 제대로 굴려 본 사람의 손이다." : "철제 흉갑 위로 짐승 발톱에 긁힌 자국이 빽빽하다. 전부 사 년 전보다 더 오래된 흉터들이다.";
                case "ines": return hero == Job.Mage ? "화살통에 꽂힌 화살 깃의 색깔이 셋 다 제각각이다. 쏘고 난 화살을 일일이 다시 주워서 쓰는 모양이군." : "말없이 서 있는 동안에도 팽팽한 활시위를 손끝으로 자꾸만 튕겨 본다. 손이 잠시도 쉬지 못하는 사냥꾼이다.";
                case "farmer": return hero == Job.Guardian ? "가죽 장화 밑창에 엉겨 붙은 검은 흙이 마를 날이 없다. 비가 오나 눈이 오나 매일 밭으로 나가는 성실한 사람이다." : "대화를 나누는 와중에도 걱정스러운 눈으로 성문 쪽 밭고랑을 자꾸만 뒤돌아본다.";
                case "guard": return hero == Job.Warrior ? "긴 창을 부여잡은 손끝이 미세하게 떨리고 있다. 이 친구도 오늘이 첫 실전 임무인 모양이네." : "언제 적이 튀어나올지 몰라 무너진 관문 안쪽을 초조하게 흘끔거린다.";
                case "innkeeper": return hero == Job.Mage ? "복잡한 숙박 장부를 펼쳐 보지도 않고 줄줄 외우고 있다. 종이에 적힌 글자보다 손님의 얼굴을 기억하는 쪽이군." : "나무 카운터 아래쪽에 두꺼운 담요가 개어져 있다. 늦게 귀환하는 모험가들을 밤새워 기다리나 보다.";
                case "shopkeeper": return hero == Job.Priest ? "손님 대신 보급 상자의 자물쇠를 열 때마다, 좋은 게 나오길 바라며 본인이 더 숨을 참고 긴장한다." : "모험가들이 건네준 길드 증표를 손가락으로 튕기며 세는 손놀림이 눈부시게 빠르다.";
                case "smith": return hero == Job.Warrior ? "걷어 올린 굵은 팔뚝에 불똥이 튄 화상 흉터가 가득하다. 전부 쇠를 두드리며 생긴 오래된 훈장이다." : "입으로 뱉는 말의 수보다 모루 위에 내리치는 망치질 횟수가 훨씬 더 많은 과묵한 대장장이다.";
                case "hermit": return hero == Job.Priest ? "소박한 나무 찻상 위에 찻잔이 늘 두 개씩 놓여 있다. 산 아래에서 찾아올 누군가를 기다리시는 걸까." : "찬 바람이 불 때마다 시린 무릎 위를 거친 손바닥으로 자꾸만 문지른다.";
                case "scholar": return hero == Job.Mage ? "품에 안은 연구 수첩이 벌써 세 권째 빼곡하다. 밥 먹는 시간만 빼고 하루 종일 글만 쓰는 타입이군." : "깃펜을 얼마나 오래 쥐고 있었는지 열 손가락 끝이 전부 검은 잉크투성이다.";
                case "hunter": return hero == Job.Warrior ? "활에 걸어 둔 시위가 팽팽한 새것이다. 요즘 숲에서 활을 아주 많이 쏘고 있다는 증거다." : "사냥감을 기다리면서도 언덕 위에 홀로 선 고목을 습관처럼 올려다본다.";
                case "granny": return Text.L.T("town.observe.granny");
                default: return "평범한 마을 사람이다. 딱히 눈에 띄는 별다른 점은 없다.";
            }
        }

        static TownScript()
        {
            // 호흡: 창 하나에 한 호흡 (20자 안팎). 외침·머뭇거림은 따로 한 줄. 대표별 목소리는 Docs/대사_지침.md 4절.

            // ───────── 마르그리트 (접수원) ─────────
            N("clerk.talk")
                .Say("clerk", "오늘 처리할 일거리 말이죠?")
                .Say("clerk", "마침 게시판에 새로운 의뢰가 막 올라왔어요.")
                .Say("clerk", "이쪽 접수대에서 자세히 보여 드릴게요.")
                .Hero("응, 볼게.", (Job.Warrior, "좋아, 바로 출발하자고!"), (Job.Guardian, "감사합니다. 내용을 바로 확인하죠."), (Job.Mage, "또 시시한 구골 사냥이겠죠. 뭐, 제가 금방 끝내 드릴게요."), (Job.Priest, "네, 챙겨 주셔서 고마워요."));
            N("clerk-boss.offer")
                .Say("clerk", "무사히 돌아오셨네요. 다치신 곳은 없나요?")
                .Say("clerk", "…다행이에요. 다들 멀쩡하시네요.")
                .Say("clerk", "보른 씨가 전해 준 소식인데, 성문 밖 구골 무리 뒤편에 수상한 기사가 하나 버티고 있대요.")
                .Say("clerk", "이름은 보어스. 길드 본부에서 정식으로 토벌 의뢰를 내렸어요.")
                .Hero("기사가 왜 구골을 끌고 다녀?", (Job.Warrior, "기사라고? 흥, 우리 넷이서 덤비면 충분해."), (Job.Guardian, "기사의 몸으로 구골 따위를 부리다니… 무인의 도리가 아니군요."), (Job.Mage, "구골 떼가 마을까지 밀려 내려온 이유가 그 자식이었군요. 역시 제 짐작이 맞았어요."), (Job.Priest, "그 기사 때문에 다친 마을 분은 없나요? …아직이라니 다행이네요."))
                .Pick("그 의뢰, 저희가 받을게요.", "clerk-boss.accepted", "accept:clerk-boss")
                .Pick("정비를 좀 마치고 올게요.", "clerk-boss.later");
            N("clerk-boss.accepted")
                .Say("clerk", "네, 접수해 드릴게요. 게시판의 「기사 토벌」 항목에 올려 두었어요.")
                .Say("clerk", "정찰대 보고로는 3턴마다 아주 강력한 전체 공격을 휘두른대요.")
                .Say("clerk", "덱에 든든한 방어 카드 한 장씩은 꼭 챙겨 가세요.")
                .Hero("알았어.", (Job.Warrior, "복잡한 방어는 이샤한테 다 맡기면 돼."), (Job.Guardian, "모두를 지키는 방어는 제 몫입니다. 걱정 마십시오."), (Job.Mage, "고작 전체 공격 정도야. 제 마법으로 먼저 쓸어버리면 그만이죠."), (Job.Priest, "혹시 다치더라도 회복은 제가 책임지고 맡을게요."));
            N("clerk-boss.later")
                .Say("clerk", "천천히 하세요. 의뢰서는 어디 안 도망가니까요.");
            N("clerk-boss.wait")
                .Say("clerk", "기사 보어스 토벌은 아직 출발 전이시죠?")
                .Say("clerk", "카드 덱은 여관 계단 옆에서 언제든 다시 짤 수 있답니다.");
            N("clerk-boss.report")
                .Say("clerk", "……무사히 돌아오셨네요.", "smile")
                .Say("clerk", "네 분 전부, 한 분도 빠짐없이요.")
                .Say("clerk", "기사 보어스 토벌 의뢰, 완벽하게 완수로 기록해 둘게요.")
                .Say("clerk", "길드장님께서 특별히 보수를 두둑하게 더 얹어 주라고 하셨어요.")
                .Say("clerk", "자, 여기 받으세요.")
                .Hero("…고마워.", (Job.Warrior, "다음엔 이 정도 말고 더 센 놈으로 부탁해."), (Job.Guardian, "과분한 보상입니다. 길드장님께 감사의 말씀을 전해 주십시오."), (Job.Mage, "당연한 결과 아닌가요? 이 몸이 직접 나섰는데."), (Job.Priest, "보수보다도 다들 크게 안 다치고 끝나서 정말 다행이에요."))
                .Say("clerk", "한숨 돌리실 때 미안하지만, 해안 마을 쪽에서도 긴급 연락이 왔어요.", "smile")
                .Say("clerk", "다음 목적지는 바닷가예요.", "smile");
            nodes["clerk-boss.report"].Effect = "report:clerk-boss";
            N("clerk.after")
                .Say("clerk", "해안 쪽에서 요청한 새 의뢰가 올라와 있어요.", "smile")
                .Say("clerk", "나가시기 전에 게시판 한번 꼭 확인해 보세요.");

            // ───────── 할리 (상인) ─────────
            N("harley.talk")
                .Say("harley", "어이쿠, 길드에서 일하는 신입들이구먼.")
                .Say("harley", "사냥하다가 남는 재료 있으면 다 들고 와. 당장 쓸 수 있는 골드로 바꿔 줄게.")
                .Say("harley", "…물론 장사꾼이니만큼 비싸게는 못 쳐 주고 말이야.")
                .Hero("알았어요.", (Job.Warrior, "재료 파는 것보다 내 칼이나 날카롭게 갈 만한 데 없어?"), (Job.Guardian, "폭리를 취하지 않고 정직한 값만 매겨 주신다면 거래하겠습니다."), (Job.Mage, "귀한 재료를 두고 비싸게 못 쳐 준다니, 물건 보는 눈이 영 없으시네요."), (Job.Priest, "네, 나중에 재료가 넉넉히 모이면 꼭 들를게요."));
            N("harley.trade")
                .Say("harley", "그래, 오늘은 뭘로 바꿔 줄까?")
                .Say("harley", "강화 재료 다섯 개에 사백 골드. 에누리 없이 딱 그 값이야.")
                .Pick("강화 재료 5개 → 400 골드로 교환", "harley.trade.done", "trade:mat5:gold400")
                .Pick("(흥정한다) 사백은 너무 박합니다. 육백은 주셔야죠.", "harley.haggle", null, Job.Guardian)
                .Pick("지금은 안 바꿀래요. 다음에.", "harley.trade.no");
            N("harley.trade.done")
                .Say("harley", "자, 동전 개수 맞나 잘 세어 보고 받아.")
                .Say("harley", "주머니에 재료 또 쌓이면 언제든 들고 오고.");
            N("harley.trade.no")
                .Say("harley", "에이, 물건만 실컷 만지작거리고 그냥 가네.");
            N("harley.haggle")
                .Say("harley", "뭐야, 육백 골드? 이샤 너, 눈매 딱 뜨고 흥정하는 꼴이…")
                .Say("harley", "딱 닳고 닳은 장사꾼이다, 장사꾼. 에잉, 오백오십 골드! 더는 절대 안 돼.")
                .Hero("…오백오십 골드라니 꽤 쏠쏠한데. 좋아, 거래하지.", (Job.Guardian, "오백오십 골드라. 타당한 절충안이군요. 다음 거래 땐 육백을 받겠습니다."))
                .Pick("강화 재료 5개 → 550 골드로 교환", "harley.trade.done", "trade:mat5:gold550")
                .Pick("아뇨, 그냥 내가 가지고 있을래.", "harley.trade.no");

            // ───────── 올가 (촌장) ─────────
            N("olga.talk")
                .Say("olga", "왔구나. 다들 끼니는 제때 챙겨 먹었니.")
                .Say("olga", "…요새 성문 바깥이 영 뒤숭숭하고 시끄럽단다.")
                .Say("olga", "문지기 보른이가 눈도 못 붙이고 밤낮으로 서 있어.")
                .Hero("보른 아저씨한테 가 볼게요.", (Job.Warrior, "걱정 마세요. 이제 제가 나가서 쓸어버리면 돼요."), (Job.Guardian, "문지기 홀로 짐을 지게 할 순 없죠. 제가 가 보겠습니다."), (Job.Mage, "밤낮으로 서 있다고요? 저를 불렀으면 단숨에 끝났을 텐데요."), (Job.Priest, "촌장님은 안색이 안 좋으신데 좀 쉬세요. 성문엔 저희가 가 볼게요."));
            N("olga.comfort")
                .Say("olga", "……마음 착한 셀린이구나.")
                .Say("olga", "다 늙은 할미 걱정은 조금도 하지 말거라.")
                .Say("olga", "……그래, 실은 요 며칠 잠을 설쳤다.", "smile")
                .Say("olga", "성문 밖에서 짐승 우는 듯한 소리가 밤마다 바람을 타고 들려와서 말이야.")
                .Say("olga", "네가 그리 따뜻하게 손을 잡아 주니 한결 마음이 놓이는구나.")
                .Say("olga", "자, 이 낡은 걸 받아 두거라.")
                .Say("olga", "보급소에서 상자를 열 때 쓰는 길드 증표란다.")
                .Say("olga", "옛날에 받아 둔 거지만 아직도 쓸 수 있을 게야.");
            nodes["olga.comfort"].Effect = "flag:comfort:olga|token:1";
            N("olga.comfort.again")
                .Say("olga", "어젯밤엔 네 덕분에 아주 푹 잤단다.", "smile")
                .Say("olga", "늘 고맙다, 셀린.");
            N("olga.inquire")
                .Say("olga", "뤼미에르야, 네가 물어보는 건 늘 남들과 조금 다르구나.")
                .Say("olga", "…광장 바닥의 돌 틈 사이에 뭐가 숨겨져 있냐고?")
                .Say("olga", "아주 옛날엔 동네 아이들이 거기다 보물이라며 잡동사니를 숨기곤 했지.")
                .Say("olga", "계단 바로 아래쪽을 잘 보면 유독 자갈 색깔이 다른 데가 있을 게다.");
            nodes["olga.inquire"].Effect = "hint:plaza";

            // ───────── 핍 (아이) ─────────
            N("pip.talk")
                .SayTo("pip", "형! 아니 누나! 아니…", (Job.Warrior, "가렌 형!"), (Job.Guardian, "멋진 기사님!"), (Job.Mage, "마법사 누나!"), (Job.Priest, "셀린 누나!"))
                .Say("pip", "혹시 지나가다가 노란 털 고양이 못 봤어?")
                .Say("pip", "아까 분명히 저쪽 골목으로 쏙 들어갔는데.")
                .Hero("고양이? 못 봤는데.", (Job.Warrior, "고양이 쫓아다닐 시간에 나무칼 휘두르는 연습이나 더 해."), (Job.Guardian, "노란 고양이는 보지 못했다. 순찰 중에 발견하면 데려다주마."), (Job.Mage, "노란 도둑고양이라면 생선 냄새 나는 시장 쪽으로 갔겠지. 척 보면 알잖아."), (Job.Priest, "미안, 못 봤어. 돌아다니다가 눈에 띄면 바로 알려 줄게."));
            N("pip.comfort")
                .Say("pip", "…사실 그 노란 고양이, 원래 우리 집에서 키우던 거였단 말이야.")
                .Say("pip", "아빠가 성문 밖으로 나간 다음 날부터 집으로 안 들어와.")
                .Say("pip", "셀린 누나…")
                .Say("pip", "우리 아빠, 꼭 다시 돌아오겠지?")
                .Hero("그래, 반드시 돌아오실 거야.", (Job.Priest, "응, 그럼. 꼭 돌아오실 거야."))
                .Hero("……", (Job.Priest, "아빠 오실 때까지 외롭지 않게, 고양이는 누나가 같이 찾아 줄게."))
                .Say("pip", "……응, 약속했어!", "smile");
            nodes["pip.comfort"].Effect = "flag:comfort:pip";
            N("pip.comfort.again")
                .Say("pip", "누나, 저기 봐!", "smile")
                .Say("pip", "노란 고양이가 시장 생선 가게 지붕 위에 앉아 있는 걸 봤어!", "smile");

            // ───────── 보른 (문지기) ─────────
            N("born.talk")
                .Say("born", "…성문 밖으로 또 나가려고?")
                .Say("born", "요즘 바깥 분위기가 영 심상치 않아.")
                .Say("born", "구골 녀석들이 코앞의 길목까지 어슬렁거리며 내려왔다니까.");
            N("born-1.offer")
                .Say("born", "…성문 밖으로 또 나가려고?")
                .Say("born", "요즘 바깥 분위기가 영 심상치 않아.")
                .Say("born", "구골 녀석들이 코앞의 길목까지 어슬렁거리며 내려왔다니까.")
                .Say("born", "나가려거든 최소 둘 이상 짝지어 가. 넷이서 뭉치면 더 좋고.")
                .Say("born", "가는 김에 길목 정찰이나 한 바퀴 돌아 주면 고맙겠군.")
                .Hero("정찰이라.", (Job.Warrior, "둘 이상? 마침 넷이 모였으니 바로 쳐들어가자."), (Job.Guardian, "그 길목은 무고한 마을 사람들이 오가는 길이죠. 제가 맡겠습니다."), (Job.Mage, "하등한 구골 따위가 괜히 내려왔을 리 없죠. 산 위에서 뭔가 밀어낸 거겠네요."), (Job.Priest, "혹시 다친 행인은 없었나요? …저희가 어서 살펴보고 올게요."))
                .Pick("좋아, 내가 맡을게.", "born-1.accepted", "accept:born-1")
                .Pick("정찰 보수부터 확실히 얘기하자고.", "born-1.pay")
                .Pick("(이샤를 툭 친다) 야, 이런 건 네가 말해 봐.", "born-1.isa", null, Job.Warrior);
            N("born-1.pay")
                .Say("born", "보수 타령이냐? 흠.")
                .Say("born", "기본 보수는 길드에서 줄 거고, 난 내 쌈짓돈에서 수고비나 조금 얹어 주지.")
                .Say("born", "이만하면 됐냐?")
                .Pick("충분해. 정찰 맡을게.", "born-1.accepted", "accept:born-1")
                .Pick("글쎄, 조금 더 생각해 볼게.", "born-1.later");
            N("born-1.isa")
                .Say("born", "이샤 저 친구? 보아하니 융통성 없이 말만 반듯하게 생겼는데.")
                .Say("born", "…에이, 알았다, 알았어.")
                .Say("born", "지도를 대충 그려 줄 테니 길목 정찰이나 똑바로 해 와.")
                .Pick("진작 그럴 것이지. 맡을게.", "born-1.accepted", "accept:born-1");
            N("born-1.accepted")
                .Say("born", "흠. 길드 게시판에 「구골 정찰」이라고 올려 뒀을 거야.")
                .Say("born", "정찰 끝나면 길드로 가지 말고 바로 나한테 와서 보고해.");
            N("born-1.later")
                .Say("born", "마음대로 하든가.")
                .Say("born", "구골 녀석들이 네 사정 봐주며 기다려 주진 않겠지만.");
            N("born-1.wait")
                .Say("born", "길목 정찰은 어떻게 됐어?")
                .Say("born", "…아직이군. 게시판에 「구골 정찰」 의뢰서 그대로 붙어 있어.");
            N("born-1.report")
                .Say("born", "오, 살아 돌아왔군.")
                .Say("born", "…팔다리는 다 멀쩡하고? 하나, 둘, 셋, 넷. 흠, 좋군.")
                .Say("born", "네 덕분에 길목이 한결 조용해졌어. 자, 약속한 쌈짓돈이다.")
                .Hero("고마워.", (Job.Warrior, "몸풀기론 좀 시시한데. 다음 일은 뭐야?"), (Job.Guardian, "약조를 어기지 않으시는군요. 저 또한 맡은 바를 다하겠습니다."), (Job.Mage, "척후병 뒤에 본대가 숨어 있더군요. …뭐, 제 예리한 눈이니까 찾아낸 거죠."), (Job.Priest, "이제 한시름 놓으셨으니 아저씨도 교대하고 좀 쉬세요."))
                .Say("born", "…그래, 길목 너머에 녀석들 본진이 또아리를 틀고 있다.")
                .Say("born", "뿌리까지 소탕해 줄 생각이거든 준비 단단히 하고 다시 와.");
            nodes["born-1.report"].Effect = "report:born-1";
            N("born-2.offer.plain")
                .Say("born", "길목 뒤편의 구골 본진 말이야. 어림잡아 세 무리쯤 모여 있어.")
                .Say("born", "특히 마지막에 버티고 있는 놈들은 껍질이 아주 단단하고 고약하지.")
                .Say("born", "칠 거면 지금이 적기야. 산 위에서 놈들이 더 불어나기 전에 말이다.")
                .Pick("좋아, 본진까지 싹 소탕하지.", "born-2.accepted", "accept:born-2")
                .Pick("장비를 좀 다듬고 올게.", "born-1.later");
            N("born-2.accepted")
                .Say("born", "의뢰 이름은 「구골 소탕」이다.")
                .Say("born", "…마지막 세 번째 무리는 각별히 조심해. 내 눈으로 직접 본 놈들이야.");
            N("born-2.wait")
                .Say("born", "본진 소탕은 아직 시작 안 했지.")
                .Say("born", "괜히 객기 부리며 서두르진 마. 죽어버리면 소탕이고 뭐고 다 끝이니까.");
            N("born-2.report")
                .Say("born", "……바람 소리만 들릴 만큼 조용하군.", "smile")
                .Say("born", "진짜로 본진을 싹 쓸어버렸구나.")
                .Say("born", "아까 이네스가 널 찾더라. 마을 너머 들판 쪽에 나가 있을 거야.")
                .Say("born", "숲을 지키는 사냥꾼인데, 입은 무거워도 실력 하나는 확실한 녀석이지.")
                .Hero("이네스?", (Job.Warrior, "실력 좋은 사냥꾼이라. 대련 상대로 딱 좋겠는데."), (Job.Guardian, "바로 찾아뵙겠습니다. 정당한 부탁이라면 기꺼이 들어야죠."), (Job.Mage, "입은 무거워도 쓸모는 있다라. 딱 아저씨 본인 얘기 같네요."), (Job.Priest, "들판 쪽에 계신다고요? 네, 지금 가 볼게요."));
            nodes["born-2.report"].Effect = "report:born-2";
            N("born.after")
                .Say("born", "성문 앞 걱정은 이제 덜었어.")
                .Say("born", "…내 성격에 고맙다는 말은 두 번 안 한다.")
                .Say("born", "진심으로 고맙다.");
            N("born.spar")
                .Say("born", "대련? 네가 나하고 맞붙어 보겠다고?")
                .Say("born", "…흠. 날 선 창은 안 쓴다. 진심으로 찌르면 네가 크게 다쳐.")
                .Pick("말만 마시고 한판 붙어 보자고.", "born.spar.go", "spar:born")
                .Pick("그 정도라니 다음에 하지.", "born.spar.no");
            N("born.spar.go")
                .Say("born", "패기 하나는 좋군. 봐주는 건 없다, 덤벼라!");
            N("born.spar.no")
                .Say("born", "그래. 물러설 때를 아는 것도 현명한 거지.");

            // ───────── 이네스 (사냥꾼) ─────────
            N("ines.talk")
                .Say("ines", "……문지기 보른이 보냈나.")
                .Say("ines", "…그래, 잘 왔다.");
            N("ines-1.offer")
                .Say("ines", "……보른의 소개로 왔나.")
                .Say("ines", "최근 숲에 난폭해진 요정이 부쩍 늘었다. 카드를 단련할 강화 재료를 떨구는 놈들이지.")
                .Say("ines", "숲의 균형이 깨지기 전에 몇 마리 솎아 내라.")
                .Say("ines", "내가 쓸 재료가 아니다. 온전히 네 무기와 카드에 쓸 거다.")
                .Hero("요정 사냥이라.", (Job.Warrior, "요정? 조그만 녀석들 같은데 그런 것도 칼로 때려잡아?"), (Job.Guardian, "숲과 마을에 해를 끼치는 개체라면 어쩔 수 없지요. 맡겠습니다."), (Job.Mage, "요정들이 왜 갑자기 이상 증식을 하는지는, 제가 직접 가 보면 단박에 알겠죠."), (Job.Priest, "…아무리 재료를 준다지만 요정들을 너무 아프게 하고 싶진 않은데요."))
                .Pick("알았어, 지금 가지.", "ines-1.accepted", "accept:ines-1")
                .Pick("바빠서 나중에.", "ines-1.later");
            N("ines-1.accepted")
                .Say("ines", "……의뢰명은 「경험치 던전 초급」이다.")
                .Say("ines", "길드 게시판에 이미 올려 두었다.");
            N("ines-1.later")
                .Say("ines", "…그래, 마음대로.");
            N("ines-1.wait")
                .Say("ines", "……아직 숲에 다녀오지 않았군.");
            N("ines-1.report")
                .Say("ines", "……깔끔하게 사냥해 왔군.")
                .Say("ines", "얻은 재료는 전부 네 몫이다. 자, 내 보수도 받아라.")
                .Say("ines", "…돌아가는 길에 접수원한테 가 봐라. 성문 밖 기사에 대한 얘기가 있을 거다.")
                .Hero("기사?", (Job.Warrior, "기사라고? 드디어 칼을 맞댈 만한 제대로 된 상대가 나왔네."), (Job.Guardian, "타락한 기사라면 제가 상대하죠. 무인의 도리를 저버린 자는 용서할 수 없습니다."), (Job.Mage, "구골 무리를 뒤에서 조종하던 흑막이 그 기사였군요. 역시 제 추리대로네요."), (Job.Priest, "기사가 나타났다고요… 네, 마르그리트 씨한테 얼른 가 볼게요."));
            nodes["ines-1.report"].Effect = "report:ines-1";
            N("ines.after")
                .Say("ines", "……소문 들었다. 잘 싸웠다더군.")
                .Say("ines", "단지 그 말을 해 주려고 불렀다.");
            N("ines.spar")
                .Say("ines", "……대련이라면 내 주무기인 활은 쓰지 않는다.")
                .Say("ines", "단검과 체술뿐인데, 그래도 맞붙어 볼 건가.")
                .Pick("물론이지, 시작하자.", "ines.spar.go", "spar:ines")
                .Pick("아니, 그만두지.", "ines.spar.no");
            N("ines.spar.go")
                .Say("ines", "…좋다. 빈틈을 보이면 베겠다.");
            N("ines.spar.no")
                .Say("ines", "……그래, 현명한 판단이다.");
            N("ines.inquire")
                .Say("ines", "……이 넓은 들판에 숨겨진 게 있냐고 묻는 건가.")
                .Say("ines", "…확실히 있다. 오래된 구골 동상 뒤편, 그리고 오솔길 끝 바위 아래.")
                .Say("ines", "나는 손대지 않는다. 애초에 내 물건이 아니니까.");
            nodes["ines.inquire"].Effect = "hint:field";

            // ───────── 이스터에그 ─────────
            N("egg.cat")
                .Hero("…고양이다.", (Job.Warrior, "…임마, 눈 똑바로 뜨고 뭘 봐."), (Job.Guardian, "노란 털을 가진 고양이로군. 꼬마 핍이 애타게 찾던 녀석이야."), (Job.Mage, "흥, 이 몸의 기척을 느끼고도 안 도망가네. 고양이 주제에 사람 보는 눈은 있어서."), (Job.Priest, "아이고 예뻐라, 너 배고프지 않게 이 근처에서 지내니?"))
                .Say("cat", "…냐옹.");
            nodes["egg.cat"].Effect = "flag:egg:cat";
            N("egg.compass")
                .Hero("나침반 문양. 북쪽이 길드 홀이다.", (Job.Warrior, "바닥에 웬 나침반이람. 뭐, 이 동네에서 길 잃을 일은 없겠네."), (Job.Guardian, "거대한 나침반 문양이군. 마을의 중심축을 길드 쪽 북향으로 삼았나 보다."), (Job.Mage, "잠깐, 정북쪽에서 각도가 아주 살짝 틀어져 있어. …물론 내 예리한 눈 말고는 아무도 모르겠지만."), (Job.Priest, "커다란 나침반이네요. 혹시 밤길에 길을 잃어도 이 자리로 찾아오면 되겠어요."))
                .Say("compass", "(자세히 보니 바늘 끝이 정북쪽에서 우물가 쪽으로 조금 비켜나 있다)");
            nodes["egg.compass"].Effect = "flag:egg:compass";
            N("egg.statue")
                .Hero("구골 동상. 「만지지 마시오」.", (Job.Warrior, "팻말에 만지지 말라고? …에이, 벌써 만져 버렸네."), (Job.Guardian, "「만지지 마시오」라. …사소한 규칙이라도 규칙은 지켜야지."), (Job.Mage, "「만지지 마시오」라니. 평범한 사람한테나 해당되는 말이지, 저한테 하는 말은 아니겠죠."), (Job.Priest, "만지지 마시오… 네, 얌전히 눈으로만 볼게요. …아니, 손끝으로 조금만."))
                .Say("statue", "(손을 대자 낡은 동상이 끼익거리며 살짝 흔들린다)");
            nodes["egg.statue"].Effect = "flag:egg:statue|shake";

            // ───────── 첫 입장 (올가) ─────────
            N("intro")
                .Say("olga", "어서 오거라, 기다리고 있었다.")
                .Say("olga", "그래, 길드 접수대에서 정식 등록은 마쳤고?")
                .Hero("네. 오늘부터예요.", (Job.Warrior, "방금 도장 찍었어요. 이제 바로 성문 밖으로 나가도 되죠?"), (Job.Guardian, "무사히 마쳤습니다. 오늘부로 저도 이 마을의 길드 사람입니다."), (Job.Mage, "등록이야 당연히 끝냈죠. 접수원이 절 보고 반기던데요."), (Job.Priest, "네, 마르그리트 씨가 친절하게 도와주셔서 오늘부터 모험가예요."))
                .Say("olga", "…장하구나. 실은 요새 성문 바깥이 영 시끄럽단다.")
                .Say("olga", "문지기 보른이가 성문 밖 길목을 지키며 애를 먹고 있을 게다.")
                .Say("olga", "다른 일 하기 전에 거기 먼저 들러서 일손을 좀 보태 주거라.")
                .Hero("알겠어요.", (Job.Warrior, "성문 밖 말이죠? 알았어요, 지금 바로 달려가죠."), (Job.Guardian, "잘 알겠습니다. 날이 차니 촌장님은 안으로 들어가 계십시오."), (Job.Mage, "무뚝뚝한 보른 아저씨요? …뭐, 가벼운 일일 테니 금방 끝내고 올게요."), (Job.Priest, "네, 보른 아저씨가 다치지 않으셨나 얼른 다녀올게요."));
            nodes["intro"].Effect = "flag:intro";

            // ───────── 테오 (농부) ─────────
            N("farmer.talk")
                .Say("farmer", "아유, 길드에서 오신 양반이구먼.")
                .Say("farmer", "내 피땀 흘린 밭고랑 좀 봐요. 밤사이에 구골 떼가 다 즈려밟고 지나갔어.")
                .Say("farmer", "…이래서야 올해 농사는 완전히 글렀지 뭐.")
                .Hero("구골이 여기까지요?", (Job.Warrior, "남의 밭을 망쳐 놓은 놈들, 어느 쪽으로 도망갔어요?"), (Job.Guardian, "농작물 피해는 길드에 정식으로 보고하십시오. 제가 직접 전달하겠습니다."), (Job.Mage, "밭고랑 망가진 게 문제가 아니라, 놈들이 왜 산에서 내려왔는지가 핵심이죠."), (Job.Priest, "세상에… 밭도 밭이지만 아저씨는 다치신 데 없으세요?"));
            N("farmer-1.offer")
                .Say("farmer", "문지기 보른 양반 부탁으로 길목 정찰을 다녀왔다며?")
                .Say("farmer", "그럼 그 망할 구골 녀석들 본진이 어딘지도 똑똑히 알겠네.")
                .Say("farmer", "남은 밭마저 다 짓밟히기 전에 본진을 좀 싹 쓸어 줘요.")
                .Say("farmer", "길드 보수 말고도 내가 섭섭지 않게 품삯을 따로 챙겨 줄게.")
                .Hero("알았어요.", (Job.Warrior, "당장 가서 싹 쓸어 주지. 본진 위치가 어디야?"), (Job.Guardian, "기꺼이 맡겠습니다. 농부의 땀이 서린 밭은 지켜야 마땅하니까요."), (Job.Mage, "따로 주시는 품삯, 기대할게요. 이 몸이 직접 움직이는 거니까요."), (Job.Priest, "네, 걱정 마세요. 아저씨의 소중한 밭은 저희가 지킬게요."))
                .Pick("염려 마세요, 저희가 맡을게요.", "farmer-1.accepted", "accept:farmer-1")
                .Pick("보른 아저씨한테 먼저 가 보고 올게요.", "farmer-1.later");
            N("farmer-1.accepted")
                .Say("farmer", "아이고, 정말 고마워요.")
                .Say("farmer", "일 끝나거든 마을 우물가로 와요. 거기서 물 길으며 기다릴 테니.");
            N("farmer-1.later")
                .Say("farmer", "그래요, 급한 일부터 봐요. 땅이야 어디 도망가겠소.")
                .Say("farmer", "…문제는 구골 녀석들이 오늘 밤에 또 몰려온다는 거지만.");
            N("farmer-1.wait")
                .Say("farmer", "본진 소탕은 아직 안 끝났지?")
                .Say("farmer", "내 밭 때문에 너무 서두르진 말아요. 사람 다치면 그게 더 큰 손해니까.");
            N("farmer-1.report")
                .Say("farmer", "…허어, 밤바람이 참 조용하네.", "smile")
                .Say("farmer", "지긋지긋하게 밭고랑 밟아 대던 소리가 이제 하나도 안 들려.")
                .Say("farmer", "자, 약속한 품삯이오. 농사꾼 주머니라 많진 않아요.")
                .Hero("고마워요.", (Job.Warrior, "충분해요. 다음에 놈들이 또 밭을 밟거든 언제든 불러요."), (Job.Guardian, "감사히 받겠습니다. 앞으로는 밭이 무사할 겁니다."), (Job.Mage, "수고에 비해 많진 않다니 좀 아쉽지만… 뭐, 성의를 봐서 받을게요."), (Job.Priest, "이제 안심하고 무너진 밭을 다시 일구실 수 있겠네요."));
            nodes["farmer-1.report"].Effect = "report:farmer-1";
            N("farmer.after")
                .Say("farmer", "저기 좀 봐요! 짓밟혔던 자리에 파릇파릇하게 새싹이 돋아났어요.", "smile")
                .Say("farmer", "…다 당신들 덕분이오. 정말 고마워요, 길드 양반.");

            // ───────── 말로 (토벌대원) ─────────
            N("guard.talk")
                .Say("guard", "앗, 모험가 길드 소속이신가요?")
                .Say("guard", "이 선 너머부터는 저희 관문 토벌대가 관할하는 위험 구역입니다.")
                .Say("guard", "…무너진 관문 안쪽에 정체불명의 기사가 진을 치고 있습니다. 보어스라는 자예요.")
                .Say("guard", "길드 접수대에서 정식 토벌 의뢰를 받으셨다면, 저 앞의 관문으로 진입하시면 됩니다.")
                .Hero("알았어.", (Job.Warrior, "그 기사가 바로 저 안에 있다고? 지금 당장 들어가도 되지?"), (Job.Guardian, "전우인 토벌대를 홀로 두고 등 돌리지 않겠습니다. 함께 싸우죠."), (Job.Mage, "보어스라니, 기사 이름부터가 영 둔탁하고 촌스럽기 짝이 없네요."), (Job.Priest, "대치하시느라 고생이 많으시네요. 토벌대 중에 다친 분은 없으세요?"));

            // ───────── 베르타 (여관 주인) ─────────
            N("innkeeper.talk")
                .Say("innkeeper", "어서 와요, 다들 수고가 많네요.")
                .Say("innkeeper", "쉴 방은 위층이고, 카드 덱 정리는… 저기 계단 옆 탁자에서 하면 돼요.")
                .Say("innkeeper", "길드 모험가들은 여관만 오면 늘 카드 붙잡고 밤을 새우더라고요.")
                .Hero("덱 좀 볼게요.", (Job.Warrior, "머리 아프게 밤새는 건 안 해요. 대충 보고 바로 잘 건데요."), (Job.Guardian, "소란 피우지 않고 조용히 머물다 가겠습니다."), (Job.Mage, "밤새워 짤 필요가 있나요? 제 완벽한 머리로는 한 번에 끝나는걸요."), (Job.Priest, "다른 손님들 깨지 않게 조용히 정리할게요."));
            N("innkeeper-1.offer")
                .Say("innkeeper", "아까 남쪽 해안 마을에서 피난 온 손님이 묵어 갔어요.")
                .Say("innkeeper", "글쎄, 그 바닷가까지 구골 녀석들이 기어 나왔다지 뭐예요.")
                .Say("innkeeper", "급히 길드에 의뢰를 올렸는데, 거리가 멀다고 선뜻 나서는 사람이 없대요.")
                .Say("innkeeper", "…혹시 한번 가 줄 수 있어요?")
                .Pick("걱정 마세요, 저희가 갈게요.", "innkeeper-1.accepted", "accept:innkeeper-1")
                .Pick("여정 준비 좀 하고 올게요.", "innkeeper-1.later");
            N("innkeeper-1.accepted")
                .Say("innkeeper", "아이고, 고마워라.")
                .Say("innkeeper", "무사히 돌아오면 속 풀리게 따뜻한 국물 하나 내줄게요.");
            N("innkeeper-1.later")
                .Say("innkeeper", "그래요, 천천히 준비해요. 쉴 방은 늘 비워 둘게요.");
            N("innkeeper-1.wait")
                .Say("innkeeper", "해안가 정찰은 아직 출발 안 했죠?")
                .Say("innkeeper", "너무 서두르지 말아요. 바다는 어디 안 도망가니까요.");
            N("innkeeper-1.report")
                .Say("innkeeper", "다치지 않고 잘 돌아왔네요.", "smile")
                .Say("innkeeper", "…자, 이건 약속한 수고비예요.")
                .Say("innkeeper", "김 모락모락 나는 따뜻한 국물은 저쪽 식탁에 차려 뒀어요.")
                .Hero("고마워요.", (Job.Warrior, "잘 먹을게요. 다음에 곤란한 손님 오면 또 불러요."), (Job.Guardian, "대접에 감사드립니다. 해안에서 온 손님께도 무사히 끝났다고 전해 주십시오."), (Job.Mage, "해안가 구골 정도야 가벼운 산책이었죠."), (Job.Priest, "그 손님분께 이제 안심하고 고향에 가셔도 된다고 전해 주세요."));
            nodes["innkeeper-1.report"].Effect = "report:innkeeper-1";
            N("innkeeper.after")
                .Say("innkeeper", "해안 마을 손님이 눈물 글썽이며 고맙다더라고요.", "smile")
                .Say("innkeeper", "…기분이에요, 오늘 하루는 방값 안 받을게요. 오늘만이에요!");

            // ───────── 니나 (보급소 점원) ─────────
            N("shopkeeper.talk")
                .Say("shopkeeper", "어서 오세요, 길드 보급소예요.")
                .Say("shopkeeper", "모아 오신 증표를 주시면 자물쇠 잠긴 보급 상자를 열어 드려요.")
                .Say("shopkeeper", "…안에서 어떤 장비나 카드가 나올지는 저도 열어 보기 전엔 몰라요.")
                .Hero("열어 볼게요.", (Job.Warrior, "복잡한 건 몰라도 되고, 무조건 센 거면 돼."), (Job.Guardian, "무엇이 나오든 하늘의 운에 맡기겠습니다."), (Job.Mage, "당연히 최고급 물품이 나오겠죠. 이 몸이 직접 여는 상자인데."), (Job.Priest, "두근거리네요. 조심해서 열어 볼게요."));

            // ───────── 그레그 (대장장이) ─────────
            N("smith.talk")
                .Say("smith", "뭔가.")
                .Say("smith", "카드나 무기 강화라면 저쪽 모루와 작업대를 써라.")
                .Say("smith", "주머니에 강화 재료도 없으면 바쁘니까 말 걸지 마.")
                .Hero("…알았어요.", (Job.Warrior, "내 카드 좀 강화해 줘. 아주 무식하게 센 걸로."), (Job.Guardian, "강화에 필요한 재료는 빠짐없이 챙겨 왔습니다."), (Job.Mage, "말 걸지 말라니요. 돈 쓰러 온 손님한테 태도가 너무 불친절하네요."), (Job.Priest, "네… 방해 안 되게 조용히 작업대만 쓸게요."));
            N("smith-1.offer")
                .Say("smith", "쯧, 담금질할 쇠가 바닥났다.")
                .Say("smith", "광산 쪽 골드 던전에 사는 요정 놈들이 순도 높은 금과 쇠를 물고 다니지.")
                .Say("smith", "가서 몇 마리 때려잡고 광석 좀 털어 와.")
                .Say("smith", "…구해 오면 카드 강화 한 번은 재료비 안 받고 공짜로 해 주지.")
                .Pick("좋아, 당장 가지.", "smith-1.accepted", "accept:smith-1")
                .Pick("바빠서 나중에.", "smith-1.later");
            N("smith-1.accepted")
                .Say("smith", "의뢰는 「골드 던전 초급」이다.")
                .Say("smith", "길드 게시판에 붙여 뒀어.");
            N("smith-1.later")
                .Say("smith", "…그래, 마음대로.");
            N("smith-1.wait")
                .Say("smith", "광석은 아직이군.")
                .Say("smith", "괜히 서두르진 마. 쇠는 하루 이틀 늦는다고 안 썩어.");
            N("smith-1.report")
                .Say("smith", "…제법 쓸 만한 놈으로 잡아 왔군.")
                .Say("smith", "자, 네 몫의 재료다. 받아.")
                .Say("smith", "약속대로 강화 한 번은 내 몫으로 해 준다. 잊지 말고 써.")
                .Hero("고마워.", (Job.Warrior, "약속한 거니까 누구보다 제일 세게 두드려 줘."), (Job.Guardian, "장인의 약속, 잊지 않고 기억하겠습니다."), (Job.Mage, "고작 한 번이요? 제가 흘린 땀을 생각하면 세 번은 공짜로 해 주셔야죠."), (Job.Priest, "귀한 재료까지 나눠 주셔서 정말 고맙습니다."));
            nodes["smith-1.report"].Effect = "report:smith-1";
            N("smith.after")
                .Say("smith", "네 덕에 화로에 넣을 쇠는 당분간 넉넉해.")
                .Say("smith", "…고맙다.");

            // ───────── 이스터에그 (새 맵) ─────────
            N("egg.oldsign")
                .Hero("옛 표지판. 글자가 지워졌다.", (Job.Warrior, "…다 지워져서 한 글자도 못 읽겠네. 그냥 가자고."), (Job.Guardian, "세월에 깎인 옛 글씨로군. 화살표가 남쪽 관문 방향을 가리키고 있다."), (Job.Mage, "남들 눈엔 다 지워진 낙서겠지만, 마력의 흔적을 읽는 제 눈엔 선명히 보이네요."), (Job.Priest, "이렇게 외진 길목에 대체 누가 길 안내 표지판을 세워 두었을까요…"))
                .Say("sign", "(부러진 나무판의 화살표 하나가 묵묵히 남쪽 관문을 가리킨다)");
            nodes["egg.oldsign"].Effect = "flag:egg:oldsign";
            N("egg.altar")
                .Hero("옛 제단. 나침반 문양이 여기도 있다.", (Job.Warrior, "…음산한 게 꼭 뒤에서 뭔가 튀어나올 것 같은데."), (Job.Guardian, "마모된 길드 문양이 남아 있군. 아랫마을의 것보다 훨씬 오래된 양식이다."), (Job.Mage, "어라, 여기 새겨진 나침반도 북쪽이 틀어져 있어. 이건 단순한 우연이 아니네."), (Job.Priest, "…마음이 차분해질 만큼 조용하네요. 숨 좀 고르게 잠깐만 서 있을게요."))
                .Say("altar", "(제단 앞에 서자 매섭게 불던 산바람이 거짓말처럼 멎는다)");
            nodes["egg.altar"].Effect = "flag:egg:altar";
            N("egg.letter")
                .Hero("책장 사이에 편지가 있다.", (Job.Warrior, "…남의 집 편지는 훔쳐보는 거 아니야."), (Job.Guardian, "주인의 허락 없는 서신 열람은 예의가 아니지. 조용히 덮어 두자."), (Job.Mage, "무슨 사연인지 읽어 보고 싶은데요. …아뇨, 교양 있는 제가 참죠."), (Job.Priest, "어머, 이 삐뚤빼뚤하면서도 다정한 글씨는 핍 아버지의…"))
                .Say("letter", "「사랑하는 핍에게. 아빠 올 때까지 노란 고양이 밥 챙겨 주는 거 잊지 말고.」");
            nodes["egg.letter"].Effect = "flag:egg:letter";
            // 편지를 본 뒤 핍에게 말을 걸면 한 번만
            N("pip.if.egg:letter")
                .Say("pip", "어? 아까 우리 집에 몰래 들어갔었어?")
                .Say("pip", "…책상 위에 있던 아빠 편지도 봤어?")
                .Hero("응. 고양이 밥 얘기.", (Job.Warrior, "슬쩍 봤어. 아빠 말대로 고양이 밥 거르지 말고 잘 챙겨 줘!"), (Job.Guardian, "허락 없이 보게 되어 미안하다. 소중히 덮어 두었어."), (Job.Mage, "펼쳐져 있길래 봤죠. 급하게 썼는지 글씨가 영 삐뚤빼뚤하던데."), (Job.Priest, "응, 우연히 봤어. 핍 아버지가 우리 핍 생각을 정말 많이 하시더라."))
                .Say("pip", "……응, 맞아.", "smile")
                .Say("pip", "고양이 밥그릇은 내가 매일매일 채워 주고 있어!", "smile");
            nodes["pip.if.egg:letter"].Effect = "flag:seen:egg:letter:pip";

            // ───────── 로완 (은둔자, 산길) ─────────
            N("hermit.talk")
                .Say("hermit", "……아랫마을 길드에서 온 아이들이냐.")
                .Say("hermit", "이 산길은 위로 올라갈수록 바람도 세고 험하단다.")
                .Say("hermit", "…얼어붙은 몸이나 녹이게 따뜻한 약차나 한잔 마시고 가거라.")
                .Hero("고맙습니다.", (Job.Warrior, "차 마실 시간은 없고, 이 산 꼭대기에 뭐가 있는지나 알려 줘요."), (Job.Guardian, "호의에 감사히 한 잔만 축이겠습니다. 갈 길이 멀어서요."), (Job.Mage, "촌스러운 약차요? …뭐, 이 차가운 산공기엔 나름대로 운치 있게 어울리네요."), (Job.Priest, "대접해 주셔서 고맙습니다. 찻물이 정말 따뜻하고 향긋하네요."));
            N("hermit-1.offer")
                .Say("hermit", "요 며칠 저 위쪽 고봉 너머가 영 수상쩍어.")
                .Say("hermit", "인적 끊긴 지 오래인 봉우리에서 밤마다 푸른 불빛이 어른거린다.")
                .Say("hermit", "젊은 너희가 나 대신 한번 올라가서 살펴봐 줄래.")
                .Say("hermit", "…나는 찬 바람 맞으면 시린 무릎이 말을 안 들어서 말이야.")
                .Pick("걱정 마세요, 저희가 가 볼게요.", "hermit-1.accepted", "accept:hermit-1")
                .Pick("채비를 마치고 다음에요.", "hermit-1.later");
            N("hermit-1.accepted")
                .Say("hermit", "발밑의 얼음길 조심해라.")
                .Say("hermit", "험한 산은 어른이든 아이든 봐주지 않는다.");
            N("hermit-1.later")
                .Say("hermit", "…그래, 서두를 건 없지.");
            N("hermit-1.wait")
                .Say("hermit", "고봉 정찰은 아직이냐.")
                .Say("hermit", "조급해 마라. 산은 천 년이 가도 안 도망가니까.");
            N("hermit-1.report")
                .Say("hermit", "…그래, 밤마다 흔들리던 그 불빛의 정체는 봤냐.")
                .Say("hermit", "구골 떼가 피워 둔 것이었군.")
                .Say("hermit", "자, 이거 받아라. 내가 봄에 직접 캐서 말려 둔 산나물이다.")
                .Hero("고맙습니다.", (Job.Warrior, "귀신 불빛이라도 되는 줄 알았더니 그냥 구골 놈들 모닥불이던데요."), (Job.Guardian, "귀한 나물을 받겠습니다. 봉우리 위쪽은 앞으로도 제가 주시하죠."), (Job.Mage, "마력석이 아니라 말린 산나물이라니… 뭐, 건강엔 좋겠네요."), (Job.Priest, "향이 참 좋네요. 여관에 돌아가서 다 같이 맛있게 잘 먹을게요."));
            nodes["hermit-1.report"].Effect = "report:hermit-1";
            N("hermit.after")
                .Say("hermit", "찻물 다 식는다. 이리 와서 좀 앉거라.", "smile")
                .Say("hermit", "…오두막 뒤쪽 풀밭 아래에 옛날 물건을 하나 묻어 뒀다. 파서 가져가.");
            nodes["hermit.after"].Effect = "hint:pass";

            // ───────── 엘리아스 (학자, 옛 성터) ─────────
            N("scholar.talk")
                .Say("scholar", "아, 반갑습니다! 모험가 길드 분이시군요!", "smile")
                .Say("scholar", "발밑을 보세요. 여기가 바로 옛 성터이자 최초의 길드 유적지예요.")
                .Say("scholar", "바닥에 새겨진 이 거대한 나침반 문양, 또렷이 보이시죠?")
                .Say("scholar", "지금 마을 광장에 있는 것보다 최소 백 년은 더 앞선 양식이에요!")
                .Hero("백 년이요?", (Job.Warrior, "백 년 전이고 뭐고, 그래서 여기선 어떤 괴물이 튀어나오는데?"), (Job.Guardian, "우리 길드의 깊은 뿌리가 서린 곳이군요. …경건한 마음으로 둘러보겠습니다."), (Job.Mage, "겨우 백 년이요? 풍화된 돌의 결을 보세요, 최소 이백 년은 넘었잖아요."), (Job.Priest, "이렇게 높은 산속에서 옛날엔 대체 어떤 분들이 살았던 걸까요…"));
            N("scholar.inquire")
                .Say("scholar", "네? 마법사님께서 직접 고대 비문을 해석해 보신다고요?")
                .Say("scholar", "저… 저기 무너진 오른쪽 기둥을 봐 주세요!")
                .Say("scholar", "세월에 깎여 나가서 글자가 반쯤만 남아 있거든요.")
                .Hero("…더듬더듬 읽어 보니 「북을 잃은 자」라고 적혀 있네.", (Job.Mage, "흥, 이 정도야… 「북을 잃은 자」라고 적혀 있네요. 떨어져 나간 나머지 조각은 저 바위 밑에 깔려 있고요."))
                .Say("scholar", "…네? 바위 밑에 조각이 있다고요? 세상에, 거기 낡은 상자가 같이 묻혀 있었는데!", "smile");
            nodes["scholar.inquire"].Effect = "hint:ruins";
            N("scholar-1.offer")
                .Say("scholar", "저기, 실력 있는 길드 분들께 꼭 드릴 부탁이 하나 있어요.")
                .Say("scholar", "저 고봉 꼭대기에 있는 고대 제단을 두 눈으로 직접 조사하고 싶은데…")
                .Say("scholar", "구골들이 진을 치고 있어서 학자인 저 혼자선 도저히 무서워서 못 가겠어요.")
                .Say("scholar", "올라가는 길목의 괴물들만 좀 쓸어 주시면, 뒤따라 올라가서 연구할게요.")
                .Pick("걱정 마세요, 길을 싹 쓸어 드릴게요.", "scholar-1.accepted", "accept:scholar-1")
                .Pick("지금은 바빠서 나중에요.", "scholar-1.later");
            N("scholar-1.accepted")
                .Say("scholar", "정말 고마워요! 생명의 은인이세요!", "smile")
                .Say("scholar", "제단의 역사적 기록은 제가 책임지고 남길게요.");
            N("scholar-1.later")
                .Say("scholar", "네… 천천히 오세요. 전 여기서 탁본이나 뜨며 기다릴게요.");
            N("scholar-1.wait")
                .Say("scholar", "고봉 길목 정리는 아직이죠? 괜찮아요, 재촉하는 거 아니에요.")
                .Say("scholar", "기다리는 동안 저는 여기 기둥 비문이나 한 줄 더 읽고 있을게요.");
            N("scholar-1.report")
                .Say("scholar", "세상에, 벌써 꼭대기까지 길을 뚫고 올라가셨어요?!", "smile")
                .Say("scholar", "그럼 저도 이제 안심하고 짐을 챙겨서…")
                .Say("scholar", "…아, 맞다! 이거, 아까 비문 기둥 밑을 파다가 나온 유물이에요.")
                .Say("scholar", "옛 길드에서 쓰던 물건 같으니 당연히 길드 분께 드릴게요.")
                .Hero("고마워요.", (Job.Warrior, "고마워. 꼭대기에 또 성가신 놈들이 나타나면 언제든 불러."), (Job.Guardian, "귀한 유물을 잘 쓰겠습니다. 학자님의 훌륭한 연구 기록도 기대하죠."), (Job.Mage, "비문 해석부터 길 뚫기까지 제 공이 제일 큰 거 아시죠? 논문 첫 줄에 제 이름 꼭 쓰세요."), (Job.Priest, "산길이 미끄러우니까 발밑 조심해서 천천히 올라가세요."));
            nodes["scholar-1.report"].Effect = "report:scholar-1";
            N("scholar.after")
                .Say("scholar", "제단에 직접 다녀왔어요! 전설 속의 유적이 정말로 거기 있었어요!", "smile")
                .Say("scholar", "…이 연구가 책으로 묶여 나오면, 첫 장에 네 분의 이름을 꼭 적어 넣을게요.");

            // ───────── 브람 (사냥꾼, 언덕길) ─────────
            N("hunter.talk")
                .Say("hunter", "…여긴 내 사냥터다. 발소리 죽이고 조용히 걸어.")
                .Say("hunter", "특히 저 언덕 위에 서 있는 큰 나무는 절대 건드리지 마.")
                .Say("hunter", "사냥감들이 바람 피하며 쉬어 가는 자리야.")
                .Hero("알았어요.", (Job.Warrior, "사냥터라고? 여기서 주로 어떤 덩치 큰 놈들을 잡는데?"), (Job.Guardian, "사냥터의 법도를 존중하겠습니다. 숨을 죽이고 조용히 지나가죠."), (Job.Mage, "평범한 고목 하나를 두고 참 유난스럽게도 구시네요."), (Job.Priest, "동물들이 쉬는 곳이군요. 네, 놀라지 않게 살금살금 걸을게요."));
            N("hunter-1.offer")
                .Say("hunter", "요정 숲 안쪽 길목에 내가 쳐 둔 사냥 덫들이 있어.")
                .Say("hunter", "그런데 눈먼 구골 떼가 몰려와선 덫을 다 밟아 망가뜨려 놨어.")
                .Say("hunter", "네가 숲 안쪽까지 들어가서 그 성가신 놈들을 싹 정리해 줘.")
                .Say("hunter", "…해 주면 지난주에 잡은 짐승 가죽값을 반으로 나눠 주지.")
                .Pick("좋아요, 깔끔하게 정리할게요.", "hunter-1.accepted", "accept:hunter-1")
                .Pick("갈 길이 바빠서 다음에요.", "hunter-1.later");
            N("hunter-1.accepted")
                .Say("hunter", "아직 안 부서진 내 덫은 실수로라도 밟지 말고.");
            N("hunter-1.later")
                .Say("hunter", "…마음대로 그러든가.");
            N("hunter-1.wait")
                .Say("hunter", "요정 숲 안쪽 정리. 아직 안 끝났지.");
            N("hunter-1.report")
                .Say("hunter", "…숲이 오랜만에 조용하네.")
                .Say("hunter", "자, 가죽 판 값이다. 약속한 몫이니 챙겨.")
                .Hero("고마워요.", (Job.Warrior, "시킨 대로 바닥 잘 보고 다녀서 남은 덫은 하나도 안 밟았어."), (Job.Guardian, "정당한 보수, 잘 받겠습니다. 앞으로도 이 숲을 잘 지켜 주십시오."), (Job.Mage, "고생하며 구골을 쓸어 준 대가치곤 가죽값이 영 적네요."), (Job.Priest, "망가진 덫을 다시 고치실 때 손 다치지 않게 조심해서 놓으세요."));
            nodes["hunter-1.report"].Effect = "report:hunter-1";
            N("hunter.after")
                .Say("hunter", "네 덕에 사냥 덫이 다시 제대로 돌아간다.")
                .Say("hunter", "…고맙다.");

            // ───────── 두 번째 줄기 ─────────
            N("innkeeper-2.offer")
                .Say("innkeeper", "저기, 전에 왔던 해안 마을 손님이 또 찾아왔어요.")
                .Say("innkeeper", "이번엔 바닷가 동굴에 구골 본진이 있는 걸 봤대요.")
                .Say("innkeeper", "…미안하지만 한 번만 더 부탁해도 될까요?")
                .Pick("물론이죠, 바로 갈게요.", "innkeeper-2.accepted", "accept:innkeeper-2")
                .Pick("단단히 준비하고 올게요.", "innkeeper-2.later");
            N("innkeeper-2.accepted")
                .Say("innkeeper", "늘 고마워요. 돌아올 때까지 방은 깨끗이 비워 둘게요.");
            N("innkeeper-2.later")
                .Say("innkeeper", "그래요, 단단히 챙겨서 가요. 바다는 안 도망가니까요.");
            N("innkeeper-2.wait")
                .Say("innkeeper", "해안가 본진 소탕은 아직이죠?")
                .Say("innkeeper", "빈속으로 가지 말고 밥은 든든히 먹고 가요.");
            N("innkeeper-2.report")
                .Say("innkeeper", "…본진까지 싹 끝내고 왔네요.", "smile")
                .Say("innkeeper", "해안 손님이 떠나면서 이걸 두고 갔어요. 꼭 전해 달라면서요.")
                .Say("innkeeper", "따뜻한 밥과 국은 늘 준비돼 있으니 편히 먹어요.")
                .Hero("고마워요.", (Job.Warrior, "본진까지 싹 쓸어버렸으니 해안가도 한동안은 조용할 거예요."), (Job.Guardian, "귀한 사례군요. 나중에 그 손님께 안부를 전해 주십시오."), (Job.Mage, "본진이라고 해 봤자 제 마법 앞에서는 한 줌 재였죠."), (Job.Priest, "다행이에요. 그 손님분도 이제 두 발 뻗고 편히 주무시겠네요."));
            nodes["innkeeper-2.report"].Effect = "report:innkeeper-2";

            N("guard-1.offer")
                .Say("guard", "길드 모험가님! 저… 염치 불고하고 긴히 부탁드릴 일이 있습니다.")
                .Say("guard", "남쪽 해안가 마을에도 보어스 같은 괴이한 기사가 나타났다는 급보입니다.")
                .Say("guard", "하지만 저희 토벌대는 이 관문 방어선을 한시도 비울 수가 없어서요.")
                .Say("guard", "…저희 대신 해안으로 가 주실 수 있을까요.")
                .Pick("걱정 마, 우리가 갈게.", "guard-1.accepted", "accept:guard-1")
                .Pick("지금은 곤란하고 다음에.", "guard-1.later");
            N("guard-1.accepted")
                .Say("guard", "정말 감사합니다! 큰 짐을 덜었어요!", "smile")
                .Say("guard", "길드 분들이 나서 주셨다고 대장님께 즉시 보고하겠습니다.");
            N("guard-1.later")
                .Say("guard", "…네, 알겠습니다. 우선 이 관문은 저희가 죽을힘을 다해 막고 있겠습니다.");
            N("guard-1.wait")
                .Say("guard", "해안에 나타난 기사 나제즈다… 아직 토벌 전이시죠?")
                .Say("guard", "상당한 강적이라 들었습니다. 부디 무리하진 마세요.");
            N("guard-1.report")
                .Say("guard", "세상에, 해안의 기사를 정말로 쓰러뜨리셨다고요?!", "smile")
                .Say("guard", "…원래라면 저희 토벌대가 맡았어야 할 몫이었는데 면목이 없습니다.")
                .Say("guard", "자, 이거 받으십시오. 저희 대장님이 꼭 전해 드리라고 하신 보수입니다.")
                .Hero("고마워.", (Job.Warrior, "별거 아니었어. 다음에 또 다른 기사가 나타나면 제일 먼저 알려 줘."), (Job.Guardian, "자책 마십시오. 토벌대의 본분은 이 관문을 지키는 것이며, 훌륭히 해내셨습니다."), (Job.Mage, "토벌대의 몫이요? 발걸음도 마법도 제가 훨씬 더 빠른걸요."), (Job.Priest, "대장님께 보수 감사히 잘 받았다고 꼭 안부 전해 주세요."));
            nodes["guard-1.report"].Effect = "report:guard-1";
            N("guard.after")
                .Say("guard", "네 분의 무용담이 저희 토벌대 막사에까지 쫙 퍼졌어요.", "smile")
                .Say("guard", "…저도 열심히 창술을 연마해서 언젠가 당신들처럼 될 겁니다.");

            N("smith-2.offer")
                .Say("smith", "망치질을 많이 했더니 쇠가 또 떨어졌다.")
                .Say("smith", "이번엔 광산 더 깊은 곳에 사는 요정 놈들 거라야 해.")
                .Say("smith", "…다녀오면 공짜 강화, 한 번 더 해 주지.")
                .Pick("맡겨 둬, 지금 가지.", "smith-2.accepted", "accept:smith-2")
                .Pick("정비가 필요해서 나중에.", "smith-2.later");
            N("smith-2.accepted")
                .Say("smith", "이번엔 「골드 던전 중급」이다.")
                .Say("smith", "역시 게시판에 있어.");
            N("smith-2.later")
                .Say("smith", "…그래.");
            N("smith-2.wait")
                .Say("smith", "깊은 곳 광석은 아직이군.");
            N("smith-2.report")
                .Say("smith", "…이번에도 묵직하게 잡아 왔군.")
                .Say("smith", "손질한 재료다. 받아 가.")
                .Say("smith", "…고맙다. 내 입으로 고맙다는 말, 오늘로 두 번째다.")
                .Hero("고마워.", (Job.Warrior, "이번에도 화끈하고 세게 두드려 주는 거 잊지 마."), (Job.Guardian, "두 번째 약조 또한 소중히 기억하겠습니다."), (Job.Mage, "두 번째 심부름인데 이번엔 두 배로 더 강하게 벼려 주셔야죠."), (Job.Priest, "아저씨 망치 소리가 다시 힘차져서 다행이에요. 고맙습니다."));
            nodes["smith-2.report"].Effect = "report:smith-2";

            N("scholar-2.offer")
                .Say("scholar", "큰일 났어요! 들뜬 마음으로 제단에 올라갔더니… 웬 시커먼 기사가 버티고 있었어요.")
                .Say("scholar", "살기가 어찌나 무섭던지 저는 수첩도 버리고 그냥 산 아래로 도망쳐 왔고요.")
                .Say("scholar", "…죄송하지만 그 기사도 어떻게 좀 부탁드려도 될까요.")
                .Pick("저희가 맡을게요.", "scholar-2.accepted", "accept:scholar-2")
                .Pick("준비 좀 하고 나중에요.", "scholar-2.later");
            N("scholar-2.accepted")
                .Say("scholar", "부디 조심하세요! 보통내기가 아니었어요!")
                .Say("scholar", "이번 영웅담도 제 수첩에 빠짐없이 기록으로 꼭 남길게요.");
            N("scholar-2.later")
                .Say("scholar", "네… 그 기사가 있는 한 저도 무서워서 더는 못 올라가요.");
            N("scholar-2.wait")
                .Say("scholar", "제단의 기사 라모락… 아직 토벌 전이시죠?")
                .Say("scholar", "제 연구 때문에 너무 무리하지는 마세요.");
            N("scholar-2.report")
                .Say("scholar", "그 무시무시한 기사를… 정말로 이기셨단 말이에요?", "smile")
                .Say("scholar", "…기사가 사라진 제단 밑바닥에서 이 오래된 상자를 찾았어요.")
                .Say("scholar", "틀림없는 고대 길드의 유산이에요. 자, 마땅히 받으세요.")
                .Hero("고마워요.", (Job.Warrior, "폼 잡던 기사치곤 생각보다 맷집이 약하던데 뭐."), (Job.Guardian, "신성한 옛 제단은 이제 다시 평온하고 조용할 겁니다."), (Job.Mage, "역사서에 꼭 쓰세요. 대마법사 뤼미에르의 이름을 누구보다 크게요."), (Job.Priest, "이제 위험한 건 없으니 마음 편히 올라가서 연구하셔도 돼요."));
            nodes["scholar-2.report"].Effect = "report:scholar-2";

            N("harley-1.offer")
                .Say("harley", "요즘 레이드 뛴다는 모험가 녀석들한테 팔아먹을 방한용품을 좀 떼왔는데 말이야.")
                .Say("harley", "…거기 사는 얼음 룡이란 놈이 얼마나 지독한지 알아야 물건값을 매기지.")
                .K("harley", "harley-1.offer.rumor1").K("harley", "harley-1.offer.rumor2")
                .Say("harley", "네가 슬쩍 가서 놈의 덩치나 찬 바람 세기 좀 보고 와 줘.")
                .Say("harley", "다녀오면 강화 재료는 섭섭지 않게 챙겨 줄게.")
                .Pick("좋아요, 한번 보고 올게요.", "harley-1.accepted", "accept:harley-1")
                .Pick("위험해 보이는데 다음에요.", "harley-1.later");
            N("harley-1.accepted")
                .Say("harley", "괜히 깊숙이 들어가지 말고 제일 만만한 입구 쪽으로 가.")
                .Say("harley", "내 물건 팔아주려다 비싸게 목숨 날리지 말고.");
            N("harley-1.later")
                .Say("harley", "…쯧, 이래서야 원, 장사가 영 안 되겠네.");
            N("harley-1.wait")
                .Say("harley", "빙결룡 글라키에스 구경은 아직인가?")
                .Say("harley", "천천히 준비해서 가. 만년설 얼음은 내일 간다고 안 녹아.");
            N("harley-1.report")
                .Say("harley", "오, 살아왔네! 그래, 직접 보니까 어때?")
                .Say("harley", "…허어, 덩치가 산만 하다고? 그럼 외투 값을 좀 더 올려 받아야겠구먼.", "smile")
                .Say("harley", "자, 여기 약속했던 귀한 재료야.")
                .Hero("고마워요.", (Job.Warrior, "덩치도 덩치인데, 입김 한 번에 뼈까지 얼어붙는 줄 알았어."), (Job.Guardian, "목숨을 걸고 들어가는 곳입니다. 장비 값은 부디 정직하게 매기십시오."), (Job.Mage, "이 몸이 직접 냉기를 맞으며 알아 온 정보니, 보수도 원래 두 배로 쳐 주셔야죠."), (Job.Priest, "정말 춥더라고요. 레이드 가시는 분들께 따뜻한 화로 같은 것도 꼭 파세요."));
            nodes["harley-1.report"].Effect = "report:harley-1";
            N("harley.after")
                .Say("harley", "네가 알려준 덕분에 레이드용 방한복이 날개 돋친 듯 팔려.", "smile")
                .Say("harley", "…그렇다고 네가 가져오는 재료 매입가를 올려 줄 생각은 없으니까 꿈도 꾸지 마.");

            N("olga-1.offer")
                .Say("olga", "철없는 핍 녀석이 자꾸만 위험한 숲 깊은 곳으로 들어가려고 해.")
                .Say("olga", "…거기 반짝이는 게 있다나 보더구나.")
                .Say("olga", "애가 큰일 치르기 전에 네가 먼저 가서 좀 살펴봐 주겠니.")
                .Pick("걱정 마세요, 다녀올게요.", "olga-1.accepted", "accept:olga-1")
                .Pick("급한 일만 끝내고 나중에요.", "olga-1.later");
            N("olga-1.accepted")
                .Say("olga", "부디 몸조심해라.")
                .Say("olga", "든든하게 밥은 꼭 챙겨 먹고 가고.");
            N("olga-1.later")
                .Say("olga", "…그래. 그때까지 핍 녀석은 내가 못 나가게 붙잡아 두마.");
            N("olga-1.wait")
                .Say("olga", "숲 깊은 곳은… 아직 안 다녀왔니.")
                .Say("olga", "무엇보다 다치지만 말아라.");
            N("olga-1.report")
                .Say("olga", "…다치지 않고 잘 돌아왔구나.", "smile")
                .Say("olga", "핍 녀석한테는 네가 대신 갔다 왔다고 비밀로 할란다.")
                .Say("olga", "이건 할미가 주는 수고비야. 사양 말고 받아라.")
                .Hero("고마워요.", (Job.Warrior, "핍이 혼자 가기엔 아직 한참 일러요. 위험하더라고요."), (Job.Guardian, "핍에게는 제가 따로 위험성을 잘 타이르겠습니다."), (Job.Mage, "어린애가 갔으면 큰일 날 뻔했네요. 제가 갔으니까 망정이지."), (Job.Priest, "핍이 나중에 어른이 되면, 그때 제가 같이 가 줄게요."));
            nodes["olga-1.report"].Effect = "report:olga-1";
            N("olga.after")
                .Say("olga", "요새는 핍이 숲에 가자는 얘기를 쏙 빼놓더구나.", "smile")
                .Say("olga", "…전부 네 덕분이다. 오늘 밥은 먹었니.");

            // ───────── 대표 캐릭터만: 브람과 대련 (가렌), 로완 위로 (셀린) ─────────
            N("hunter.spar")
                .Say("hunter", "…나랑 대련을 하겠다고?")
                .Say("hunter", "사냥용 활은 안 쓴다. 오직 맨손 격투야.")
                .Say("hunter", "뼈 부러져도 네 탓이다.")
                .Pick("바라던 바야, 해 보자.", "hunter.spar.go", "spar:hunter")
                .Pick("맨손은 흥미 없으니 다음에.", "hunter.spar.no");
            N("hunter.spar.go")
                .Say("hunter", "…눈빛이 좋군. 나무가 다치지 않게 언덕 아래 공터로 가자.");
            N("hunter.spar.no")
                .Say("hunter", "그래. 힘 뺄 시간에 조용히 사냥이나 하자고.");
            N("hermit.comfort")
                .Say("hermit", "……내 쑤시는 무릎은 어떻게 알았느냐.")
                .Say("hermit", "습한 산속에서 혼자 오래 살다 보면 뼈마디가 다 이렇지.")
                .Say("hermit", "…그래도 산을 지나는 이 중에 내 무릎 안부를 물어봐 준 건 네가 처음이다.", "smile")
                .Say("hermit", "이거 가져가라. 옛날에 산길에서 주운 건데 길드 문양이 찍혀 있더군.");
            nodes["hermit.comfort"].Effect = "flag:comfort:hermit|token:1";

            // ───────── 이스터에그 (확장 2) ─────────
            N("egg.stele")
                .Hero("비문이다. 글자가 반쯤 지워졌다.", (Job.Warrior, "…이게 글자야, 그림이야? 도통 못 읽겠네."), (Job.Guardian, "초대 길드원들이 남긴 옛 기록이군."), (Job.Mage, "비바람에 깎여 나간 고대 문자도 제 해독술 앞에서는 다 보여요."), (Job.Priest, "추운 산을 넘던 옛날 사람들을 위해 누가 정성껏 새겼을까요…"))
                .Say("stele", "「추위 속에 북을 잃은 자여, 멈추지 말고 여기서 새로운 길을 찾으라」");
            nodes["egg.stele"].Effect = "flag:egg:stele|hint:ruins";
            N("egg.view")
                .Hero("…마을이 다 보인다.", (Job.Warrior, "와, 위에서 보니까 우리 마을이 손바닥만 하네!"), (Job.Guardian, "저 멀리 성문이 보이는군. 내가 방패를 들고 끝까지 지켜야 할 곳이다."), (Job.Mage, "…높은 탑 위에서 내려다보던 것만큼이나 나쁘지 않네요, 이 풍경은."), (Job.Priest, "……소중한 사람들이 모두 저 작은 지붕들 아래에 모여 있구나."))
                .Say("view", "(가슴이 탁 트이는 절벽 끝으로 서늘하고 강한 바람이 불어온다)");
            nodes["egg.view"].Effect = "flag:egg:view|hint:summit";
            N("egg.poster")
                .Say("poster", "「신규 길드원 상시 모집. 출신 및 신분 불문. 뜻이 있다면 접수대로.」")
                .Hero("…이걸 보고 왔지.", (Job.Warrior, "열여덟 살 생일날 아침엔 이 벽보 말고, 게시판 쪽지 보고 달려갔지."), (Job.Guardian, "신분 불문이라. …명부에서 이름이 지워진 내게는 참으로 고마운 말이다."), (Job.Mage, "모집 공고문 글씨가 영 삐뚤빼뚤하네요. 뭐, 그래도 이 몸이 와 줬지만요."), (Job.Priest, "…저도 할머니 수레를 찾으려고 이 벽보 앞에서 한참을 망설였어요."));
            nodes["egg.poster"].Effect = "flag:egg:poster|hint:alley";
            N("egg.cane")
                .Hero("지팡이가 하나 더 있다. 새것이다.", (Job.Warrior, "어라, 튼튼한 새 지팡이가 있네? 할머니는 왜 이걸 안 쓰시지."), (Job.Guardian, "단단한 나무를 잘 깎았군. 손잡이 아래에 작은 글자가 새겨져 있다."), (Job.Mage, "쓰인 목재의 결이 꽤 좋네요. 투박하지만 누가 정성 들여 깎았지?"), (Job.Priest, "…어머, 손잡이 안쪽에 비뚤게 「핍」이라고 적혀 있어요."))
                .Say("cane", "(반질반질하게 사포질 된 손잡이에 「핍」이라는 한 글자가 깊게 새겨져 있다)");
            nodes["egg.cane"].Effect = "flag:egg:cane|hint:olgahouse";
            N("olga.if.egg:cane")
                .Say("olga", "…아까 내 방에 들어왔었니.")
                .Say("olga", "구석에 세워 둔 새 지팡이를 봤구나.")
                .Say("olga", "핍이 고사리손으로 직접 깎아 준 거란다. 아직 한 번도 안 썼어.")
                .Say("olga", "…닳을까 봐 아까워서 말이야.", "smile")
                .Hero("……네.", (Job.Warrior, "아끼지 말고 쓰세요. 닳으면 핍이 또 깎아 줄 텐데요."), (Job.Guardian, "할머니를 생각하는 마음이 참 기특한 손주입니다."), (Job.Mage, "…어린애가 깎은 것치곤 마감 솜씨가 그럭저럭 봐줄 만하던데요."), (Job.Priest, "쓰시는 모습을 보면 핍도 분명 기뻐할 거예요."));
            nodes["olga.if.egg:cane"].Effect = "flag:seen:egg:cane:olga";
            N("egg.ledger")
                .Say("ledger", "「외상 장부: 성문지기 보른 ─ 물푸레나무 창 자루 세 개. 아직 안 갚음.」")
                .Hero("보른 아저씨…", (Job.Warrior, "창 자루만 세 개째 외상이라니. 보른 아저씨도 참 많이도 부쉈네."), (Job.Guardian, "무인의 외상은 제때 갚아야 하는 법이지. 나중에 슬쩍 전해 주자."), (Job.Mage, "…단단한 창 자루를 세 개나. 성문 밖에서 대체 뭘 패고 다니는지 궁금하네요."), (Job.Priest, "보른 아저씨, 우리한테 쌈짓돈 주시느라 정작 본인 돈이 없으신 걸까…"));
            nodes["egg.ledger"].Effect = "flag:egg:ledger";
            N("born.if.egg:ledger")
                .Say("born", "…너, 잡화점 할리 녀석의 외상 장부 봤냐.")
                .Say("born", "동네방네 소문내지 마라. 이번 달 경비대 월급 나오면 다 갚을 거니까.")
                .Hero("알았어요.", (Job.Warrior, "창 자루만 세 개째 외상이던데, 대체 창을 어떻게 휘두르면 그렇게 부러져?"), (Job.Guardian, "타인의 치부는 발설하지 않습니다. 다만 빚은 조속히 갚으십시오."), (Job.Mage, "입을 다물어 드릴 수는 있죠. 입막음 값만 비싸게 쳐 주신다면요."), (Job.Priest, "…네, 아무한테도 말 안 할게요. 성문 지키시느라 부러진 거잖아요."));
            nodes["born.if.egg:ledger"].Effect = "flag:seen:egg:ledger:born";
            N("egg.spring")
                .Hero("샘물이 맑다.", (Job.Warrior, "물이 아주 맑은데, 이거 그냥 떠서 마실 수 있나?"), (Job.Guardian, "…전투의 피로를 씻어 내게 차가운 물로 손이라도 씻고 가자."), (Job.Mage, "잠깐, 이 맑은 물속에 옅은 마력이 돌고 있어요. 전설 속의 요정 샘이네요."), (Job.Priest, "……수도원의 얼어붙은 샘과 달리 여긴 따뜻하네요. 작은 소원, 하나만 빌어도 될까요."))
                .Say("spring", "(가만히 들여다보자 맑은 수면 위로 동그란 물결이 한 번 잔잔하게 일렁인다)");
            nodes["egg.spring"].Effect = "flag:egg:spring|hint:spring";

            // ───────── 마을 이야기: 이스터에그 8개를 보면 촌장이 들려준다 (표식 eggs:story는 8번째 에그에서 찍힌다) ─────────
            N("olga.if.eggs:story")
                .Say("olga", "…그새 마을 구석구석을 참 꼼꼼히도 돌아다녔구나.")
                .Say("olga", "길고양이부터 내 지팡이, 오래된 벽보까지 다 보았지.")
                .Say("olga", "사실 이 마을은 모험가 길드가 먼저 세운 곳이 아니란다.")
                .Say("olga", "갈 곳을 잃고 헤매던 사람들이 하나둘 모여서 만들어진 터전이지.")
                .Say("olga", "마을 한가운데 나침반 바늘이 정북쪽에서 살짝 틀어져 있는 건,")
                .Say("olga", "길드 건물이 아니라 저 아래 우물가의 샘을 가리키기 위해서야.")
                .Say("olga", "길 잃은 사람들이 목을 축이며 처음 안도했던 생명의 자리거든.")
                .Hero("……", (Job.Warrior, "…여기서 평생 자랐는데도 처음 듣는 좋은 얘기네요."), (Job.Guardian, "…근본을 잊지 않는 마음, 깊이 새겨 두겠습니다."), (Job.Mage, "나침반의 오차가 설계 실수가 아니라 그런 뜻이었군요?"), (Job.Priest, "…그런 깊은 뜻이 있었네요. 이따가 우물가에 한 번 더 가 볼게요."))
                .Say("olga", "오래 머물며 마음을 쓴 사람에게만 들려주는 옛날이야기다.")
                .Say("olga", "자, 이건 마을을 아껴 준 너희에게 주는 선물이야.");
            nodes["olga.if.eggs:story"].Effect = "flag:seen:eggs:story:olga|token:2";

            // ───────── 2일차: 의뢰가 끝날 때마다 마을 사람들이 한마디씩 (한 번만) ─────────
            N("olga.if.q:born-1:done")
                .Say("olga", "아까 보른이가 들러서 그러더라. 성문 앞 길목이 아주 조용해졌다고.", "smile")
                .Say("olga", "…애썼다, 고마워. 밥은 먹고 다니니.")
                .Hero("네. 먹었어요.", (Job.Warrior, "벌써 든든하게 먹었죠. 다음 일거리는 없어요?"), (Job.Guardian, "별말씀을요. 마땅히 해야 할 일을 했을 뿐입니다."), (Job.Mage, "조용해질 수밖에요. 누가 나섰는지 아시잖아요."), (Job.Priest, "네, 잘 먹었어요. 촌장님도 식사 거르지 마세요."));
            nodes["olga.if.q:born-1:done"].Effect = "flag:seen:q:born-1:done:olga";
            N("pip.if.q:clerk-boss:done")
                .SayTo("pip", "형… 아니 누나!", (Job.Warrior, "가렌 형!"), (Job.Guardian, "멋진 기사님!"), (Job.Mage, "마법사 누나!"), (Job.Priest, "셀린 누나!"))
                .Say("pip", "성문 밖의 무서운 나쁜 기사를 이겼다며? 진짜야?")
                .Say("pip", "우와, 나도 빨리 커서 모험가 길드에 들어갈래!", "smile")
                .Hero("그래. 열심히 해.", (Job.Warrior, "길드에 들어오려거든 그 엉성하게 쥔 나무칼부터 제대로 고쳐 잡아."), (Job.Guardian, "길드는 약한 자를 지키고 도리를 행하는 곳이다. 신중히 생각하고 오거라."), (Job.Mage, "네가 모험가를? 음… 아무리 노력해도 나처럼 완벽해지긴 어렵겠지만 말이야."), (Job.Priest, "그래, 멋진 모험가가 돼야지. 그때까지 밥 잘 먹고 다치지 말기야."));
            nodes["pip.if.q:clerk-boss:done"].Effect = "flag:seen:q:clerk-boss:done:pip";
            N("harley.if.q:born-2:done")
                .Say("harley", "어이, 성문 밖 구골 본진까지 싹 다 쓸어버렸다며?")
                .Say("harley", "행상인들이 다시 다니기 시작하니 이제야 장사가 좀 살겠구먼.", "smile")
                .Say("harley", "…물론 재료 사들이는 값은 어제랑 똑같아. 헛기대 마.")
                .Hero("알았어요.", (Job.Warrior, "치사하게 값 올려 달란 소리 안 해."), (Job.Guardian, "약속된 정직한 값만 치러 주신다면 불만 없습니다."), (Job.Mage, "상권이 살아난 게 전부 제 덕분이라는 건 알고 계시죠?"), (Job.Priest, "마을에 다시 활기가 돌고 장사가 잘되신다니 그걸로 됐어요."));
            nodes["harley.if.q:born-2:done"].Effect = "flag:seen:q:born-2:done:harley";
            N("guard.if.q:clerk-boss:done")
                .Say("guard", "……네? 관문 안쪽의 보어스를 단숨에 꺾으셨다고요?")
                .Say("guard", "저희 토벌대 정예가 한 달 내내 매달리고도 뚫지 못했던 상대인데….")
                .Say("guard", "…당장 대장님께 이 기쁜 소식을 보고하겠습니다!")
                .Hero("수고했어.", (Job.Warrior, "보어스 말고 다음 기사는 또 어디에 숨어 있어?"), (Job.Guardian, "그동안 방어선을 지킨 토벌대도 애썼습니다. 대장님께 그렇게 보고하십시오."), (Job.Mage, "한 달이나 걸렸다고요? 흥, 이 몸이 나서니 단 하루면 충분하던데요."), (Job.Priest, "무엇보다 토벌대원분들이 더 다치지 않으셔서 다행이에요."));
            nodes["guard.if.q:clerk-boss:done"].Effect = "flag:seen:q:clerk-boss:done:guard";
            N("shopkeeper.if.q:ines-1:done")
                .Say("shopkeeper", "아, 이네스 씨 부탁으로 요정 숲에 다녀오셨어요?")
                .Say("shopkeeper", "숲에서 새로운 재료가 들어오면 보급 상자 내용물도 좀 더 좋아져요.")
                .Say("shopkeeper", "…아마 그럴 거예요.")
                .Hero("그래요?", (Job.Warrior, "그래? 그럼 이번엔 진짜 좋은 거 나오게 잘 좀 열어 줘."), (Job.Guardian, "결과가 어떻든 담담히 운에 맡기죠."), (Job.Mage, "제가 고른 재료가 들어갔으니 내용물도 품격이 달라졌겠네요."), (Job.Priest, "좋은 카드가 나오길 기대해 볼게요."));
            nodes["shopkeeper.if.q:ines-1:done"].Effect = "flag:seen:q:ines-1:done:shopkeeper";
            BuildPrologue();
        }
    }
}
