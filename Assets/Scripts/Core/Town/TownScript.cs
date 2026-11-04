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
    public static class TownScript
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
            bool allDone = TownData.Quests.Where(x => x.Npc == npc.Key).All(x => TownProgress.Reported(profile, x));
            if (allDone && TownData.Quests.Any(x => x.Npc == npc.Key) && nodes.ContainsKey(npc.Key + ".after"))
                return npc.Key + ".after";
            return npc.Key + ".talk";
        }

        /// <summary>「살펴보기」 한 줄 (대표 캐릭터의 눈으로).</summary>
        public static string Observe(string npcKey, Job hero)
        {
            switch (npcKey)
            {
                case "clerk": return hero == Job.Mage ? "도장 찍는 손이 빠르다. 하루에 몇 번이나 찍을까." : "접수대 뒤 서류가 산처럼 쌓였는데, 손은 쉬지 않는다.";
                case "harley": return hero == Job.Guardian ? "값표가 지워진 자리가 있다. 흥정하라는 뜻이다." : "앞치마 주머니가 두둑하다. 장사가 잘되나 보다.";
                case "olga": return hero == Job.Priest ? "숄 끝이 닳았다. 오래 두른 것이다." : "지팡이를 짚고도 등이 꼿꼿하다.";
                case "pip": return "나무칼 손잡이에 끈을 감아 놨다. 누가 해 준 걸까.";
                case "born": return hero == Job.Warrior ? "창을 쥔 손에 굳은살. 쓸 줄 아는 사람이다." : "흉갑에 긁힌 자국이 많다. 전부 오래된 것이다.";
                case "ines": return hero == Job.Mage ? "화살 깃이 셋 다 색이 다르다. 주운 걸 쓰는구나." : "활시위를 자꾸 만진다. 손이 심심한 사람.";
                default: return "별다른 건 없다.";
            }
        }

        static TownScript()
        {
            // 호흡: 창 하나에 한 호흡 (20자 안팎). 외침·머뭇거림은 따로 한 줄. 대표별 목소리는 Docs/대사_지침.md 4절.

            // ───────── 마르그리트 (접수원) ─────────
            N("clerk.talk")
                .Say("clerk", "오늘 할 일요?")
                .Say("clerk", "게시판에 새 의뢰가 붙었어요. 접수대에서 보여 드릴게요.")
                .Hero("응, 볼게.", (Job.Warrior, "바로 가지."), (Job.Guardian, "고맙습니다. 바로 보죠."), (Job.Mage, "또 구골이겠죠. 뭐, 금방 끝낼게요."), (Job.Priest, "네. 고마워요."));
            N("clerk-boss.offer")
                .Say("clerk", "돌아오셨네요. 다친 데는요?")
                .Say("clerk", "…네, 됐어요.")
                .Say("clerk", "보른 씨 말로는, 성문 밖 구골 뒤에 기사가 하나 있대요.")
                .Say("clerk", "보어스라고. 길드에서 토벌 의뢰를 냈어요.")
                .Hero("기사가 왜 구골을 끌고 다녀?", (Job.Warrior, "기사? 그럼 넷이 가면 되겠네."), (Job.Guardian, "기사가 구골을 부린다… 기사의 도리가 아니군요."), (Job.Mage, "구골이 내려온 이유가 그거였군요. 역시 제 짐작대로."), (Job.Priest, "다친 분은 없죠? …다행이에요."))
                .Pick("받을게요.", "clerk-boss.accepted", "accept:clerk-boss")
                .Pick("준비 좀 하고 올게요.", "clerk-boss.later");
            N("clerk-boss.accepted")
                .Say("clerk", "접수할게요. 「기사 토벌」에 올려 두었어요.")
                .Say("clerk", "3턴마다 전체 공격이 온대요. 방어 카드 한 장은 꼭요.")
                .Hero("알았어.", (Job.Warrior, "방어는 이사한테 맡기지."), (Job.Guardian, "방어는 제 몫입니다."), (Job.Mage, "전체 공격 정도야. 제가 있잖아요."), (Job.Priest, "회복은 제가 맡을게요."));
            N("clerk-boss.later")
                .Say("clerk", "그러세요. 의뢰서는 안 도망가요.");
            N("clerk-boss.wait")
                .Say("clerk", "보어스 의뢰, 아직이시죠?")
                .Say("clerk", "덱은 여관에서 다시 짤 수 있어요.");
            N("clerk-boss.report")
                .Say("clerk", "……돌아오셨네요.", "smile")
                .Say("clerk", "전부요?")
                .Say("clerk", "기사 보어스 토벌, 접수 완료로 올릴게요.")
                .Say("clerk", "길드장이 보수를 더 얹으라고 하셨어요. 받으세요.")
                .Hero("…고마워.", (Job.Warrior, "다음엔 더 센 놈으로."), (Job.Guardian, "과분합니다. 길드장께 전해 주세요."), (Job.Mage, "당연한 결과죠. 제가 있었으니까."), (Job.Priest, "다들 무사해서 다행이에요."))
                .Lines.Add(new DialogueLine { Speaker = "clerk", Text = "해안 쪽에서도 연락이 왔어요. 다음은 거기예요.", Expression = "smile" });
            nodes["clerk-boss.report"].Effect = "report:clerk-boss";
            N("clerk.after")
                .Say("clerk", "해안 쪽 의뢰가 올라와 있어요.", "smile")
                .Say("clerk", "게시판 보고 가세요.");

            // ───────── 할리 (상인) ─────────
            N("harley.talk")
                .Say("harley", "어, 길드 쪽 사람이구먼.")
                .Say("harley", "재료 남으면 들고 와. 골드로 쳐 줄게.")
                .Say("harley", "…비싸게는 못 쳐 주고.")
                .Hero("알았어요.", (Job.Warrior, "재료보다 칼 갈 데는 없어?"), (Job.Guardian, "값은 정직하게만 매겨 주세요."), (Job.Mage, "비싸게 못 쳐 준다니. 보는 눈이 없으시네."), (Job.Priest, "네. 생기면 들를게요."));
            N("harley.trade")
                .Say("harley", "뭐 바꿀래?")
                .Say("harley", "강화 재료 다섯에 골드 사백. 딱 그 값이야.")
                .Pick("재료 5 → 골드 400", "harley.trade.done", "trade:mat5:gold400")
                .Pick("(흥정) 사백은 좀… 육백.", "harley.haggle", null, Job.Guardian)
                .Pick("다음에.", "harley.trade.no");
            N("harley.trade.done")
                .Say("harley", "자, 받아.")
                .Say("harley", "또 생기면 들고 오고.");
            N("harley.trade.no")
                .Say("harley", "에이, 구경만 하고 가네.");
            N("harley.haggle")
                .Say("harley", "육백? 이사 너…")
                .Say("harley", "아버지 닮았다. 오백오십. 더는 안 돼.")
                .Hero("…오백오십. 좋아.", (Job.Guardian, "오백오십. 정당한 값입니다. 다음엔 육백이고요."))
                .Pick("재료 5 → 골드 550", "harley.trade.done", "trade:mat5:gold550")
                .Pick("됐어, 그냥 둘게.", "harley.trade.no");

            // ───────── 올가 (촌장) ─────────
            N("olga.talk")
                .Say("olga", "왔구나. 밥은 먹었니.")
                .Say("olga", "…성문 밖이 시끄럽단다.")
                .Say("olga", "보른이가 밤낮으로 서 있어.")
                .Hero("보른 아저씨한테 가 볼게요.", (Job.Warrior, "제가 가면 돼요."), (Job.Guardian, "문지기 혼자 두면 안 되죠. 제가 가겠습니다."), (Job.Mage, "밤낮으로요? 제가 가면 금방 끝날 텐데."), (Job.Priest, "촌장님은 좀 쉬세요. 제가 가 볼게요."));
            N("olga.comfort")
                .Say("olga", "……셀린이구나.")
                .Say("olga", "늙은이 걱정은 하지 말거라.")
                .Say("olga", "……그래, 잠을 못 잤다.", "smile")
                .Say("olga", "성문 밖 소리가 밤마다 들려서.")
                .Say("olga", "네가 그리 말해 주니 좀 낫구나.")
                .Say("olga", "이거, 받아 두거라. 길드에서 쓰는 증표란다.")
                .Say("olga", "옛날 것이지만 아직 통할 게야.");
            nodes["olga.comfort"].Effect = "flag:comfort:olga|token:1";
            N("olga.comfort.again")
                .Say("olga", "오늘은 잘 잤단다.", "smile")
                .Say("olga", "고맙다, 셀린.");
            N("olga.inquire")
                .Say("olga", "뤼미에르, 네가 묻는 건 늘 엉뚱하구나.")
                .Say("olga", "…광장 돌 사이에 뭐가 있냐고?")
                .Say("olga", "옛날에 아이들이 거기다 뭘 숨기곤 했지.")
                .Say("olga", "계단 아래 자갈이 색이 다른 데가 있을 게다.");
            nodes["olga.inquire"].Effect = "hint:plaza";

            // ───────── 핍 (아이) ─────────
            N("pip.talk")
                .SayTo("pip", "형! 아니 누나! 아니…", (Job.Warrior, "형!"), (Job.Guardian, "기사님!"), (Job.Mage, "누나!"), (Job.Priest, "누나!"))
                .Say("pip", "고양이 봤어? 노란 거.")
                .Say("pip", "아까 저쪽으로 갔는데.")
                .Hero("고양이? 못 봤는데.", (Job.Warrior, "고양이보다 칼 연습이나 해."), (Job.Guardian, "고양이는 못 봤다. 찾으면 데려오마."), (Job.Mage, "노란 고양이. 시장 쪽이겠네. 척 보면 알지."), (Job.Priest, "못 봤어. 찾으면 알려 줄게."));
            N("pip.comfort")
                .Say("pip", "…그 고양이 우리 집 거였단 말이야.")
                .Say("pip", "아빠가 성문 밖 나간 다음부터 안 들어와.")
                .Say("pip", "셀린 누나…")
                .Say("pip", "아빠 돌아오겠지?")
                .Hero("응. 돌아올 거야.", (Job.Priest, "응. 꼭."))
                .Hero("……", (Job.Priest, "그때까지 고양이는 누나가 같이 찾아 줄게."))
                .Say("pip", "……응!", "smile");
            nodes["pip.comfort"].Effect = "flag:comfort:pip";
            N("pip.comfort.again")
                .Say("pip", "누나!", "smile")
                .Say("pip", "고양이 시장 쪽에서 봤어!", "smile");

            // ───────── 보른 (문지기) ─────────
            N("born.talk")
                .Say("born", "…또 나가게?")
                .Say("born", "요즘 성문 밖이 영 시끄러워.")
                .Say("born", "구골 녀석들이 길목까지 내려왔다니까.");
            N("born-1.offer")
                .Say("born", "…또 나가게?")
                .Say("born", "요즘 성문 밖이 영 시끄러워.")
                .Say("born", "구골 녀석들이 길목까지 내려왔다니까.")
                .Say("born", "가려면 둘 이상 데리고 가. 아니, 넷이면 더 좋고.")
                .Say("born", "길목 정찰이나 한 번 돌아 줘.")
                .Hero("정찰이라.", (Job.Warrior, "둘 이상? 넷이면 되겠네. 가자."), (Job.Guardian, "길목이라면 마을 사람들이 다니는 길이죠. 맡겠습니다."), (Job.Mage, "구골이 내려올 이유가 있을 텐데요. 위에서 뭔가 밀어낸 거 아니에요?"), (Job.Priest, "다친 분은 없죠? …다행이에요. 저희가 보고 올게요."))
                .Pick("맡을게.", "born-1.accepted", "accept:born-1")
                .Pick("보수부터 얘기하자.", "born-1.pay")
                .Pick("(이사를 본다) 네가 말해 봐.", "born-1.isa", null, Job.Warrior);
            N("born-1.pay")
                .Say("born", "보수? 흠.")
                .Say("born", "길드 보수는 길드가 주고, 나는 내 주머니에서 조금 얹지.")
                .Say("born", "됐어?")
                .Pick("됐어. 맡을게.", "born-1.accepted", "accept:born-1")
                .Pick("생각해 볼게.", "born-1.later");
            N("born-1.isa")
                .Say("born", "이사? 그 녀석은 말이 너무 바르지.")
                .Say("born", "…알았다, 알았어.")
                .Say("born", "길 그려 줄 테니 정찰이나 해 와.")
                .Pick("맡을게.", "born-1.accepted", "accept:born-1");
            N("born-1.accepted")
                .Say("born", "흠. 게시판에 「구골 정찰」로 올려 뒀을 거야.")
                .Say("born", "끝나면 나한테 와. 길드 말고 나한테.");
            N("born-1.later")
                .Say("born", "그러든가.")
                .Say("born", "구골은 안 기다려 주지만.");
            N("born-1.wait")
                .Say("born", "정찰은?")
                .Say("born", "…아직이군. 게시판에 「구골 정찰」 그대로 있어.");
            N("born-1.report")
                .Say("born", "돌아왔군.")
                .Say("born", "…둘 다 멀쩡해? 셋? 넷? 흠.")
                .Say("born", "길목이 조용해졌어. 약속한 거다, 받아.")
                .Hero("고마워.", (Job.Warrior, "다음은?"), (Job.Guardian, "약속을 지키시는군요. 저도 지키겠습니다."), (Job.Mage, "구골이 왜 내려왔는지는 알아냈어요. 뒤에 뭐가 있어요. …저니까 알아낸 거죠."), (Job.Priest, "아저씨도 좀 쉬세요."))
                .Say("born", "…본진이 있다.")
                .Say("born", "소탕까지 해 줄 거면 다시 와.");
            nodes["born-1.report"].Effect = "report:born-1";
            N("born-2.offer")
                .Say("born", "구골 본진 말이야. 세 무리쯤 돼.")
                .Say("born", "마지막 놈들은 단단하고.")
                .Say("born", "할 거면 지금이 좋아. 놈들이 더 내려오기 전에.")
                .Pick("소탕하지.", "born-2.accepted", "accept:born-2")
                .Pick("준비하고 올게.", "born-1.later");
            N("born-2.accepted")
                .Say("born", "「구골 소탕」이다.")
                .Say("born", "…셋째 무리는 조심해. 내가 봤어.");
            N("born-2.wait")
                .Say("born", "소탕은 아직이지.")
                .Say("born", "서두르진 마. 죽으면 소탕이고 뭐고 없어.");
            N("born-2.report")
                .Say("born", "……조용하군.", "smile")
                .Say("born", "진짜로.")
                .Say("born", "이네스가 널 찾더라. 들판 쪽에 있을 거야.")
                .Say("born", "사냥꾼인데, 말은 없어도 쓸모는 있는 녀석이야.")
                .Hero("이네스?", (Job.Warrior, "사냥꾼이면 대련 상대로 좋겠는데."), (Job.Guardian, "찾아뵙겠습니다. 부탁이면 들어야죠."), (Job.Mage, "말이 없는 사람이 쓸모가 있다라. 아저씨 얘기 같네요."), (Job.Priest, "들판이요. 가 볼게요."));
            nodes["born-2.report"].Effect = "report:born-2";
            N("born.after")
                .Say("born", "성문 밖은 이제 됐어.")
                .Say("born", "…고맙다는 말은 한 번만 한다.")
                .Say("born", "고맙다.");
            N("born.spar")
                .Say("born", "대련? 나하고?")
                .Say("born", "…흠. 창은 안 쓴다. 진짜로 하면 네가 다쳐.")
                .Pick("해 보자.", "born.spar.go", "spar:born")
                .Pick("다음에.", "born.spar.no");
            N("born.spar.go")
                .Say("born", "좋아. 봐주는 건 없다.");
            N("born.spar.no")
                .Say("born", "그래. 그게 현명하지.");

            // ───────── 이네스 (사냥꾼) ─────────
            N("ines.talk")
                .Say("ines", "……보른이 보냈나.")
                .Say("ines", "…그래.");
            N("ines-1.offer")
                .Say("ines", "……보른이 보냈나.")
                .Say("ines", "숲에 요정이 는다. 강화 재료를 떨구는 놈들.")
                .Say("ines", "몇 마리 잡아 와라.")
                .Say("ines", "내가 쓸 게 아니다. 네 카드에 쓸 거다.")
                .Hero("요정 사냥이라.", (Job.Warrior, "요정? 그런 것도 때려?"), (Job.Guardian, "해를 끼치는 것이라면. 알겠습니다."), (Job.Mage, "요정이 느는 이유도 궁금한데요. 뭐, 가 보면 알겠죠. 제가."), (Job.Priest, "…다치게 하고 싶진 않은데요."))
                .Pick("가지.", "ines-1.accepted", "accept:ines-1")
                .Pick("나중에.", "ines-1.later");
            N("ines-1.accepted")
                .Say("ines", "……「경험치 던전 초급」.")
                .Say("ines", "게시판에 있다.");
            N("ines-1.later")
                .Say("ines", "…그래.");
            N("ines-1.wait")
                .Say("ines", "……아직이군.");
            N("ines-1.report")
                .Say("ines", "……잡았군.")
                .Say("ines", "재료는 네 거다. 이것도.")
                .Say("ines", "…접수원한테 가 봐라. 기사 얘기가 있다.")
                .Hero("기사?", (Job.Warrior, "드디어 제대로 된 상대네."), (Job.Guardian, "기사라면 제가 상대하죠. 도리에 어긋난 기사라면 더더욱."), (Job.Mage, "구골 뒤에 있던 게 그거군요. 제 추리대로."), (Job.Priest, "기사가… 네. 가 볼게요."));
            nodes["ines-1.report"].Effect = "report:ines-1";
            N("ines.after")
                .Say("ines", "……잘 싸웠다.")
                .Say("ines", "그 말 하려고.");
            N("ines.spar")
                .Say("ines", "……활은 안 쓴다.")
                .Say("ines", "그래도 할 건가.")
                .Pick("하자.", "ines.spar.go", "spar:ines")
                .Pick("아니.", "ines.spar.no");
            N("ines.spar.go")
                .Say("ines", "…좋다.");
            N("ines.spar.no")
                .Say("ines", "……그래.");
            N("ines.inquire")
                .Say("ines", "……들판에 뭐가 있냐고.")
                .Say("ines", "…있다. 동상 뒤, 그리고 길 끝 바위 아래.")
                .Say("ines", "나는 손 안 댄다. 내 거 아니니까.");
            nodes["ines.inquire"].Effect = "hint:field";

            // ───────── 이스터에그 ─────────
            N("egg.cat")
                .Hero("…고양이다.", (Job.Warrior, "…뭘 봐."), (Job.Guardian, "노란 고양이. 핍이 찾던 녀석이군."), (Job.Mage, "흥. 사람 보고 안 도망가네. 보는 눈은 있어서."), (Job.Priest, "아이고, 너 여기 사니?"))
                .Say("cat", "…냐옹.");
            nodes["egg.cat"].Effect = "flag:egg:cat";
            N("egg.compass")
                .Hero("나침반 문양. 북쪽이 길드 홀이다.", (Job.Warrior, "나침반. 뭐, 길 잃을 일은 없겠네."), (Job.Guardian, "나침반. 마을이 길드를 북으로 두었군."), (Job.Mage, "북이 조금 틀어져 있어. …나 말고는 아무도 모르겠지."), (Job.Priest, "나침반이네요. 길을 잃어도 여기로 오면 되겠어요."));
            N("egg.statue")
                .Hero("구골 동상. 「만지지 마시오」.", (Job.Warrior, "만지지 말라고? …만졌다."), (Job.Guardian, "만지지 마시오. …규칙은 규칙이지."), (Job.Mage, "「만지지 마시오」. 저한테 하는 말은 아니겠죠."), (Job.Priest, "만지지 마시오… 네, 안 만질게요. …조금만."))
                .Say("statue", "(동상이 흔들린다)");
            nodes["egg.statue"].Effect = "shake";
        }
    }
}
