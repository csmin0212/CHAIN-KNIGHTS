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
            // ───────── 마르그리트 (접수원) ─────────
            N("clerk.talk")
                .Say("clerk", "오늘 할 일요? 게시판에 새로 붙은 의뢰가 있어요. 길드 홀 안으로 들어오시면 바로 보여 드릴게요.")
                .Hero("그래, 들어가 볼게.", (Job.Warrior, "바로 가지."), (Job.Mage, "게시판이요. …또 구골이겠죠."), (Job.Priest, "네, 고마워요."));
            N("clerk-boss.offer")
                .Say("clerk", "돌아오셨네요. 다친 데는요? …네, 됐어요.")
                .Say("clerk", "보른 씨가 그러던데, 성문 밖 구골 뒤에 기사가 하나 있대요. 보어스라고. 길드에서 토벌 의뢰를 냈어요.")
                .Hero("보어스… 기사가 왜 구골을 끌고 다녀?", (Job.Warrior, "기사? 그럼 넷이 가면 되겠네."), (Job.Guardian, "기사가 구골을 부린다… 돈 냄새가 나는데."), (Job.Mage, "구골이 내려올 이유가 그거였군요."), (Job.Priest, "다친 사람은 없죠? …다행이에요."))
                .Pick("받을게요.", "clerk-boss.accepted", "accept:clerk-boss")
                .Pick("준비 좀 하고 올게요.", "clerk-boss.later");
            N("clerk-boss.accepted")
                .Say("clerk", "접수할게요. 의뢰서는 게시판 「기사 토벌」에 올려 두었어요. 3턴마다 전체 공격이 온다니까, 방어 카드 한 장은 꼭요.")
                .Hero("알았어.", (Job.Warrior, "방어는 이사한테 맡기지."), (Job.Priest, "회복은 제가 맡을게요."));
            N("clerk-boss.later")
                .Say("clerk", "그러세요. 의뢰서는 안 도망가요.");
            N("clerk-boss.wait")
                .Say("clerk", "보어스 의뢰, 아직 안 나가셨죠? 덱은 여관에서 다시 짤 수 있어요.");
            N("clerk-boss.report")
                .Say("clerk", "……돌아오셨네요. 전부요?", "smile")
                .Say("clerk", "기사 보어스 토벌, 접수 완료로 올릴게요. 길드장이 보수를 더 얹으라고 하셨어요. 받으세요.")
                .Hero("…고마워.", (Job.Warrior, "다음엔 더 센 놈으로."), (Job.Guardian, "더 얹어 줬다니, 길드장 마음에 들었나 보네."), (Job.Mage, "다음 지역 얘기는 안 하시네요. 아직은."), (Job.Priest, "다들 무사해서 다행이에요."))
                .Lines.Add(new DialogueLine { Speaker = "clerk", Text = "해안 쪽에서도 연락이 왔어요. 다음 의뢰는 거기서부터예요.", Expression = "smile" });
            nodes["clerk-boss.report"].Effect = "report:clerk-boss";
            N("clerk.after")
                .Say("clerk", "해안 쪽 의뢰가 올라와 있어요. 게시판 보고 가세요.", "smile");

            // ───────── 할리 (상인) ─────────
            N("harley.talk")
                .Say("harley", "어, 길드 쪽 사람이구먼. 재료 남으면 들고 와. 골드로 쳐 줄게. …비싸게는 못 쳐 주고.")
                .Hero("알았어요.", (Job.Guardian, "비싸게 쳐 줄 때까지 얘기해 보죠."), (Job.Warrior, "재료보다 칼 갈 데는 없어?"));
            N("harley.trade")
                .Say("harley", "뭐 바꿀래? 강화 재료 다섯 개에 골드 사백. 딱 그 값이야.")
                .Pick("재료 5 → 골드 400", "harley.trade.done", "trade:mat5:gold400")
                .Pick("(흥정) 사백은 좀… 육백.", "harley.haggle", null, Job.Guardian)
                .Pick("다음에.", "harley.trade.no");
            N("harley.trade.done")
                .Say("harley", "자, 받아. 또 생기면 들고 오고.");
            N("harley.trade.no")
                .Say("harley", "에이, 구경만 하고 가네.");
            N("harley.haggle")
                .Say("harley", "육백? 이사 너… 아버지 닮았다. 오백오십. 더는 안 돼.")
                .Hero("…오백오십. 좋아.", (Job.Guardian, "오백오십. 다음엔 육백이야."))
                .Pick("재료 5 → 골드 550", "harley.trade.done", "trade:mat5:gold550")
                .Pick("됐어, 그냥 둘게.", "harley.trade.no");

            // ───────── 올가 (촌장) ─────────
            N("olga.talk")
                .Say("olga", "왔구나. 밥은 먹었니. …성문 밖이 시끄럽단다. 보른이가 밤낮으로 서 있어.")
                .Hero("보른 아저씨한테 가 볼게요.", (Job.Warrior, "제가 가면 돼요."), (Job.Priest, "촌장님은 좀 쉬세요."));
            N("olga.comfort")
                .Say("olga", "……셀린이구나. 늙은이 걱정은 하지 말거라.")
                .Say("olga", "……그래, 잠을 못 잤다. 성문 밖 소리가 밤마다 들려서. 네가 그리 말해 주니 좀 낫구나.", "smile")
                .Say("olga", "이거, 받아 두거라. 길드에서 쓰는 증표란다. 옛날 것이지만 아직 통할 게야.");
            nodes["olga.comfort"].Effect = "flag:comfort:olga|token:1";
            N("olga.comfort.again")
                .Say("olga", "오늘은 잘 잤단다. 고맙다, 셀린.", "smile");
            N("olga.inquire")
                .Say("olga", "뤼미에르, 네가 묻는 건 늘 엉뚱하구나. …광장 돌 사이에 뭐가 있냐고?")
                .Say("olga", "옛날에 아이들이 거기다 뭘 숨기곤 했지. 계단 아래 자갈이 색이 다른 데가 있을 게다.");
            nodes["olga.inquire"].Effect = "hint:plaza";

            // ───────── 핍 (아이) ─────────
            N("pip.talk")
                .Say("pip", "형! 아니 누나! 아니… 암튼! 고양이 봤어? 노란 거! 아까 저쪽으로 갔는데!")
                .Hero("고양이? 못 봤는데.", (Job.Warrior, "고양이보다 칼 연습이나 해."), (Job.Mage, "노란 고양이. 시장 쪽이겠네."), (Job.Priest, "찾으면 알려 줄게."));
            N("pip.comfort")
                .Say("pip", "…그 고양이 우리 집 거였단 말이야. 아빠가 성문 밖 나간 다음부터 안 들어와.")
                .Say("pip", "셀린 누나… 아빠 돌아오겠지?")
                .Hero("응. 돌아올 거야.", (Job.Priest, "응. 꼭. 그때까지 고양이는 내가 같이 찾아 줄게."))
                .Say("pip", "……응!", "smile");
            nodes["pip.comfort"].Effect = "flag:comfort:pip";
            N("pip.comfort.again")
                .Say("pip", "누나! 고양이 시장 쪽에서 봤어! 진짜!", "smile");

            // ───────── 보른 (문지기) ─────────
            N("born.talk")
                .Say("born", "…또 나가게? 요즘 성문 밖이 영 시끄러워. 구골 녀석들이 길목까지 내려왔다니까.");
            N("born-1.offer")
                .Say("born", "…또 나가게? 요즘 성문 밖이 영 시끄러워. 구골 녀석들이 길목까지 내려왔다니까.")
                .Say("born", "가려면 둘 이상 데리고 가. 아니, 넷이면 더 좋고. 길목 정찰이나 한 번 돌아 줘.")
                .Hero("정찰이라.", (Job.Warrior, "둘 이상? 그럼 넷이면 되겠네. 가자."), (Job.Guardian, "길목까지… 그럼 돌아가는 길이 있겠네. 아저씨, 그 길 알지?"), (Job.Mage, "구골이 내려올 이유가 있을 텐데요. 위에서 뭔가 밀어낸 거 아니에요?"), (Job.Priest, "다친 분은 없죠? …다행이에요. 저희가 보고 올게요."))
                .Pick("맡을게.", "born-1.accepted", "accept:born-1")
                .Pick("보수부터 얘기하자.", "born-1.pay")
                .Pick("(이사를 본다) 네가 말해 봐.", "born-1.isa", null, Job.Warrior);
            N("born-1.pay")
                .Say("born", "보수? 흠. 길드 보수는 길드가 주고, 나는 내 주머니에서 조금 얹지. 됐어?")
                .Pick("됐어. 맡을게.", "born-1.accepted", "accept:born-1")
                .Pick("생각해 볼게.", "born-1.later");
            N("born-1.isa")
                .Say("born", "이사? 그 녀석은 입만 살았지. …알았다, 알았어. 길 그려 줄 테니 정찰이나 해 와.")
                .Pick("맡을게.", "born-1.accepted", "accept:born-1");
            N("born-1.accepted")
                .Say("born", "흠. 게시판에 「구골 정찰」로 올려 뒀을 거야. 끝나면 나한테 와. 길드 말고 나한테.");
            N("born-1.later")
                .Say("born", "그러든가. 구골은 안 기다려 주지만.");
            N("born-1.wait")
                .Say("born", "정찰은? …아직이군. 길드 홀 게시판에 「구골 정찰」 그대로 있어.");
            N("born-1.report")
                .Say("born", "돌아왔군. …둘 다 멀쩡해? 셋? 넷? 흠.")
                .Say("born", "길목이 조용해졌어. 약속한 거다, 받아.")
                .Hero("고마워.", (Job.Warrior, "다음은?"), (Job.Mage, "구골이 왜 내려왔는지는 알아냈어요. 뒤에 뭐가 있어요."), (Job.Priest, "아저씨도 좀 쉬세요."))
                .Say("born", "…본진이 있다. 소탕까지 해 줄 거면 다시 와.");
            nodes["born-1.report"].Effect = "report:born-1";
            N("born-2.offer")
                .Say("born", "구골 본진 말이야. 세 무리쯤 돼. 마지막 놈들은 단단하고.")
                .Say("born", "할 거면 지금이 좋아. 놈들이 더 내려오기 전에.")
                .Pick("소탕하지.", "born-2.accepted", "accept:born-2")
                .Pick("준비하고 올게.", "born-1.later");
            N("born-2.accepted")
                .Say("born", "「구골 소탕」이다. …무리 셋째는 조심해. 내가 봤어.");
            N("born-2.wait")
                .Say("born", "소탕은 아직이지. 서두르진 마. 죽으면 소탕이고 뭐고 없어.");
            N("born-2.report")
                .Say("born", "……조용하군. 진짜로.", "smile")
                .Say("born", "이네스가 널 찾더라. 들판 쪽에 있을 거야. 사냥꾼인데, 말은 없어도 쓸모는 있는 녀석이야.")
                .Hero("이네스?", (Job.Warrior, "사냥꾼이면 대련 상대로 좋겠는데."), (Job.Mage, "말이 없는 사람이 쓸모가 있다라. 아저씨 얘기 같네요."));
            nodes["born-2.report"].Effect = "report:born-2";
            N("born.after")
                .Say("born", "성문 밖은 이제 됐어. …고맙다는 말은 한 번만 한다. 고맙다.");
            N("born.spar")
                .Say("born", "대련? 나하고? …흠. 창은 안 쓴다. 진짜로 하면 네가 다쳐.")
                .Pick("해 보자.", "born.spar.go", "spar:born")
                .Pick("다음에.", "born.spar.no");
            N("born.spar.go")
                .Say("born", "좋아. 봐주는 건 없다.");
            N("born.spar.no")
                .Say("born", "그래. 그게 현명하지.");

            // ───────── 이네스 (사냥꾼) ─────────
            N("ines.talk")
                .Say("ines", "……보른이 보냈나. …그래.");
            N("ines-1.offer")
                .Say("ines", "……보른이 보냈나.")
                .Say("ines", "숲에 요정이 는다. 강화 재료를 떨구는 놈들. 몇 마리 잡아 와라. 내가 쓸 게 아니라, 네 카드에 쓸 거다.")
                .Hero("요정 사냥이라.", (Job.Warrior, "요정? 그런 것도 때려?"), (Job.Guardian, "재료가 돈이 되지. 좋아."), (Job.Mage, "요정이 느는 이유도 궁금한데요."), (Job.Priest, "…다치게 하고 싶진 않은데."))
                .Pick("가지.", "ines-1.accepted", "accept:ines-1")
                .Pick("나중에.", "ines-1.later");
            N("ines-1.accepted")
                .Say("ines", "……「경험치 던전 초급」. 게시판에 있다.");
            N("ines-1.later")
                .Say("ines", "…그래.");
            N("ines-1.wait")
                .Say("ines", "……아직이군.");
            N("ines-1.report")
                .Say("ines", "……잡았군. 재료는 네 거다. 이것도.")
                .Say("ines", "…접수원한테 가 봐라. 기사 얘기가 있다.")
                .Hero("기사?", (Job.Warrior, "드디어 제대로 된 상대네."), (Job.Mage, "구골 뒤에 있던 게 그거군요."));
            nodes["ines-1.report"].Effect = "report:ines-1";
            N("ines.after")
                .Say("ines", "……잘 싸웠다. 그 말 하려고.");
            N("ines.spar")
                .Say("ines", "……활은 안 쓴다. 그래도 할 건가.")
                .Pick("하자.", "ines.spar.go", "spar:ines")
                .Pick("아니.", "ines.spar.no");
            N("ines.spar.go")
                .Say("ines", "…좋다.");
            N("ines.spar.no")
                .Say("ines", "……그래.");
            N("ines.inquire")
                .Say("ines", "……들판에 뭐가 있냐고. …있다. 동상 뒤, 그리고 길 끝 바위 아래. 나는 손 안 댄다. 내 거 아니니까.");
            nodes["ines.inquire"].Effect = "hint:field";

            // ───────── 이스터에그 ─────────
            N("egg.cat")
                .Hero("…고양이다.", (Job.Warrior, "…뭘 봐."), (Job.Guardian, "노란 고양이. 핍이 찾던 거 아닌가."), (Job.Mage, "흥. 사람 보고 안 도망가네."), (Job.Priest, "아이고, 너 여기 사니?"))
                .Say("cat", "…냐옹.");
            nodes["egg.cat"].Effect = "flag:egg:cat";
            N("egg.compass")
                .Hero("광장 한가운데 나침반 문양. 북쪽이 길드 홀이다.", (Job.Mage, "나침반 문양… 북이 조금 틀어져 있다. 일부러 그런 걸까."), (Job.Warrior, "나침반. 뭐, 길 잃을 일은 없겠네."));
            N("egg.statue")
                .Hero("구골 동상. 「만지지 마시오」라고 적혀 있다.", (Job.Warrior, "만지지 말라고? …만졌다."), (Job.Guardian, "만지지 마시오. 그러면 더 만지고 싶지."), (Job.Mage, "「만지지 마시오」. 어차피 만질 거면서."), (Job.Priest, "만지지 마시오… 네, 안 만질게요. …조금만."))
                .Say("statue", "(동상이 흔들린다)");
            nodes["egg.statue"].Effect = "shake";
        }
    }
}
